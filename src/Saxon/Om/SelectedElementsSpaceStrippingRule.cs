// Ported from net/sf/saxon/om/SelectedElementsSpaceStrippingRule.java and
// net/sf/saxon/event/Stripper.java (StripRuleTarget) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Event;
using Sagain.Pattern;
using Sagain.Pattern.QName;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Trans.Rules;
using Sagain.Type;
using Sagain.Type.GNode;

namespace Sagain.Om;

/// <summary>
/// The whitespace-stripping rules of a stylesheet's <c>xsl:strip-space</c> and
/// <c>xsl:preserve-space</c> declarations. (Java <c>SelectedElementsSpaceStrippingRule</c>.)
/// </summary>
/// <remarks>
/// The rules for specific element names are indexed by the name's
/// <see cref="StructuredQName"/>, where the Java uses a <c>NodeName</c> made from the
/// fingerprint: the two have the same equality. SEF export isn't ported.
/// </remarks>
internal class SelectedElementsSpaceStrippingRule : ISpaceStrippingRule
{
    private readonly Dictionary<StructuredQName, Rule> _namedElementRules = new(32);
    private readonly bool _rejectDuplicates;
    private Rule? _anyElementRule;
    private Rule? _unnamedElementRuleChain;
    private int _sequence;

    /// <summary>What a rule does: strip or preserve whitespace. (Java <c>Stripper.StripRuleTarget</c>.)</summary>
    public sealed class StripRuleTarget : IRuleTarget
    {
        private StripRuleTarget()
        {
        }

        /// <summary>Strip whitespace (<c>xsl:strip-space</c>). (Java <c>Stripper.STRIP</c>.)</summary>
        public static StripRuleTarget Strip { get; } = new();

        /// <summary>Preserve whitespace (<c>xsl:preserve-space</c>). (Java <c>Stripper.PRESERVE</c>.)</summary>
        public static StripRuleTarget Preserve { get; } = new();

        /// <inheritdoc/>
        public void RegisterRule(Rule rule)
        {
            // Nothing to record.
        }

        /// <inheritdoc/>
        public void Export(ExpressionPresenter output)
        {
            // no-op
        }
    }

    /// <summary>Creates an empty set of rules.</summary>
    /// <param name="rejectDuplicates">Whether conflicting rules with the same precedence are an
    /// error (XTSE0270), as they are in XSLT 3.0.</param>
    public SelectedElementsSpaceStrippingRule(bool rejectDuplicates)
    {
        _rejectDuplicates = rejectDuplicates;
    }

    /// <inheritdoc/>
    public int IsSpacePreserving(INodeName nodeName, ISchemaType? schemaType)
    {
        var rule = GetRule(nodeName);
        if (rule is null)
        {
            return Stripper.AlwaysPreserve;
        }
        return rule.Action == StripRuleTarget.Preserve ? Stripper.AlwaysPreserve : Stripper.StripDefault;
    }

    /// <summary>Adds a rule for elements whose names match a name test.</summary>
    /// <param name="test">The name test.</param>
    /// <param name="action">Strip or preserve.</param>
    /// <param name="module">The stylesheet module the declaration is in.</param>
    /// <param name="lineNumber">The declaration's line number (unused, as in the Java).</param>
    /// <exception cref="XPathException">A conflicting rule has the same precedence (XTSE0270).</exception>
    public void AddRule(IQNameTest test, StripRuleTarget action, Style.StylesheetModule module, int lineNumber)
    {
        if (module is null)
        {
            throw new ArgumentNullException(nameof(module));
        }
        var precedence = module.Precedence;
        var minImportPrecedence = module.MinImportPrecedence;
        IItemType type = new NamedXNodeType(SaxonType.Element, test, module.Configuration);
        var pattern = new ItemTypePattern(type);
        AddRule(pattern, action, precedence, minImportPrecedence);
    }

