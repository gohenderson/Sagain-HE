// Ported from net/sf/saxon/expr/SlashExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// A path expression <c>E1/E2</c> whose result isn't yet sorted: <c>E2</c> is evaluated with each
/// node <c>E1</c> delivers as the context. (Parsing wraps it in a <see cref="Sort.DocumentSorter"/>
/// where the result could be out of order.)
/// </summary>
/// <remarks>
/// <para>XPath 4.0's coercion of maps, arrays and other items on the left to GNodes
/// (<c>GNodeSequenceConverter</c>) isn't ported: in 4.0 mode the left operand is type-checked
/// against <c>gnode()*</c> as in the Java, without the conversion. The warning for an array
/// constructor after <c>/</c> comes with arrays (PR 5).</para>
/// <para>The rewrite of <c>copy-of</c> when streaming in <see cref="Optimize"/>, and streaming, aren't ported.</para>
/// </remarks>
internal class SlashExpression : BinaryExpression, IContextSwitchingExpression
{
    private bool _contextFree;
    private bool _indexingDisabled;

    /// <summary>Creates the path expression <c>start/step</c>.</summary>
    /// <param name="start">The left operand.</param>
    /// <param name="step">The right operand.</param>
    public SlashExpression(Expression start, Expression step)
        : base(start, OperatorSymbol.Slash, step)
    {
    }

    /// <inheritdoc/>
    protected override OperandRole GetOperandRole(int arg) =>
        arg == 0 ? OperandRole.FocusControllingSelect : OperandRole.FocusControlledAction;

    /// <summary>The left operand.</summary>
    public Expression Start
    {
        get => LhsExpression;
        set => LhsExpression = value;
    }

    /// <summary>The right operand.</summary>
    public Expression Step
    {
        get => RhsExpression;
        set => RhsExpression = value;
    }

    /// <inheritdoc/>
    public override string ExpressionName => "pathExpression";

    /// <inheritdoc/>
    public Expression SelectExpression => Start;

    /// <inheritdoc/>
    public Expression ActionExpression => Step;

    /// <summary>Stops the optimizer from using an index for this path.</summary>
    public void DisableIndexing() => _indexingDisabled = true;

