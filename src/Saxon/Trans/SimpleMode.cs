// Ported from net/sf/saxon/trans/SimpleMode.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Linq;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Pattern.NodeTest;
using Sagain.Str;
using Sagain.Trace;
using Sagain.Trans.Rules;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Trans;

/// <summary>
/// A mode: the template rules for one mode name, held in chains by the kind of item (and the
/// name, for elements and attributes) they can match, so that only the rules that could match
/// an item are tested.
/// </summary>
/// <remarks>
/// Not ported: streaming (<c>prepareStreamability</c>, <c>computeStreamability</c>,
/// <c>invertStreamableTemplates</c>), the rule optimizer hook
/// (<c>optimizeRules</c>, which does nothing in Saxon-HE), and the XSLT 4.0
/// <c>on-no-match="shallow-copy-all"</c> and <c>as</c> properties (<c>ShallowCopyAllRuleSet</c>,
/// <c>RuleSetWithTypeCheck</c>). <c>findBestRuleForNodeInfo</c> is inlined in
/// <see cref="GetRule(IItem, IXPathContext)"/>, and <c>RuleSorter</c> is replaced by a sort in
/// <see cref="ComputeRankings"/>. Adding a rule takes the precedence and minimum import
/// precedence rather than the stylesheet module they come from: the caller reads them from the
/// module.
/// </remarks>
internal class SimpleMode : Mode
{
    private readonly RuleChain _genericRuleChain = new();
    private readonly RuleChain _atomicValueRuleChain = new();
    private readonly RuleChain _functionItemRuleChain = new();
    private readonly RuleChain _documentRuleChain = new();
    private readonly RuleChain _textRuleChain = new();
    private readonly RuleChain _commentRuleChain = new();
    private readonly RuleChain _processingInstructionRuleChain = new();
    private readonly RuleChain _namespaceRuleChain = new();
    private readonly RuleChain _unnamedElementRuleChain = new();
    private readonly RuleChain _unnamedAttributeRuleChain = new();
    private readonly Dictionary<int, RuleChain> _namedElementRuleChains = new(32);
    private readonly Dictionary<int, RuleChain> _namedAttributeRuleChains = new(8);
    private Dictionary<StructuredQName, RuleChain>? _qNamedElementRuleChains;
    private Dictionary<StructuredQName, RuleChain>? _qNamedAttributeRuleChains;
    private readonly object _lock = new();
    private IBuiltInRuleSet _builtInRuleSet = TextOnlyCopyRuleSet.Instance;
    private int _stackFrameSlotsNeeded;
    private int _highestRank;
    private readonly Dictionary<string, int> _explicitPropertyPrecedences = [];
    private readonly Dictionary<string, object> _explicitPropertyValues = [];

    /// <summary>Creates a mode.</summary>
    /// <param name="modeName">The mode's name.</param>
    public SimpleMode(StructuredQName modeName)
        : base(modeName)
    {
    }

    /// <summary>Sets what the mode does with an item that no rule matches; a mode given one
    /// counts as having rules, as it was declared.</summary>
    /// <param name="defaultRules">The built-in rule set.</param>
    public void SetBuiltInRuleSet(IBuiltInRuleSet defaultRules)
    {
        _builtInRuleSet = defaultRules;
        HasRules = true; // if the mode is explicitly declared, treat it as containing rules
    }

    /// <inheritdoc/>
    public override IBuiltInRuleSet BuiltInRuleSet => _builtInRuleSet;

    /// <inheritdoc/>
    public override SimpleMode ActivePart => this;

