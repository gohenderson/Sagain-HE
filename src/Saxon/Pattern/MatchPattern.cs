// Ported from net/sf/saxon/pattern/Pattern.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Api;
using Saxon.Expr;
using Saxon.Expr.Elab;
using Saxon.Expr.Instruct;
using Saxon.Expr.Parser;
using Saxon.Functions;
using Saxon.Om;
using Saxon.Pattern.NodeTest;
using Saxon.Trans;
using Saxon.Tree.Iter;
using Saxon.Type;
using Saxon.Type.GNode;

namespace Saxon.Pattern;

/// <summary>
/// An XSLT pattern, as in <c>xsl:template match="..."</c>: a test whether an item matches.
/// Patterns sit in the expression tree as pseudo-expressions; their effective boolean value is
/// whether the context item matches. (Java <c>Pattern</c>, renamed because a class can't share
/// the name of its namespace.)
/// </summary>
/// <remarks>
/// <para>Each of the Java's methods that returns a pattern where the base class returns an
/// expression (<c>simplify</c>, <c>typeCheck</c>, <c>optimize</c> and <c>copy</c>) is a
/// pattern method here (<see cref="SimplifyPattern"/>, <see cref="TypeCheckPattern"/>,
/// <see cref="OptimizePattern"/>, <see cref="CopyPattern"/>), and the expression method calls
/// it, as .NET Framework has no covariant return types.</para>
/// <para>Not ported: the streaming methods. (Java override not needed: <c>export</c>, the
/// abstract <see cref="Expression.Export"/> declares it.)</para>
/// </remarks>
public abstract class MatchPattern : PseudoExpression
{
    private double _priority = 0.5;

    /// <summary>
    /// Compiles a pattern from its text.
    /// </summary>
    /// <param name="pattern">The pattern's text.</param>
    /// <param name="env">The static context.</param>
    /// <param name="packageData">The package (unused, as in the Java).</param>
    /// <returns>The pattern, simplified.</returns>
    /// <exception cref="XPathException">The pattern isn't valid.</exception>
    public static MatchPattern Make(string pattern, IStaticContext env, PackageData? packageData)
    {
        var parser = new PatternParser(env);
        var pat = parser.ParsePattern(pattern, env);
        pat.SetRetainedStaticContext(env.MakeRetainedStaticContext());
        return pat.SimplifyPattern();
    }

    /// <summary>Replaces each call on <c>current()</c> below an expression with a reference to a variable.</summary>
    /// <param name="exp">The expression.</param>
    /// <param name="binding">The variable that holds the current item.</param>
    protected static void ReplaceCurrent(Expression exp, ILocalBinding binding)
    {
        foreach (var o in exp.Operands())
        {
            var child = o.ChildExpression;
            if (child.IsCallOn<Current>())
            {
                o.ChildExpression = new LocalVariableReference(binding);
            }
            else
            {
                ReplaceCurrent(child, binding);
            }
        }
    }

    /// <summary>Whether a pattern refers to local variables (as one in a stylesheet function can).</summary>
    /// <param name="pattern">The pattern, or null.</param>
    public static bool PatternContainsVariable(MatchPattern? pattern) =>
        pattern is not null && (pattern.Dependencies & StaticProperty.DependsOnLocalVariables) != 0;

    /// <inheritdoc/>
    public override bool IsLiftable(bool forStreaming) => false;

    /// <summary>
    /// Replaces calls on <c>current()</c> in the pattern's predicates with references to a
    /// variable (for a pattern used outside a template's match, where <c>current()</c> is the
    /// item being matched).
    /// </summary>
    /// <param name="binding">The variable.</param>
    public virtual void BindCurrent(ILocalBinding binding)
    {
    }

    /// <summary>Whether the pattern can match nodes in the current group (<c>xsl:for-each-group</c>).</summary>
    public virtual bool MatchesCurrentGroup => false;

    /// <summary>The pattern's text as written, for diagnostics; null if not known.</summary>
    public string? OriginalText { get; set; }

    /// <summary>
    /// Whether a dynamic error while matching is a warning, and the item doesn't match (true,
    /// the default), or an error.
    /// </summary>
    public bool IsRecoverable { get; set; } = true;