    /// <summary>Adds a rule.</summary>
    /// <param name="pattern">The pattern: an element test.</param>
    /// <param name="action">Strip or preserve.</param>
    /// <param name="precedence">The declaration's import precedence.</param>
    /// <param name="minImportPrecedence">The lowest precedence among the modules it imports.</param>
    /// <exception cref="XPathException">A conflicting rule has the same precedence (XTSE0270).</exception>
    public void AddRule(MatchPattern pattern, StripRuleTarget action, int precedence, int minImportPrecedence)
    {
        if (pattern is null)
        {
            throw new ArgumentNullException(nameof(pattern));
        }
        var priority = pattern.DefaultPriority;
        var newRule = new Rule(pattern, action, precedence, minImportPrecedence, priority, _sequence++, 0);
        var prio = priority == 0 ? 2 : priority == -0.25 ? 1 : 0;
        newRule.Rank = (precedence << 18) + (prio << 16) + _sequence;
        var type = pattern.ItemType;
        var test = ReferenceEquals(type, NodeKindType.Element) ? AnyQNameTest.Instance : ((NamedXNodeType)type).AllowedNodeNames;
        if (test is AnyQNameTest)
        {
            newRule.IsAlwaysMatches = true;
            _anyElementRule = AddRuleToList(newRule, _anyElementRule, true);
        }
        else if (test is SpecificQNameTest sqt)
        {
            newRule.IsAlwaysMatches = true;
            var key = sqt.NamePool.GetUnprefixedQName(sqt.Fingerprint)!;
            _namedElementRules.TryGetValue(key, out var chain);
            _namedElementRules[key] = AddRuleToList(newRule, chain, true);
        }
        else
        {
            _unnamedElementRuleChain = AddRuleToList(newRule, _unnamedElementRuleChain, false);
        }
    }

    private Rule AddRuleToList(Rule newRule, Rule? list, bool dropRemainder)
    {
        if (list is null)
        {
            return newRule;
        }
        var precedence = newRule.Precedence;
        Rule? rule = list;
        Rule? prev = null;
        while (rule is not null)
        {
            if (rule.Precedence <= precedence)
            {
                if (_rejectDuplicates && rule.Precedence == precedence && rule.Action != newRule.Action)
                {
                    throw new XPathException(
                        "There are conflicting xsl:strip-space and xsl:preserve-space declarations for " +
                        rule.Pattern + " at the same import precedence", "XTSE0270");
                }
                newRule.Next = dropRemainder ? null : rule;
                if (prev is null)
                {
                    return newRule;
                }
                prev.Next = newRule;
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
        return list;
    }

    /// <summary>The rule that applies to an element name, or null if none does.</summary>
    /// <param name="nodeName">The element's name.</param>
    public Rule? GetRule(INodeName nodeName)
    {
        if (nodeName is null)
        {
            throw new ArgumentNullException(nameof(nodeName));
        }
        _namedElementRules.TryGetValue(nodeName.StructuredQName, out var bestRule);
        if (_unnamedElementRuleChain is not null)
        {
            bestRule = SearchRuleChain(nodeName, bestRule, _unnamedElementRuleChain);
        }
        if (_anyElementRule is not null)
        {
            bestRule = SearchRuleChain(nodeName, bestRule, _anyElementRule);
        }
        return bestRule;
    }

    private static Rule? SearchRuleChain(INodeName nodeName, Rule? bestRule, Rule? head)
    {
        while (head is not null)
        {
            if (bestRule is not null)
            {
                var rank = head.CompareRank(bestRule);
                if (rank < 0)
                {
                    break;
                }
                var test = ((NamedXNodeType)head.Pattern.ItemType).AllowedNodeNames;
                var matching = head.IsAlwaysMatches || test.Matches(nodeName.StructuredQName);
                if (matching)
                {
                    bestRule = head;
                }
                if (rank == 0)
                {
                    break;
                }
            }
            else if (head.IsAlwaysMatches)
            {
                bestRule = head;
                break;
            }
            else
            {
                var test = ((NamedXNodeType)head.Pattern.ItemType).AllowedNodeNames;
                if (test.Matches(nodeName.StructuredQName))
                {
                    bestRule = head;
                    break;
                }
            }
            head = head.Next;
        }
        return bestRule;
    }

    /// <summary>All the rules, highest rank first.</summary>
    public IEnumerable<Rule> RankedRules
    {
        get
        {
            var sorted = new SortedDictionary<int, Rule>();
            for (var rule = _anyElementRule; rule is not null; rule = rule.Next)
            {
                sorted[-rule.Rank] = rule;
            }
            for (var rule = _unnamedElementRuleChain; rule is not null; rule = rule.Next)
            {
                sorted[-rule.Rank] = rule;
            }
            foreach (var r in _namedElementRules.Values)
            {
                sorted[-r.Rank] = r;
            }
            return sorted.Values;
        }
    }

    /// <inheritdoc/>
    public ProxyReceiver? MakeStripper(IReceiver nextReceiver) => new Stripper(this, nextReceiver);
}