    /// <inheritdoc/>
    public sealed override IItemType ItemType => Step.ItemType;

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) =>
        Step.GetStaticUType(Start.GetStaticUType(contextItemType));

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        Lhs.TypeCheck(visitor, contextInfo);
        if (Literal.IsEmptySequence(Start))
        {
            return Start;
        }
        var version = visitor.StaticContext.XPathVersion;
        var config = visitor.Configuration;
        Func<RoleDiagnostic> roleSupplier = () => new RoleDiagnostic(RoleDiagnostic.BinaryExpr, "/", 0, "XPTY0019");

        var tc = config.GetTypeChecker(false);
        var lhsType = version >= 40 ? SequenceType.GNodeSequence : SequenceType.NodeSequence;
        Start = tc.StaticTypeCheck(Start, lhsType, roleSupplier, visitor);
        var startType = Start.ItemType;
        if (ReferenceEquals(startType, ErrorType.Instance))
        {
            return Start;
        }
        var cit = config.MakeContextItemStaticInfo(startType).WithContextSetter(Start);
        Rhs.TypeCheck(visitor, cit);

        // Give a warning if people write a/[x = 3]
        if (RhsExpression is Ma.Arrays.SquareArrayConstructor sq && sq.NumberOfOperands == 1)
        {
            visitor.StaticContext.IssueWarning("An array constructor appears immediately after '/' or '//'. Perhaps " +
                "'/*[predicate]' was intended? If not, consider using '!' rather than '/' to remove this warning.",
                Trans.SaxonErrorCode.SXWN9028, sq.Location);
        }

        // A/B where A is //* or descendant-or-self::node()/x can often use the descendant axis.
        Expression? e2 = SimplifyDescendantPath(visitor.StaticContext);
        if (e2 is not null)
        {
            return e2.TypeCheck(visitor, contextInfo);
        }

        if (Start is ContextItemExpression && Step.HasSpecialProperty(StaticProperty.OrderedNodeset))
        {
            return Step;
        }
        if (Step is ContextItemExpression && Start.HasSpecialProperty(StaticProperty.OrderedNodeset))
        {
            return Start;
        }
        if (Step is AxisExpression { Axis: AxisInfo.Self } &&
            config.TypeHierarchy.IsSubType(startType, Step.ItemType))
        {
            return Start;
        }
        return this;
    }

    /// <summary>
    /// Rewrites <c>X/descendant-or-self::node()/child::Y</c> as <c>X/descendant::Y</c>, and
    /// similar paths; null if the path isn't one of them.
    /// </summary>
    /// <param name="env">The static context.</param>
    public SlashExpression? SimplifyDescendantPath(IStaticContext env)
    {
        if (env is null)
        {
            throw new ArgumentNullException(nameof(env));
        }
        var underlyingStep = Step;
        while (underlyingStep is FilterExpression filter)
        {
            if (filter.IsPositional(env.Configuration.TypeHierarchy))
            {
                return null;
            }
            underlyingStep = filter.SelectExpression;
        }
        if (underlyingStep is not AxisExpression underlyingAxisStep)
        {
            return null;
        }

        var start = Start;
        if (start is AxisExpression stax)
        {
            if (stax.Axis != AxisInfo.DescendantOrSelf)
            {
                return null;
            }
            var cie = new ContextItemExpression();
            ExpressionTool.CopyLocationInfo(this, cie);
            start = ExpressionTool.MakePathExpression(cie, stax.Copy(new RebindingMap()));
            ExpressionTool.CopyLocationInfo(this, start);
        }
        if (start is not SlashExpression startPath)
        {
            return null;
        }
        if (startPath.Step is not AxisExpression mid || mid.Axis != AxisInfo.DescendantOrSelf)
        {
            return null;
        }
        var test = mid.NodeTest;
        if (!(test is null || test is AnyGNodeType || test is AnyXNodeType))
        {
            return null;
        }

        var underlyingAxis = underlyingAxisStep.Axis;
        if (underlyingAxis is AxisInfo.Child or AxisInfo.Descendant or AxisInfo.DescendantOrSelf)
        {
            var newAxis = underlyingAxis == AxisInfo.DescendantOrSelf ? AxisInfo.DescendantOrSelf : AxisInfo.Descendant;
            Expression newStep = new AxisExpression(newAxis, underlyingAxisStep.NodeTest);
            ExpressionTool.CopyLocationInfo(this, newStep);
            underlyingStep = Step;
            var filters = new Stack<Expression>();
            while (underlyingStep is FilterExpression filter)
            {
                filters.Push(filter.Filter);
                underlyingStep = filter.SelectExpression;
            }
            while (filters.Count > 0)
            {
                newStep = new FilterExpression(newStep, filters.Pop());
                ExpressionTool.CopyLocationInfo(Step, newStep);
            }
            var newPath = ExpressionTool.MakePathExpression(startPath.Start, newStep);
            if (newPath is not SlashExpression newSlash)
            {
                return null;
            }
            ExpressionTool.CopyLocationInfo(this, newPath);
            newSlash._indexingDisabled = _indexingDisabled;
            return newSlash;
        }

        if (underlyingAxis == AxisInfo.Attribute)
        {
            // X//@a becomes X/descendant-or-self::element()/@a
            Expression newStep = new AxisExpression(AxisInfo.DescendantOrSelf, NodeKindType.Element);
            ExpressionTool.CopyLocationInfo(this, newStep);
            var e2 = ExpressionTool.MakePathExpression(startPath.Start, newStep);
            var e3 = ExpressionTool.MakePathExpression(e2, Step);
            if (e3 is not SlashExpression slash3)
            {
                return null;
            }
            ExpressionTool.CopyLocationInfo(this, e3);
            return slash3;
        }
        return null;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        if (contextInfo is null)
        {
            throw new ArgumentNullException(nameof(contextInfo));
        }
        var th = visitor.Configuration.TypeHierarchy;
        var opt = visitor.ObtainOptimizer();
        Lhs.Optimize(visitor, contextInfo);
        if (Literal.IsEmptySequence(Start))
        {
            return Literal.MakeEmptySequence();
        }
        var cit = visitor.Configuration.MakeContextItemStaticInfo(Start.ItemType).WithContextSetter(Start);
        Rhs.Optimize(visitor, cit);
        if (Literal.IsEmptySequence(Step))
        {
            return Literal.MakeEmptySequence();
        }
        if (Start is RootExpression && th.IsSubType(contextInfo.ItemType, NodeKindType.Document))
        {
            // the root of a document node is the node itself
            return Step;
        }
        // Try to simplify descendant-or-self::node()/child::node
        Expression? e2 = SimplifyDescendantPath(visitor.StaticContext);
        if (e2 is not null)
        {
            return e2.Optimize(visitor, contextInfo);
        }

        // Rewrite a/b[filter] as (a/b)[filter] to improve the chance of indexing
        if (!_indexingDisabled)
        {
            var firstStep = FirstStep;
            if (!(firstStep.IsCallOn<Functions.Doc>() || firstStep.IsCallOn<Functions.DocumentFn>()))
            {
                // Avoid the rewrite if the path starts with doc() for streaming reasons
                var lastStep = LastStep;
                if (lastStep is FilterExpression lastFilter && !lastFilter.IsPositional(th))
                {
                    var leading = LeadingSteps;
                    var p2 = ExpressionTool.MakePathExpression(leading, lastFilter.SelectExpression);
                    Expression f2 = new FilterExpression(p2, lastFilter.Filter);
                    ExpressionTool.CopyLocationInfo(this, f2);
                    return f2.Optimize(visitor, contextInfo);
                }
            }

            if (!visitor.IsOptimizeForStreaming)
            {
                var k = opt.ConvertPathExpressionToKey(this, visitor);
                if (k is not null)
                {
                    return k.TypeCheck(visitor, contextInfo).Optimize(visitor, contextInfo);
                }
            }
        }

        // Replace //x/y by descendant::y[parent::x] to eliminate the need for sorting
        // into document order, and to make the expression streamable
        e2 = TryToMakeSorted(visitor, contextInfo);
        if (e2 is not null)
        {
            return e2;
        }

        // Replace $x/child::abcd by a SimpleStepExpression, to avoid the need for creating
        // a new dynamic context at run-time.
        if (Step is AxisExpression)
        {
            if (!Value.Cardinality.AllowsMany(Start.Cardinality))
            {
                var sse = new SimpleStepExpression(Start, Step);
                ExpressionTool.CopyLocationInfo(this, sse);
                sse.ParentExpression = ParentExpression;
                return sse;
            }
            _contextFree = true;
        }

        if (Start is RootExpression && Step.IsCallOn<Functions.KeyFn>())
        {
            // This happens after optimizations to convert filter expressions to key() calls
            var keyCall = (SystemFunctionCall)Step;
            if (keyCall.Arity == 3 && keyCall.GetArg(2) is ContextItemExpression)
            {
                keyCall.SetArg(2, new RootExpression());
                keyCall.ParentExpression = ParentExpression;
                ExpressionTool.ResetStaticProperties(keyCall);
                return keyCall;
            }
        }
        return this;
    }

    /// <summary>
    /// Rewrites <c>descendant::X/child::Y</c> as <c>descendant::Y[parent::X]</c> (or, if the
    /// context item may not be a document node, <c>child::*/descendant::Y[parent::X]</c>), which
    /// needs no sort into document order.
    /// </summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextItemType">What is known about the context item.</param>
    /// <returns>The rewritten expression, or null if the path isn't of that form.</returns>
    public Expression? TryToMakeSorted(ExpressionVisitor visitor, ContextItemStaticInfo contextItemType)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        if (contextItemType is null)
        {
            throw new ArgumentNullException(nameof(contextItemType));
        }
        var th = visitor.Configuration.TypeHierarchy;
        var opt = visitor.ObtainOptimizer();
        var s1 = ExpressionTool.UnfilteredExpression(Start, false);
        if (!(s1 is AxisExpression a1 && a1.Axis == AxisInfo.Descendant))
        {
            return null;
        }
        var s2 = ExpressionTool.UnfilteredExpression(Step, false);
        if (!(s2 is AxisExpression a2 && a2.Axis == AxisInfo.Child))
        {
            return null;
        }

        // We're in business; construct the new expression
        var x = Start.Copy(new RebindingMap());
        var ax = (AxisExpression)ExpressionTool.UnfilteredExpression(x, false);
        ax.Axis = AxisInfo.Parent;

        var y = Step.Copy(new RebindingMap());
        var ay = (AxisExpression)ExpressionTool.UnfilteredExpression(y, false);
        ay.Axis = AxisInfo.Descendant;

        Expression k = new FilterExpression(y, x);
        // If we're not starting at the root, ensure we go down at least one level
        if (!th.IsSubType(contextItemType.ItemType, NodeKindType.Document))
        {
            k = new SlashExpression(new AxisExpression(AxisInfo.Child, NodeKindType.Element), k);
            ExpressionTool.CopyLocationInfo(this, k);
            opt.Trace("Rewrote descendant::X/child::Y as child::*/descendant::Y[parent::X]", k);
        }
        else
        {
            ExpressionTool.CopyLocationInfo(this, k);
            opt.Trace("Rewrote descendant::X/child::Y as descendant::Y[parent::X]", k);
        }
        return k;
    }

    /// <summary>
    /// The path made absolute (starting at the root) if it's known to start at a document node;
    /// null if it can't be.
    /// </summary>
    public SlashExpression? TryToMakeAbsolute()
    {
        var first = FirstStep;
        if (first.ItemType.PrimitiveType == SaxonType.Document)
        {
            return this;
        }
        if (first is AxisExpression axisStep)
        {
            var contextItemType = axisStep.ContextItemType;
            if (contextItemType.PrimitiveType == SaxonType.Document)
            {
                var root = new RootExpression();
                ExpressionTool.CopyLocationInfo(this, root);
                var path = ExpressionTool.MakePathExpression(root, Copy(new RebindingMap()));
                if (path is not SlashExpression slash)
                {
                    return null;
                }
                ExpressionTool.CopyLocationInfo(this, path);
                return slash;
            }
        }
        if (first is Sort.DocumentSorter sorter && sorter.BaseExpression is SlashExpression se)
        {
            var se2 = se.TryToMakeAbsolute();
            if (se2 is not null)
            {
                return ReferenceEquals(se2, se)
                    ? this
                    : new SlashExpression(new Sort.DocumentSorter(se2), RemainingSteps);
            }
        }
        return null;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The Java takes the larger of the cost and <see cref="Expression.MaxCost"/>, so every path
    /// costs at least that; the port takes the smaller (SAXON-BUGS.md, 23).
    /// </remarks>
    public override double Cost
    {
        get
        {
            var factor = Value.Cardinality.AllowsMany(LhsExpression.Cardinality) ? 5 : 1;
            var lh = LhsExpression.Cost + 1;
            var rh = RhsExpression.Cost;
            var product = lh + factor * rh;
            return Math.Min(product, MaxCost);
        }
    }

    /// <inheritdoc/>
    public override Expression Unordered(bool retainAllNodes, bool forStreaming)
    {
        if ((Step.Dependencies & (StaticProperty.DependsOnPosition | StaticProperty.DependsOnLast)) == 0)
        {
            Start = Start.Unordered(retainAllNodes, forStreaming);
        }
        Step = Step.Unordered(retainAllNodes, forStreaming);
        return this;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod;

    /// <inheritdoc/>
    public override Pattern.MatchPattern ToPattern(Configuration config, bool firstInPath)
    {
        var head = LeadingSteps;
        if (head is Type.Coercion.SequenceCoercer coercer && ReferenceEquals(coercer.RequiredType.PrimaryType, AnyGNodeType.Instance))
        {
            head = coercer.BaseExpression;
        }
        var tail = LastStep;
        if (head is RootExpression)
        {
            head = new AxisExpression(AxisInfo.Self, NodeKindType.Document);
        }
        if (head is ItemChecker checker)
        {
            // No need to type check the context item
            if (checker.BaseExpression is ContextItemExpression)
            {
                return tail.ToPattern(config, firstInPath);
            }
        }
        else if (tail is VennExpression ve && ve.Operator == OperatorSymbol.Union)
        {
            // Bug 4645. Rewrite a/(b|c) as (a/b union a/c). Not safe for intersect and except.
            var lhExpansion = new SlashExpression(head.Copy(new RebindingMap()), ve.LhsExpression);
            var rhExpansion = new SlashExpression(head.Copy(new RebindingMap()), ve.RhsExpression);
            var topExpansion = new VennExpression(lhExpansion, ve.Operator, rhExpansion);
            return topExpansion.ToPattern(config, firstInPath);
        }

        var tailPattern = tail.ToPattern(config, false);
        if (tailPattern is Pattern.NodeTestPattern)
        {
            if (tailPattern.ItemType is ErrorType)
            {
                return tailPattern;
            }
        }
        else if (tailPattern is Pattern.GeneralNodePattern)
        {
            return new Pattern.GeneralNodePattern(this, tailPattern.ItemType);
        }

        var axis = AxisInfo.Parent;
        Pattern.MatchPattern? headPattern = null;
        if (head is SlashExpression start && start.ActionExpression is AxisExpression mid &&
            mid.Axis == AxisInfo.DescendantOrSelf &&
            (mid.NodeTest is null || ReferenceEquals(mid.NodeTest, AnyGNodeType.Instance)))
        {
            axis = AxisInfo.Ancestor;
            headPattern = start.SelectExpression.ToPattern(config, firstInPath);
        }
        if (headPattern is null)
        {
            axis = Pattern.PatternMaker.GetAxisForPathStep(tail);
            headPattern = head is ContextItemExpression
                ? Pattern.AnchorPattern.Instance
                : head.ToPattern(config, firstInPath);
        }
        return new Pattern.AncestorQualifiedPattern(tailPattern, headPattern, axis);
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = ExpressionTool.MakePathExpression(Start.Copy(rebindings), Step.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, exp);
        if (exp is SlashExpression slash)
        {
            slash._indexingDisabled = _indexingDisabled;
        }
        return exp;
    }

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties()
    {
        var startProperties = Start.SpecialProperties;
        var stepProperties = Step.SpecialProperties;
        if ((stepProperties & StaticProperty.AllNodesNewlyCreated) != 0)
        {
            return StaticProperty.OrderedNodeset | StaticProperty.PeerNodeset | StaticProperty.NoNodesNewlyCreated;
        }

        var p = 0;
        if (!Value.Cardinality.AllowsMany(Start.Cardinality))
        {
            startProperties |= StaticProperty.OrderedNodeset | StaticProperty.PeerNodeset | StaticProperty.SingleDocumentNodeset;
        }
        if (!Value.Cardinality.AllowsMany(Step.Cardinality))
        {
            stepProperties |= StaticProperty.OrderedNodeset | StaticProperty.PeerNodeset | StaticProperty.SingleDocumentNodeset;
        }
        if ((startProperties & stepProperties & StaticProperty.ContextDocumentNodeset) != 0)
        {
            p |= StaticProperty.ContextDocumentNodeset;
        }
        if ((startProperties & StaticProperty.SingleDocumentNodeset) != 0 &&
            (stepProperties & StaticProperty.ContextDocumentNodeset) != 0)
        {
            p |= StaticProperty.SingleDocumentNodeset;
        }
        if ((startProperties & stepProperties & StaticProperty.PeerNodeset) != 0)
        {
            p |= StaticProperty.PeerNodeset;
        }
        if ((startProperties & stepProperties & StaticProperty.SubtreeNodeset) != 0)
        {
            p |= StaticProperty.SubtreeNodeset;
        }
        if (TestNaturallySorted(startProperties, stepProperties))
        {
            p |= StaticProperty.OrderedNodeset;
        }
        if (TestNaturallyReverseSorted())
        {
            p |= StaticProperty.ReverseDocumentOrder;
        }
        if ((startProperties & stepProperties & StaticProperty.NoNodesNewlyCreated) != 0)
        {
            p |= StaticProperty.NoNodesNewlyCreated;
        }
        return p;
    }

    private bool TestNaturallySorted(int startProperties, int stepProperties)
    {
        // The result is in document order if the step's results are in order and the steps are
        // peers (none an ancestor of another) whose results are within their subtrees.
        if ((stepProperties & StaticProperty.OrderedNodeset) == 0)
        {
            return false;
        }
        if (Value.Cardinality.AllowsMany(Start.Cardinality))
        {
            if ((startProperties & StaticProperty.OrderedNodeset) == 0)
            {
                return false;
            }
        }
        else
        {
            return true;
        }
        if ((stepProperties & StaticProperty.AttributeNsNodeset) != 0)
        {
            return true;
        }
        if ((stepProperties & StaticProperty.AllNodesNewlyCreated) != 0)
        {
            return true;
        }
        return (startProperties & StaticProperty.PeerNodeset) != 0 &&
               (stepProperties & StaticProperty.SubtreeNodeset) != 0;
    }

    private bool TestNaturallyReverseSorted()
    {
        if (!Value.Cardinality.AllowsMany(Start.Cardinality) && Step is AxisExpression stepAxis)
        {
            return !AxisInfo.IsForwards[stepAxis.Axis];
        }
        return !Value.Cardinality.AllowsMany(Step.Cardinality) &&
               Start is AxisExpression startAxis &&
               !AxisInfo.IsForwards[startAxis.Axis];
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality() => Value.Cardinality.Multiply(Start.Cardinality, Step.Cardinality);

    /// <summary>Whether the step is an axis step evaluated directly from each node, without setting the focus.</summary>
    public bool IsContextFree
    {
        get => _contextFree;
        set => _contextFree = value;
    }

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is SlashExpression p && Start.IsEqual(p.Start) && Step.IsEqual(p.Step);

    /// <inheritdoc/>
    protected override int ComputeHashCode() =>
        unchecked(-925020203 + Start.GetHashCode() + Step.GetHashCode()); // Java "SlashExpression".hashCode()

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => MakeElaborator().ElaborateForPull()(context);

    /// <inheritdoc/>
    public override string ToString() => ExpressionTool.Parenthesize(Start) + "/" + ExpressionTool.Parenthesize(Step);

    /// <inheritdoc/>
    public override string ToShortString() =>
        ExpressionTool.ParenthesizeShort(Start) + "/" + ExpressionTool.ParenthesizeShort(Step);

    /// <summary>The first step of the path.</summary>
    public Expression FirstStep => Start is SlashExpression s ? s.FirstStep : Start;

    /// <summary>The path without its first step (a copy).</summary>
    public Expression RemainingSteps
    {
        get
        {
            if (Start is SlashExpression)
            {
                var list = new List<Expression>(4);
                GatherSteps(list);
                var rem = RebuildSteps(list, 1, list.Count);
                ExpressionTool.CopyLocationInfo(this, rem);
                return rem;
            }
            return Step;
        }
    }

    private void GatherSteps(List<Expression> list)
    {
        if (Start is SlashExpression start)
        {
            start.GatherSteps(list);
        }
        else
        {
            list.Add(Start);
        }
        if (Step is SlashExpression step)
        {
            step.GatherSteps(list);
        }
        else
        {
            list.Add(Step);
        }
    }

    private static Expression RebuildSteps(List<Expression> list, int from, int to) =>
        to - from == 1
            ? list[from].Copy(new RebindingMap())
            : new SlashExpression(list[from].Copy(new RebindingMap()), RebuildSteps(list, from + 1, to));

    /// <summary>The last step of the path.</summary>
    public Expression LastStep => Step is SlashExpression s ? s.LastStep : Step;

    /// <summary>The path without its last step (a copy).</summary>
    public Expression LeadingSteps
    {
        get
        {
            if (Step is SlashExpression)
            {
                var list = new List<Expression>(4);
                GatherSteps(list);
                var rem = RebuildSteps(list, 0, list.Count - 1);
                ExpressionTool.CopyLocationInfo(this, rem);
                return rem;
            }
            return Start;
        }
    }

    /// <summary>Whether the path starts at a document node.</summary>
    public bool IsAbsolute => FirstStep.ItemType.PrimitiveType == SaxonType.Document;

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new SlashExprElaborator();

    /// <summary>Evaluates a path: a mapping over the left operand's nodes.</summary>
    internal class SlashExprElaborator : PullElaborator
    {
        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (SlashExpression)Expression;
            var select = expr.SelectExpression.MakeElaborator().ElaborateForPull();
            var action = expr.ActionExpression.MakeElaborator().ElaborateForPull();
            if (expr._contextFree && expr.Step is AxisExpression step)
            {
                return context => MappingIterator.Map(select(context), item => step.Iterate((IGNode)item));
            }
            ContextMappingFunction mapper = cxt => action(cxt);
            return context =>
            {
                var c2 = context.NewMinorContext();
                c2.TrackFocus(select(context));
                return new ContextMappingIterator(mapper, c2);
            };
        }

        /// <inheritdoc/>
        /// <remarks>Evaluates the step for each node of the left operand, pushing its result,
        /// so nodes it constructs go straight to the output.</remarks>
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (SlashExpression)Expression;
            var select = expr.SelectExpression.MakeElaborator().ElaborateForPull();
            var action = expr.ActionExpression.MakeElaborator().ElaborateForPush();
            if (expr._contextFree && expr.Step is AxisExpression step)
            {
                return (output, context) =>
                {
                    var outer = select(context);
                    for (var a = outer.Next(); a is not null; a = outer.Next())
                    {
                        var inner = step.Iterate((IGNode)a);
                        for (var b = inner.Next(); b is not null; b = inner.Next())
                        {
                            output.Append(b, expr.Location, Event.ReceiverOption.AllNamespaces);
                        }
                    }
                    return null;
                };
            }
            return (output, context) =>
            {
                var c2 = context.NewMinorContext();
                var iter = c2.TrackFocus(select(context));
                Instruct.ITailCall? tc = null;
                while (iter.Next() is not null)
                {
                    DispatchTailCall(tc);
                    tc = action(output, c2);
                }
                return tc;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("slash", this);
        if (this is SimpleStepExpression)
        {
            output.EmitAttribute("simple", "1");
        }
        else if (IsContextFree)
        {
            output.EmitAttribute("simple", "2");
        }
        Start.Export(output);
        Step.Export(output);
        output.EndElement();
    }
}