    /// <summary>
    /// Deals with an error while matching: XTDE0640 (a circularity) and errors in a pattern
    /// that isn't recoverable are thrown; others are warnings, and the item doesn't match.
    /// </summary>
    /// <remarks>The Java gives the warning to the controller's error reporter; the port writes
    /// it to the configuration's logger, as <see cref="Expression.Warning"/> does.</remarks>
    /// <param name="ex">The error.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">The error, if it's to be thrown.</exception>
    protected void HandleDynamicError(XPathException ex, IXPathContext context)
    {
        if (ex.HasErrorCode("XTDE0640"))
        {
            throw ex;
        }
        if (!IsRecoverable)
        {
            throw ex;
        }
        (context ?? throw new ArgumentNullException(nameof(context))).Controller!.Warning(
            "An error occurred matching pattern {" + this + "}: " + ex.Message,
            ex.ErrorCodeQName?.EQName ?? "Q{" + NamespaceUri.Err + "}XXXX9999", Location);
    }

    /// <summary>Simplifies the pattern (Java <c>simplify</c>).</summary>
    /// <returns>The pattern, perhaps a new one.</returns>
    public virtual MatchPattern SimplifyPattern() => this;

    /// <inheritdoc/>
    public sealed override Expression Simplify() => SimplifyPattern();

    /// <summary>Type-checks the pattern (Java <c>typeCheck</c>).</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">The context item's static type.</param>
    /// <returns>The pattern, perhaps a new one.</returns>
    public virtual MatchPattern TypeCheckPattern(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        TypeCheckChildren(visitor, contextInfo);
        return this;
    }