    /// <summary>
    /// Sets the mode's properties from the values its <c>xsl:mode</c> declarations gave
    /// (<see cref="SetExplicitProperty"/>), once they are all known.
    /// </summary>
    /// <param name="manager">The rule manager, whose package has the accumulators.</param>
    /// <exception cref="XPathException">XTSE0545, if two declarations with the same import
    /// precedence gave different values.</exception>
    public void ResolveProperties(RuleManager manager)
    {
        var failOnMultipleMatch = false;
        var warningOnMultipleMatch = true;
        var copyNamespaces = !"no".Equals(ActivePart.GetPropertyValue("copy-namespaces"));
        foreach (var entry in ActivePart._explicitPropertyValues)
        {
            var prop = entry.Key;
            var value = entry.Value;
            if ("##conflict##".Equals(value))
            {
                throw new XPathException(
                    "For " + Label + ", there are conflicting values for xsl:mode/@" + prop +
                    " at the same import precedence", "XTSE0545").MaybeWithLocation(ActivePart);
            }
            switch (prop)
            {
                case "streamable":
                    IsDeclaredStreamable = "yes".Equals(value);
                    break;
                case "typed":
                    MustBeTyped = "yes".Equals(value) || "strict".Equals(value) || "lax".Equals(value);
                    MustBeUntyped = "no".Equals(value);
                    break;
                case "on-no-match":
                    IBuiltInRuleSet? @base = value.ToString() switch
                    {
                        "text-only-copy" => TextOnlyCopyRuleSet.Instance,
                        "shallow-copy" => ShallowCopyRuleSet.GetInstance(copyNamespaces),
                        "deep-copy" => DeepCopyRuleSet.GetInstance(copyNamespaces),
                        "shallow-skip" => ShallowSkipRuleSet.Instance,
                        "deep-skip" => DeepSkipRuleSet.Instance,
                        "fail" => FailRuleSet.Instance,
                        "shallow-copy-all" => throw new NotSupportedException(
                            "on-no-match=\"shallow-copy-all\" (XSLT 4.0) isn't ported"),
                        _ => null,
                    };
                    if ("yes".Equals(_explicitPropertyValues.TryGetValue("warning-on-no-match", out var w) ? w : null))
                    {
                        @base = new RuleSetWithWarnings(@base!);
                    }
                    if (_explicitPropertyValues.TryGetValue("as", out var reqType) &&
                        !((SequenceType)reqType).Equals(SequenceType.AnySequence))
                    {
                        throw new NotSupportedException("xsl:mode/@as (XSLT 4.0) isn't ported");
                    }
                    SetBuiltInRuleSet(@base!);
                    break;
                case "on-multiple-match":
                    if ("fail".Equals(value))
                    {
                        failOnMultipleMatch = true;
                    }
                    break;
                case "warning-on-multiple-match":
                    warningOnMultipleMatch = "yes".Equals(value);
                    break;
                case "use-accumulators":
                    var registry = manager.StylesheetPackage!.AccumulatorRegistry!;
                    var accumulators = new HashSet<Expr.Accum.Accumulator>();
                    var stringValue = value.ToString()!;
                    if (stringValue.Length != 0)
                    {
                        var tokens = System.Text.RegularExpressions.Regex.Split(stringValue, "[ \t\r\n]+");
                        foreach (var eqname in tokens)
                        {
                            // As in the Java, a name not found adds null (XSLMode has checked the names).
                            var acc = registry.GetAccumulator(StructuredQName.FromEQName(eqname));
                            accumulators.Add(acc!);
                        }
                    }
                    Accumulators = accumulators;
                    break;
                case "as":
                    DefaultResultType = (SequenceType)value;
                    break;
            }
        }
        if (failOnMultipleMatch)
        {
            RecoveryPolicy = RecoveryPolicy.DoNotRecover;
        }
        else if (warningOnMultipleMatch)
        {
            RecoveryPolicy = RecoveryPolicy.RecoverWithWarnings;
        }
        else
        {
            RecoveryPolicy = RecoveryPolicy.RecoverSilently;
        }
    }

    /// <summary>The mode's name for messages: "the unnamed mode", or "mode m".</summary>
    public string Label => IsUnnamedMode ? "the unnamed mode" : "mode " + ModeName.DisplayName;

    /// <summary>Makes the state kept while searching a chain of rules.</summary>
    /// <param name="chain">The chain.</param>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The search state.</returns>
    protected virtual RuleSearchState MakeRuleSearchState(RuleChain? chain, IXPathContext context) => RuleSearchState.Instance;

    /// <inheritdoc/>
    public override bool IsEmpty => !HasRules;

    /// <summary>
    /// Records a property given by an <c>xsl:mode</c> declaration: a value of higher
    /// precedence replaces one of lower, and two different values with the same precedence
    /// conflict (an error when <see cref="ResolveProperties"/> is called).
    /// </summary>
    /// <param name="name">The property, such as <c>on-no-match</c>.</param>
    /// <param name="value">Its value: a string, or a <see cref="SequenceType"/> for <c>as</c>.</param>
    /// <param name="precedence">The declaration's import precedence.</param>
    public void SetExplicitProperty(string name, object value, int precedence)
    {
        if (_explicitPropertyPrecedences.TryGetValue(name, out var p))
        {
            if (p < precedence)
            {
                _explicitPropertyPrecedences[name] = precedence;
                _explicitPropertyValues[name] = value;
            }
            else if (p == precedence)
            {
                if (_explicitPropertyValues.TryGetValue(name, out var v) && !v.Equals(value))
                {
                    _explicitPropertyValues[name] = "##conflict##";
                }
            }
            // else: ignore the new value
        }
        else
        {
            _explicitPropertyPrecedences[name] = precedence;
            _explicitPropertyValues[name] = value;
        }
        var typed = _explicitPropertyValues.TryGetValue("typed", out var t) ? (string)t : null;
        MustBeTyped = typed is "yes" or "strict" or "lax";
        MustBeUntyped = typed is "no";
    }

    /// <inheritdoc/>
    public override bool IsCopyNamespaces =>
        !"no".Equals(_explicitPropertyValues.TryGetValue("copy-namespaces", out var v) ? v : null);

    /// <summary>The value an <c>xsl:mode</c> declaration gave a property, or null.</summary>
    /// <param name="name">The property.</param>
    /// <returns>The value, or null.</returns>
    public object? GetPropertyValue(string name) => _explicitPropertyValues.TryGetValue(name, out var v) ? v : null;

    /// <inheritdoc/>
    public override ISet<NamespaceUri> GetExplicitNamespaces(NamePool pool)
    {
        if (pool is null)
        {
            throw new ArgumentNullException(nameof(pool));
        }
        var namespaces = new HashSet<NamespaceUri>();
        foreach (var fp in _namedElementRuleChains.Keys)
        {
            namespaces.Add(pool.GetUri(fp));
        }
        return namespaces;
    }

    /// <summary>Adds a template rule to the mode.</summary>
    /// <param name="pattern">The match pattern.</param>
    /// <param name="action">The action, such as a <see cref="TemplateRule"/>.</param>
    /// <param name="precedence">The import precedence of the module that declares the rule.</param>
    /// <param name="minImportPrecedence">The lowest import precedence of the modules that module imports.</param>
    /// <param name="priority">The rule's priority.</param>
    /// <param name="position">The rule's position in declaration order.</param>
    /// <param name="part">The rule's position among the rules made by splitting one union pattern.</param>
    public void AddRule(MatchPattern pattern, IRuleTarget action, int precedence, int minImportPrecedence,
        double priority, int position, int part)
    {
        if (pattern is null)
        {
            throw new ArgumentNullException(nameof(pattern));
        }
        HasRules = true;
        // Ignore a pattern that will never match, such as "@comment()"
        if (pattern.ItemType is ErrorType)
        {
            return;
        }
        var newRule = MakeRule(pattern, action, precedence, minImportPrecedence, priority, position, part);
        if (pattern is NodeTestPattern ntp)
        {
            var test = ntp.NodeTest;
            var uType = test.UType;
            var kind = SaxonType.XNode;
            if (uType.Equals(UType.Element))
            {
                kind = SaxonType.Element;
            }
            else if (uType.Equals(UType.Attribute))
            {
                kind = SaxonType.Attribute;
            }
            if (test is INamedXNodePredicate fpTest)
            {
                var fingerprint = fpTest.RequiredFingerprint;
                if (fingerprint != -1 && fpTest.NodeKind == kind && fpTest.IsFingerprintSufficient)
                {
                    newRule.IsAlwaysMatches = true;
                }
            }
        }
        AddRule(pattern, newRule);
    }

    /// <summary>Makes a rule.</summary>
    /// <param name="pattern">The match pattern.</param>
    /// <param name="action">The action.</param>
    /// <param name="precedence">The import precedence.</param>
    /// <param name="minImportPrecedence">The lowest import precedence for <c>xsl:apply-imports</c>.</param>
    /// <param name="priority">The priority.</param>
    /// <param name="sequence">The position in declaration order.</param>
    /// <param name="part">The position among the parts of a union pattern.</param>
    /// <returns>The rule.</returns>
    public virtual Rule MakeRule(MatchPattern pattern, IRuleTarget action, int precedence, int minImportPrecedence,
        double priority, int sequence, int part) =>
        new(pattern, action, precedence, minImportPrecedence, priority, sequence, part);

    /// <summary>Adds a rule to the chain for the items its pattern can match.</summary>
    /// <param name="pattern">The pattern.</param>
    /// <param name="newRule">The rule.</param>
    public void AddRule(MatchPattern pattern, Rule newRule)
    {
        if (pattern is null)
        {
            throw new ArgumentNullException(nameof(pattern));
        }
        var uType = pattern.UType;
        if (uType.Equals(UType.Element))
        {
            var fp = pattern.GetFingerprint(SaxonType.Element);
            AddRuleToNamedOrUnnamedChain(newRule, fp, _unnamedElementRuleChain, _namedElementRuleChains);
        }
        else if (uType.Equals(UType.Attribute))
        {
            var fp = pattern.GetFingerprint(SaxonType.Attribute);
            AddRuleToNamedOrUnnamedChain(newRule, fp, _unnamedAttributeRuleChain, _namedAttributeRuleChains);
        }
        else if (uType.Equals(UType.Document))
        {
            AddRuleToList(newRule, _documentRuleChain);
        }
        else if (uType.Equals(UType.Text))
        {
            AddRuleToList(newRule, _textRuleChain);
        }
        else if (uType.Equals(UType.Comment))
        {
            AddRuleToList(newRule, _commentRuleChain);
        }
        else if (uType.Equals(UType.Pi))
        {
            AddRuleToList(newRule, _processingInstructionRuleChain);
        }
        else if (uType.Equals(UType.Namespace))
        {
            AddRuleToList(newRule, _namespaceRuleChain);
        }
        else if (UType.AnyAtomic.Subsumes(uType))
        {
            AddRuleToList(newRule, _atomicValueRuleChain);
        }
        else if (UType.Function.Subsumes(uType))
        {
            AddRuleToList(newRule, _functionItemRuleChain);
        }
        else
        {
            AddRuleToList(newRule, _genericRuleChain);
        }
    }

    private static void AddRuleToNamedOrUnnamedChain(Rule newRule, int fp, RuleChain unnamedRuleChain,
        Dictionary<int, RuleChain> namedRuleChains)
    {
        if (fp == -1)
        {
            AddRuleToList(newRule, unnamedRuleChain);
        }
        else if (namedRuleChains.TryGetValue(fp, out var chain))
        {
            AddRuleToList(newRule, chain);
        }
        else
        {
            namedRuleChains[fp] = new RuleChain(newRule);
        }
    }