    /// <inheritdoc/>
    public sealed override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo) =>
        TypeCheckPattern(visitor, contextInfo);

    /// <summary>Optimizes the pattern (Java <c>optimize</c>).</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">The context item's static type.</param>
    /// <returns>The pattern, perhaps a new one.</returns>
    public virtual MatchPattern OptimizePattern(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo) => this;

    /// <inheritdoc/>
    public sealed override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo) =>
        OptimizePattern(visitor, contextInfo);

    /// <summary>Copies the pattern (Java <c>copy</c>).</summary>
    /// <param name="rebindings">Variables to rebind in the copy.</param>
    /// <returns>The copy.</returns>
    public abstract MatchPattern CopyPattern(RebindingMap rebindings);

    /// <inheritdoc/>
    public sealed override Expression Copy(RebindingMap rebindings) => CopyPattern(rebindings);

    /// <summary>The dependencies: none, unless a subclass says otherwise.</summary>
    public override int Dependencies => 0;

    /// <summary>
    /// Allocates slots for the local variables in the pattern's predicates.
    /// </summary>
    /// <param name="slotManager">The slot manager of the component the pattern is in.</param>
    /// <param name="nextFree">The next free slot.</param>
    /// <returns>The next free slot after those allocated.</returns>
    public virtual int AllocateSlots(SlotManager slotManager, int nextFree) => nextFree;

    /// <summary>Whether the pattern can be matched without looking ahead in a stream.</summary>
    public virtual bool IsMotionless => true;

    /// <summary>Whether the context item matches.</summary>
    /// <param name="context">The dynamic context.</param>
    public sealed override bool EffectiveBooleanValue(IXPathContext context) =>
        MatchesItem(context.ContextItem!, context);

    /// <summary>
    /// Whether an item matches, with dynamic errors dealt with as <see cref="HandleDynamicError"/>
    /// says.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="context">The dynamic context.</param>
    public bool MatchesItem(IItem item, IXPathContext context)
    {
        try
        {
            return Matches(item, context);
        }
        catch (XPathException.Circularity)
        {
            throw;
        }
        catch (XPathException.StackOverflow)
        {
            throw;
        }
        catch (XPathException ex)
        {
            HandleDynamicError(ex, context);
            return false;
        }
    }

    /// <summary>Whether an item matches.</summary>
    /// <param name="item">The item.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">A dynamic error while matching.</exception>
    public abstract bool Matches(IItem item, IXPathContext context);

    /// <summary>
    /// Whether a node matches, where the pattern's path may only reach up as far as an anchor
    /// node (for <c>xsl:number</c> and streaming).
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="anchor">The anchor, or null for none.</param>
    /// <param name="context">The dynamic context.</param>
    public virtual bool MatchesBeneathAnchor(INodeInfo node, INodeInfo? anchor, IXPathContext context) =>
        Matches(node, context);

    /// <summary>All the nodes of a document that match.</summary>
    /// <param name="document">The document.</param>
    /// <param name="context">The dynamic context.</param>
    public virtual ISequenceIterator SelectNodes(ITreeInfo document, IXPathContext context)
    {
        var doc = document.RootNode;
        var uType = UType;
        if (Type.UType.Document.Subsumes(uType))
        {
            return MatchesItem(doc, context) ? SingletonIterator.MakeIterator(doc) : EmptyIterator.Instance;
        }
        if (Type.UType.Attribute.Subsumes(uType))
        {
            var allElements = doc.IterateDescendantAxis(NodeKindType.Element);
            var allAttributes = MappingIterator.Map(allElements,
                item => ((INodeInfo)item).IterateAttributeAxis(AnyGNode.Instance));
            return ItemMappingIterator.Filter(allAttributes, item => MatchesItem(item, context));
        }
        if (Type.UType.Namespace.Subsumes(uType))
        {
            var allElements = doc.IterateDescendantAxis(NodeKindType.Element);
            var allNamespaces = MappingIterator.Map(allElements,
                item => ((INodeInfo)item).IterateNamespaceAxis(AnyGNode.Instance));
            return ItemMappingIterator.Filter(allNamespaces, item => MatchesItem(item, context));
        }
        if (Type.UType.ChildNodeKinds.Subsumes(uType))
        {
            INodePredicate nodeTest = uType.Equals(Type.UType.Element)
                ? NodeKindType.Element
                : NodePredicateLambda.Of(uType.Matches);
            var allChildren = doc.IterateDescendantAxis(nodeTest);
            return ItemMappingIterator.Filter(allChildren, item => MatchesItem(item, context));
        }
        var all = uType.Subsumes(Type.UType.Document)
            ? doc.IterateDescendantOrSelfAxis(AnyGNode.Instance)
            : doc.IterateDescendantAxis(AnyGNode.Instance);
        var attributesOrSelf = MappingIterator.Map(all, item =>
        {
            ISequenceIterator mapper = SingletonIterator.MakeIterator(item);
            if (uType.Subsumes(Type.UType.Namespace))
            {
                mapper = new ConcatenatingIterator(mapper, ((INodeInfo)item).IterateNamespaceAxis(AnyGNode.Instance));
            }
            if (uType.Subsumes(Type.UType.Attribute))
            {
                mapper = new ConcatenatingIterator(mapper, ((INodeInfo)item).IterateAttributeAxis(AnyGNode.Instance));
            }
            return mapper;
        });
        return ItemMappingIterator.Filter(attributesOrSelf, item => MatchesItem(item, context));
    }

    /// <summary>The kinds of item the pattern can match.</summary>
    public abstract UType UType { get; }

    /// <summary>The most specific item type that every matching item has.</summary>
    public abstract override IItemType ItemType { get; }

    /// <summary>
    /// The fingerprint of the name every matching node of a kind must have, or -1 if there's no
    /// single name.
    /// </summary>
    /// <param name="nodeKind">The node kind.</param>
    public virtual int GetFingerprint(int nodeKind) => -1;

    /// <summary>Sets the default priority (as a union pattern's is set).</summary>
    /// <param name="priority">The priority.</param>
    public void SetPriority(double priority) => _priority = priority;

    /// <summary>The priority of a template rule with this pattern and no <c>priority</c> attribute.</summary>
    public virtual double DefaultPriority => _priority;

    /// <summary>The pattern as written, or else as <see cref="Reconstruct"/> gives it.</summary>
    public override string ToString() => OriginalText ?? Reconstruct();

    /// <summary>The pattern rebuilt as text, from its parts.</summary>
    public virtual string Reconstruct() => "pattern matching " + ItemType;

    /// <summary>The host language: XSLT.</summary>
    public virtual HostLanguage HostLanguage => HostLanguage.XSLT;

    /// <summary>
    /// The pattern for a mode with <c>typed="strict"</c> or <c>"lax"</c>; in Saxon-HE, which has
    /// no schemas, the pattern itself.
    /// </summary>
    /// <param name="val">The value of the mode's <c>typed</c> attribute.</param>
    public virtual MatchPattern ConvertToTypedPattern(string val) => this;

    /// <inheritdoc/>
    public override MatchPattern ToPattern(Configuration config, bool firstInPath) => this;

    /// <inheritdoc/>
    public override string ToShortString() => ToString();

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new PatternElaborator();

    private sealed class PatternElaborator : BooleanElaborator
    {
        public override BooleanEvaluator ElaborateForBoolean()
        {
            var pat = (MatchPattern)Expression;
            return context => pat.MatchesItem(context.ContextItem!, context);
        }
    }
}