    // Insert a rule into a chain, which is kept in descending order of precedence and then
    // priority; a new rule goes before older rules with the same precedence and priority.
    private static void AddRuleToList(Rule newRule, RuleChain list)
    {
        if (list.Head is null)
        {
            list.Head = newRule;
            return;
        }
        var precedence = newRule.Precedence;
        var priority = newRule.Priority;
        var rule = list.Head;
        Rule? prev = null;
        while (rule is not null)
        {
            if (rule.Precedence < precedence || (rule.Precedence == precedence && rule.Priority <= priority))
            {
                newRule.Next = rule;
                if (prev is null)
                {
                    list.Head = newRule;
                }
                else
                {
                    prev.Next = newRule;
                }
                break;
            }
            prev = rule;
            rule = rule.Next;
        }
        if (rule is null)
        {
            prev!.Next = newRule;
            newRule.Next = null;
        }
    }

    /// <summary>Makes sure there are enough stack frame slots for a pattern's local variables.</summary>
    /// <param name="slots">The number of slots a pattern needs.</param>
    public void AllocatePatternSlots(int slots) => _stackFrameSlotsNeeded = Math.Max(_stackFrameSlotsNeeded, slots);

    /// <inheritdoc/>
    public override Rule? GetRule(IItem item, IXPathContext context)
    {
        if (_stackFrameSlotsNeeded > 0)
        {
            context = MakeNewContext(context);
        }
        Rule? bestRule = null;
        switch (item)
        {
            case INodeInfo node:
                bestRule = FindBestRuleForNode(node, context);
                break;
            case AtomicValue:
                bestRule = SearchRuleChain(item, context, bestRule, _atomicValueRuleChain);
                bestRule = SearchRuleChain(item, context, bestRule, _genericRuleChain);
                break;
            case IFunctionItem:
                bestRule = SearchRuleChain(item, context, bestRule, _functionItemRuleChain);
                bestRule = SearchRuleChain(item, context, bestRule, _genericRuleChain);
                break;
        }
        return bestRule;
    }

    /// <summary>The best rule for a node, or null (Java <c>findBestRuleForNodeInfo</c>).</summary>
    private Rule? FindBestRuleForNode(INodeInfo node, IXPathContext context)
    {
        RuleChain unnamedNodeChain;
        Rule? bestRule = null;
        switch (node.NodeKind)
        {
            case SaxonType.Document:
                unnamedNodeChain = _documentRuleChain;
                break;
            case SaxonType.Element:
                {
                    unnamedNodeChain = _unnamedElementRuleChain;
                    var namedNodeChain = node.HasFingerprint
                        ? (_namedElementRuleChains.TryGetValue(node.Fingerprint, out var c) ? c : null)
                        : GetNamedRuleChain(context, SaxonType.Element, node.NamespaceUri, node.LocalPart);
                    if (namedNodeChain is not null)
                    {
                        bestRule = SearchRuleChain(node, context, null, namedNodeChain);
                    }
                    break;
                }
            case SaxonType.Attribute:
                {
                    unnamedNodeChain = _unnamedAttributeRuleChain;
                    var namedNodeChain = node.HasFingerprint
                        ? (_namedAttributeRuleChains.TryGetValue(node.Fingerprint, out var c) ? c : null)
                        : GetNamedRuleChain(context, SaxonType.Attribute, node.NamespaceUri, node.LocalPart);
                    if (namedNodeChain is not null)
                    {
                        bestRule = SearchRuleChain(node, context, null, namedNodeChain);
                    }
                    break;
                }
            case SaxonType.Text:
                unnamedNodeChain = _textRuleChain;
                break;
            case SaxonType.Comment:
                unnamedNodeChain = _commentRuleChain;
                break;
            case SaxonType.ProcessingInstruction:
                unnamedNodeChain = _processingInstructionRuleChain;
                break;
            case SaxonType.Namespace:
                unnamedNodeChain = _namespaceRuleChain;
                break;
            default:
                throw new InvalidOperationException("Unknown node kind");
        }
        bestRule = SearchRuleChain(node, context, bestRule, unnamedNodeChain);
        return SearchRuleChain(node, context, bestRule, _genericRuleChain);
    }

    /// <summary>The chain for elements or attributes of a name, for a node whose name has no
    /// fingerprint in the name pool.</summary>
    /// <param name="c">The dynamic context.</param>
    /// <param name="kind">Element or attribute.</param>
    /// <param name="uri">The namespace URI of the name.</param>
    /// <param name="local">Its local part.</param>
    /// <returns>The chain, or null.</returns>
    protected RuleChain? GetNamedRuleChain(IXPathContext c, int kind, NamespaceUri uri, string local)
    {
        if (c is null)
        {
            throw new ArgumentNullException(nameof(c));
        }
        lock (_lock)
        {
            if (_qNamedElementRuleChains is null)
            {
                _qNamedElementRuleChains = new Dictionary<StructuredQName, RuleChain>(_namedElementRuleChains.Count);
                _qNamedAttributeRuleChains = new Dictionary<StructuredQName, RuleChain>(_namedAttributeRuleChains.Count);
                var pool = c.NamePool;
                IndexByQName(pool, _namedElementRuleChains, _qNamedElementRuleChains);
                IndexByQName(pool, _namedAttributeRuleChains, _qNamedAttributeRuleChains);
            }
        }
        var map = kind == SaxonType.Element ? _qNamedElementRuleChains : _qNamedAttributeRuleChains!;
        return map.TryGetValue(new StructuredQName("", uri, local), out var chain) ? chain : null;
    }

    private static void IndexByQName(NamePool pool, Dictionary<int, RuleChain> indexByFp,
        Dictionary<StructuredQName, RuleChain> indexByQn)
    {
        foreach (var entry in indexByFp)
        {
            indexByQn[pool.GetStructuredQName(entry.Key)!] = entry.Value;
        }
    }

    /// <summary>Searches a chain for a rule that matches an item and is better than the best found so far.</summary>
    /// <param name="item">The item.</param>
    /// <param name="context">The dynamic context.</param>
    /// <param name="bestRule">The best rule found so far, or null.</param>
    /// <param name="chain">The chain.</param>
    /// <returns>The best rule.</returns>
    protected virtual Rule? SearchRuleChain(IItem item, IXPathContext context, Rule? bestRule, RuleChain? chain)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var contextMajor = context.MajorContext;
        var ruleSearchState = MakeRuleSearchState(chain, context);
        var head = chain?.Head;
        while (head is not null)
        {
            if (bestRule is not null)
            {
                var rank = head.CompareRank(bestRule);
                if (rank < 0)
                {
                    // if we already have a match, and the precedence or priority of this rule is
                    // lower, quit the search
                    break;
                }
                if (rank == 0)
                {
                    // this rule has the same precedence and priority as the matching rule already found
                    if (RuleMatches(head, item, contextMajor, ruleSearchState))
                    {
                        var headSequence = head.Sequence;
                        var bestRuleSequence = bestRule.Sequence;
                        if (headSequence != bestRuleSequence)
                        {
                            ReportAmbiguity(item, bestRule, head, context);
                        }
                        // choose whichever one comes last (assuming the error wasn't fatal)
                        var seqComp = bestRuleSequence.CompareTo(headSequence);
                        if (seqComp > 0)
                        {
                            return bestRule;
                        }
                        if (seqComp < 0)
                        {
                            return head;
                        }
                        // same sequence: they're parts of one union pattern
                        bestRule = bestRule.PartNumber > head.PartNumber ? bestRule : head;
                        break;
                    }
                }
                else if (RuleMatches(head, item, contextMajor, ruleSearchState))
                {
                    // this rule has a higher rank than the best found so far
                    bestRule = head;
                }
            }
            else if (RuleMatches(head, item, contextMajor, ruleSearchState))
            {
                bestRule = head;
                if (RecoveryPolicy == RecoveryPolicy.RecoverSilently)
                {
                    break; // choose the first match; rules within a chain are in order of rank
                }
            }
            head = head.Next;
        }
        return bestRule;
    }

    /// <summary>Whether a rule matches an item.</summary>
    /// <param name="r">The rule.</param>
    /// <param name="item">The item.</param>
    /// <param name="context">The dynamic context.</param>
    /// <param name="pre">The search state.</param>
    /// <returns>True if it matches.</returns>
    protected virtual bool RuleMatches(Rule r, IItem item, XPathContextMajor context, RuleSearchState pre) =>
        r.IsAlwaysMatches || r.Matches(item, context);

    /// <inheritdoc/>
    public override Rule? GetRule(IItem item, IXPathContext context, Func<Rule, bool>? filter)
    {
        if (_stackFrameSlotsNeeded > 0)
        {
            context = MakeNewContext(context);
        }
        Rule? bestRule = null;
        switch (item)
        {
            case INodeInfo node:
                {
                    RuleChain unnamedNodeChain;
                    switch (node.NodeKind)
                    {
                        case SaxonType.Document:
                            unnamedNodeChain = _documentRuleChain;
                            break;
                        case SaxonType.Element:
                            {
                                unnamedNodeChain = _unnamedElementRuleChain;
                                var namedNodeChain = node.HasFingerprint
                                    ? (_namedElementRuleChains.TryGetValue(node.Fingerprint, out var c) ? c : null)
                                    : GetNamedRuleChain(context, SaxonType.Element, node.NamespaceUri, node.LocalPart);
                                if (namedNodeChain is not null)
                                {
                                    bestRule = SearchRuleChain(item, context, null, namedNodeChain,
                                        MakeRuleSearchState(namedNodeChain, context), filter);
                                }
                                break;
                            }
                        case SaxonType.Attribute:
                            {
                                unnamedNodeChain = _unnamedAttributeRuleChain;
                                var namedNodeChain = node.HasFingerprint
                                    ? (_namedAttributeRuleChains.TryGetValue(node.Fingerprint, out var c) ? c : null)
                                    : GetNamedRuleChain(context, SaxonType.Attribute, node.NamespaceUri, node.LocalPart);
                                if (namedNodeChain is not null)
                                {
                                    bestRule = SearchRuleChain(item, context, null, namedNodeChain,
                                        MakeRuleSearchState(namedNodeChain, context), filter);
                                }
                                break;
                            }
                        case SaxonType.Text:
                            unnamedNodeChain = _textRuleChain;
                            break;
                        case SaxonType.Comment:
                            unnamedNodeChain = _commentRuleChain;
                            break;
                        case SaxonType.ProcessingInstruction:
                            unnamedNodeChain = _processingInstructionRuleChain;
                            break;
                        case SaxonType.Namespace:
                            unnamedNodeChain = _namespaceRuleChain;
                            break;
                        default:
                            throw new InvalidOperationException("Unknown node kind");
                    }
                    bestRule = SearchRuleChain(item, context, bestRule, unnamedNodeChain,
                        MakeRuleSearchState(unnamedNodeChain, context), filter);
                    return SearchRuleChain(item, context, bestRule, _genericRuleChain,
                        MakeRuleSearchState(_genericRuleChain, context), filter);
                }
            case AtomicValue:
                bestRule = SearchRuleChain(item, context, bestRule, _atomicValueRuleChain,
                    MakeRuleSearchState(_atomicValueRuleChain, context), filter);
                return SearchRuleChain(item, context, bestRule, _genericRuleChain,
                    MakeRuleSearchState(_genericRuleChain, context), filter);
            case IFunctionItem:
                bestRule = SearchRuleChain(item, context, bestRule, _functionItemRuleChain,
                    MakeRuleSearchState(_functionItemRuleChain, context), filter);
                return SearchRuleChain(item, context, bestRule, _genericRuleChain,
                    MakeRuleSearchState(_genericRuleChain, context), filter);
            default:
                return null;
        }
    }

    /// <summary>Searches a chain for a rule that matches an item, passes a filter, and is better
    /// than the best found so far.</summary>
    /// <param name="item">The item.</param>
    /// <param name="context">The dynamic context.</param>
    /// <param name="bestRule">The best rule found so far, or null.</param>
    /// <param name="chain">The chain.</param>
    /// <param name="ruleSearchState">The search state.</param>
    /// <param name="filter">The filter, or null for all rules.</param>
    /// <returns>The best rule.</returns>
    protected virtual Rule? SearchRuleChain(IItem item, IXPathContext context, Rule? bestRule, RuleChain? chain,
        RuleSearchState ruleSearchState, Func<Rule, bool>? filter)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var head = chain?.Head;
        var contextMajor = context.MajorContext;
        while (head is not null)
        {
            if (filter is null || filter(head))
            {
                if (bestRule is not null)
                {
                    var rank = head.CompareRank(bestRule);
                    if (rank < 0)
                    {
                        break;
                    }
                    if (rank == 0)
                    {
                        if (RuleMatches(head, item, contextMajor, ruleSearchState))
                        {
                            ReportAmbiguity(item, bestRule, head, context);
                            // choose whichever one comes last (assuming the error wasn't fatal)
                            bestRule = bestRule.Sequence > head.Sequence ? bestRule : head;
                            break;
                        }
                    }
                    else if (RuleMatches(head, item, contextMajor, ruleSearchState))
                    {
                        bestRule = head;
                    }
                }
                else if (RuleMatches(head, item, contextMajor, ruleSearchState))
                {
                    bestRule = head;
                    if (RecoveryPolicy == RecoveryPolicy.RecoverSilently)
                    {
                        break; // choose the first match; rules within a chain are in order of rank
                    }
                }
            }
            head = head.Next;
        }
        return bestRule;
    }

    /// <summary>Reports that two rules with the same precedence and priority match an item:
    /// an error (XTDE0540) or a warning, depending on the recovery policy.</summary>
    /// <param name="item">The item.</param>
    /// <param name="r1">One rule.</param>
    /// <param name="r2">The other.</param>
    /// <param name="context">The dynamic context.</param>
    /// <remarks>A warning goes to the configuration's logger, where the Java sends it to the
    /// controller's error reporter.</remarks>
    protected virtual void ReportAmbiguity(IItem item, Rule r1, Rule r2, IXPathContext context)
    {
        if (RecoveryPolicy == RecoveryPolicy.RecoverSilently)
        {
            return;
        }
        // don't report an error if the conflict is between two branches of the same union pattern
        if (r1.Sequence == r2.Sequence)
        {
            return;
        }
        const string errorCode = "XTDE0540";
        var path = item is INodeInfo node ? Navigator.GetPath(node) : item.ToShortString();
        var pat1 = r1.Pattern;
        var pat2 = r2.Pattern;
        string message;
        if (r1.Action == r2.Action)
        {
            // This can happen where the same rule is included more than once
            message = "Ambiguous rule match for " + path + ". " +
                "Matches \"" + ShowPattern(pat1) + "\" on line " + pat1.Location.LineNumber +
                " of " + pat1.Location.SystemId +
                ", a rule which appears in the stylesheet more than once, because the containing module was included more than once";
        }
        else
        {
            message = "Ambiguous rule match for " + path + '\n' +
                "Matches both \"" + ShowPattern(pat1) + "\" on line " + pat1.Location.LineNumber +
                " of " + pat1.Location.SystemId +
                "\nand \"" + ShowPattern(pat2) + "\" on line " + pat2.Location.LineNumber +
                " of " + pat2.Location.SystemId;
        }
        switch (RecoveryPolicy)
        {
            case RecoveryPolicy.DoNotRecover:
                throw new XPathException(message, errorCode, Location);
            case RecoveryPolicy.RecoverWithWarnings:
                context.Controller!.Warning(message, errorCode, Location);
                break;
        }
    }

    private static string ShowPattern(MatchPattern p) =>
        Whitespace.CollapseWhitespace(StringView.Of(p.ToShortString()).Tidy()).ToString();

    /// <inheritdoc/>
    public override void ProcessRules(Action<Rule> action)
    {
        ProcessRuleChain(_documentRuleChain, action);
        ProcessRuleChain(_unnamedElementRuleChain, action);
        ProcessRuleChains(_namedElementRuleChains, action);
        ProcessRuleChain(_unnamedAttributeRuleChain, action);
        ProcessRuleChains(_namedAttributeRuleChains, action);
        ProcessRuleChain(_textRuleChain, action);
        ProcessRuleChain(_commentRuleChain, action);
        ProcessRuleChain(_processingInstructionRuleChain, action);
        ProcessRuleChain(_namespaceRuleChain, action);
        ProcessRuleChain(_genericRuleChain, action);
        ProcessRuleChain(_atomicValueRuleChain, action);
        ProcessRuleChain(_functionItemRuleChain, action);
    }

    private static void ProcessRuleChains(Dictionary<int, RuleChain> chains, Action<Rule> action)
    {
        foreach (var chain in chains.Values)
        {
            ProcessRuleChain(chain, action);
        }
    }

    /// <summary>Does something with every rule of a chain.</summary>
    /// <param name="chain">The chain, or null.</param>
    /// <param name="action">What to do with each rule.</param>
    public static void ProcessRuleChain(RuleChain? chain, Action<Rule> action)
    {
        if (action is null)
        {
            throw new ArgumentNullException(nameof(action));
        }
        for (var r = chain?.Head; r is not null; r = r.Next)
        {
            action(r);
        }
    }

    /// <inheritdoc/>
    public override int MaxPrecedence
    {
        get
        {
            var max = 0;
            ProcessRules(r => max = Math.Max(max, r.Precedence));
            return max;
        }
    }

    /// <inheritdoc/>
    public override void ComputeRankings(int start)
    {
        var rules = new List<Rule>(100);
        ProcessRules(rules.Add);
        // A stable sort, as the Java's List.sort is
        var sorted = rules.Select((r, i) => (r, i))
            .OrderBy(x => x, Comparer<(Rule r, int i)>.Create((x, y) =>
            {
                var c = x.r.CompareComputedRank(y.r);
                return c != 0 ? c : x.i.CompareTo(y.i);
            }))
            .Select(x => x.r)
            .ToList();
        var rank = start;
        for (var i = 0; i < sorted.Count; i++)
        {
            if (i > 0 && sorted[i - 1].CompareComputedRank(sorted[i]) != 0)
            {
                rank++;
            }
            sorted[i].Rank = rank;
        }
        _highestRank = start + sorted.Count;
    }

    /// <inheritdoc/>
    public override int MaxRank => _highestRank;

    /// <summary>Gives each component reference in the mode's patterns and template rules a binding slot.</summary>
    /// <param name="pack">The package being compiled.</param>
    public override void AllocateAllBindingSlots(Style.StylesheetPackage pack)
    {
        if (DeclaringComponent!.DeclaringPackage == pack && !BindingSlotsAllocated)
        {
            ForceAllocateAllBindingSlots(pack, this, DeclaringComponent.ComponentBindings);
            BindingSlotsAllocated = true;
        }
    }

    /// <summary>Gives each component reference in a mode's patterns and template rules a binding slot.</summary>
    /// <param name="pack">The package being compiled.</param>
    /// <param name="mode">The mode.</param>
    /// <param name="bindings">The component bindings the slots index.</param>
    public static void ForceAllocateAllBindingSlots(Style.StylesheetPackage pack, SimpleMode mode, IList<ComponentBinding> bindings)
    {
        if (mode is null)
        {
            throw new ArgumentNullException(nameof(mode));
        }
        // A rule can appear twice, for example at different import precedences or because the
        // match pattern is a union pattern, or because it is used in more than one mode: only
        // allocate slots once
        var rulesProcessed = new HashSet<TemplateRule>();
        mode.ProcessRules(r =>
        {
            AllocateBindingSlotsRecursive(pack, mode, r.Pattern, bindings);
            var tr = (TemplateRule)r.Action;
            if (tr.Body is not null && rulesProcessed.Add(tr))
            {
                AllocateBindingSlotsRecursive(pack, mode, tr.Body, bindings);
            }
        });
    }

    /// <summary>Allocates stack frame slots for the local variables of all the mode's patterns.</summary>
    public void AllocateAllPatternSlots()
    {
        var count = 0;
        var slotManager = new SlotManager();
        ProcessRules(r => count = Math.Max(count, r.Pattern.AllocateSlots(slotManager, 0)));
        _stackFrameSlotsNeeded = count;
    }

    /// <inheritdoc/>
    public override int StackFrameSlotsNeeded => _stackFrameSlotsNeeded;

    /// <summary>Sets the number of stack frame slots the mode's patterns need.</summary>
    /// <param name="slots">The number of slots.</param>
    public void SetStackFrameSlotsNeeded(int slots) => _stackFrameSlotsNeeded = slots;

    /// <inheritdoc/>
    public override void ExplainTemplateRules(ExpressionPresenter presenter)
    {
        try
        {
            ProcessRules(r => r.Export(presenter, IsDeclaredStreamable), new RuleGroupExplainAction(presenter));
        }
        catch (XPathException)
        {
            // can't happen, and doesn't matter if it does
        }
    }

    /// <inheritdoc/>
    public override void ExportTemplateRules(ExpressionPresenter presenter) =>
        ProcessRules(r => r.Export(presenter, IsDeclaredStreamable));

    /// <summary>Does something with every rule, telling a group action where each group of rules
    /// starts and ends.</summary>
    /// <param name="action">What to do with each rule.</param>
    /// <param name="group">What to do at the start and end of each group, or null.</param>
    public void ProcessRules(Action<Rule> action, IRuleGroupAction? group)
    {
        ProcessRuleChain(_documentRuleChain, action, SetGroup(group, "document-node()"));
        ProcessRuleChain(_unnamedElementRuleChain, action, SetGroup(group, "element()"));
        ProcessRuleChains(_namedElementRuleChains, 32, action, SetGroup(group, "namedElements"));
        ProcessRuleChain(_unnamedAttributeRuleChain, action, SetGroup(group, "attribute()"));
        ProcessRuleChains(_namedAttributeRuleChains, 8, action, SetGroup(group, "namedAttributes"));
        ProcessRuleChain(_textRuleChain, action, SetGroup(group, "text()"));
        ProcessRuleChain(_commentRuleChain, action, SetGroup(group, "comment()"));
        ProcessRuleChain(_processingInstructionRuleChain, action, SetGroup(group, "processing-instruction()"));
        ProcessRuleChain(_namespaceRuleChain, action, SetGroup(group, "namespace()"));
        ProcessRuleChain(_genericRuleChain, action, SetGroup(group, "node()"));
        ProcessRuleChain(_atomicValueRuleChain, action, SetGroup(group, "atomicValue"));
        ProcessRuleChain(_functionItemRuleChain, action, SetGroup(group, "function()"));
    }

    /// <summary>Sets the label of a group action.</summary>
    /// <param name="group">The group action, or null.</param>
    /// <param name="type">The label: the kind of rules in the group.</param>
    /// <returns>The group action.</returns>
    protected static IRuleGroupAction? SetGroup(IRuleGroupAction? group, string type)
    {
        group?.SetLabel(type);
        return group;
    }

    private static void ProcessRuleChains(Dictionary<int, RuleChain> chains, int javaCapacity, Action<Rule> action, IRuleGroupAction? group)
    {
        if (chains.Count > 0)
        {
            group?.Start();
            // In the order of the Java's IntHashMap, as explain shows it.
            foreach (var entry in Z.IntHashMapOrder.Order(chains, javaCapacity))
            {
                group?.Start(entry.Key);
                ProcessRuleChain(entry.Value, action);
                group?.End();
            }
            group?.End();
        }
    }

    private static void ProcessRuleChain(RuleChain? chain, Action<Rule> action, IRuleGroupAction? group)
    {
        var r = chain?.Head;
        if (r is not null)
        {
            group?.Start();
            for (; r is not null; r = r.Next)
            {
                action(r);
            }
            group?.End();
        }
    }

    /// <summary>What to do at the start and end of each group of rules, as
    /// <see cref="ProcessRules(Action{Rule}, IRuleGroupAction?)"/> walks them (Java
    /// <c>RuleGroupAction</c>).</summary>
    public interface IRuleGroupAction
    {
        /// <summary>Sets the label of the next group.</summary>
        /// <param name="s">The label.</param>
        void SetLabel(string s);

        /// <summary>The start of a group.</summary>
        void Start();

        /// <summary>The start of a group of rules for one name.</summary>
        /// <param name="i">The name's fingerprint.</param>
        void Start(int i);

        /// <summary>The end of a group.</summary>
        [System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Justification = "The Java's name, end().")]
        void End();
    }

    private sealed class RuleGroupExplainAction(ExpressionPresenter presenter) : IRuleGroupAction
    {
        private string? _type;

        public void Start()
        {
            presenter.StartElement("ruleSet");
            presenter.EmitAttribute("type", _type);
        }

        public void SetLabel(string type) => _type = type;

        public void Start(int i)
        {
            presenter.StartElement("ruleChain");
            presenter.EmitAttribute("key", presenter.NamePool.GetClarkName(i));
        }

        public void End() => presenter.EndElement();
    }
}
