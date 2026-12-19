// Ported from net/sf/saxon/pattern/BasePatternWithPredicate.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Tree.Iter;
using Sagain.Type;

namespace Sagain.Pattern;

/// <summary>A pattern with a predicate, <c>P[E]</c>, other than a positional one.</summary>
internal class BasePatternWithPredicate : MatchPattern, IPatternWithPredicate
{
    private readonly Operand _basePatternOp;
    private readonly Operand _predicateOp;
    private BooleanEvaluator? _predicateEvaluator;

    /// <summary>Creates the pattern.</summary>
    /// <param name="basePattern">The pattern the predicate filters.</param>
    /// <param name="predicate">The predicate.</param>
    public BasePatternWithPredicate(MatchPattern basePattern, Expression predicate)
    {
        _basePatternOp = new Operand(this, basePattern, OperandRole.AtomicSequence);
        _predicateOp = new Operand(this, predicate, OperandRole.FocusControlledAction);
        SetPriority(0.5);
        AdoptChildExpression(BasePattern);
        AdoptChildExpression(Predicate);
    }

    /// <inheritdoc/>
    public Expression Predicate => _predicateOp.ChildExpression;

    /// <summary>The pattern the predicate filters.</summary>
    public MatchPattern BasePattern => (MatchPattern)_basePatternOp.ChildExpression;

    /// <inheritdoc/>
    public override void BindCurrent(ILocalBinding binding)
    {
        var predicate = Predicate;
        if (predicate.IsCallOn<Current>())
        {
            _predicateOp.ChildExpression = new LocalVariableReference(binding);
        }
        else if (ExpressionTool.CallsFunction(predicate, Current.FnCurrent, false))
        {
            ReplaceCurrent(predicate, binding);
        }
        BasePattern.BindCurrent(binding);
    }

    /// <inheritdoc/>
    public override bool MatchesCurrentGroup => BasePattern.MatchesCurrentGroup;

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => OperandList(_basePatternOp, _predicateOp);

    /// <inheritdoc/>
    public override int AllocateSlots(SlotManager slotManager, int nextFree)
    {
        var n = ExpressionTool.AllocateSlots(Predicate, nextFree, slotManager);
        return BasePattern.AllocateSlots(slotManager, n);
    }

    /// <inheritdoc/>
    public override bool Matches(IItem item, IXPathContext context) =>
        BasePattern.Matches(item, context) && MatchesPredicate(item, context);

    private bool MatchesPredicate(IItem item, IXPathContext context)
    {
        _predicateEvaluator ??= Predicate.MakeElaborator().ElaborateForBoolean();
        var c2 = context.NewMinorContext();
        c2.CurrentIterator = new ManualIterator(item);
        c2.CurrentOutputUri = null;
        return _predicateEvaluator(c2);
    }

    /// <inheritdoc/>
    public override bool MatchesBeneathAnchor(INodeInfo node, INodeInfo? anchor, IXPathContext context) =>
        BasePattern.MatchesBeneathAnchor(node, anchor, context) && MatchesPredicate(node, context);

    /// <inheritdoc/>
    public override UType UType => BasePattern.UType;

    /// <inheritdoc/>
    public override int GetFingerprint(int nodeKind) => BasePattern.GetFingerprint(nodeKind);

    /// <inheritdoc/>
    public override IItemType ItemType => BasePattern.ItemType;

    /// <inheritdoc/>
    public override int Dependencies => Predicate.Dependencies;

    /// <inheritdoc/>
    public override MatchPattern TypeCheckPattern(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        _basePatternOp.ChildExpression = BasePattern.TypeCheckPattern(visitor, contextInfo);
        var cit = visitor.Configuration.MakeContextItemStaticInfo(BasePattern.ItemType);
        _predicateOp.ChildExpression = Predicate.TypeCheck(visitor, cit);
        return this;
    }

    /// <inheritdoc/>
    public override MatchPattern OptimizePattern(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        _basePatternOp.ChildExpression = BasePattern.OptimizePattern(visitor, contextInfo);
        var cit = visitor.Configuration.MakeContextItemStaticInfo(BasePattern.ItemType);
        _predicateOp.ChildExpression = Predicate.Optimize(visitor, cit);
        _predicateOp.ChildExpression = visitor.ObtainOptimizer().EliminateCommonSubexpressions(Predicate);
        return this;
    }

    /// <inheritdoc/>
    public override MatchPattern ConvertToTypedPattern(string val)
    {
        var b2 = BasePattern.ConvertToTypedPattern(val);
        return ReferenceEquals(b2, BasePattern) ? this : new BasePatternWithPredicate(b2, Predicate);
    }

    /// <inheritdoc/>
    public override string Reconstruct() => BasePattern + "[" + Predicate + "]";

    /// <inheritdoc/>
    public override string ToShortString() => BasePattern.ToShortString() + "[" + Predicate.ToShortString() + "]";

    /// <inheritdoc/>
    public override MatchPattern CopyPattern(RebindingMap rebindings)
    {
        var n = new BasePatternWithPredicate(BasePattern.CopyPattern(rebindings), Predicate.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, n);
        n.OriginalText = OriginalText;
        return n;
    }

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is BasePatternWithPredicate b && b.BasePattern.IsEqual(BasePattern) && b.Predicate.IsEqual(Predicate);

    /// <inheritdoc/>
    protected override int ComputeHashCode() => BasePattern.GetHashCode() ^ Predicate.GetHashCode();

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("p.withPredicate");
        BasePattern.Export(output);
        Predicate.Export(output);
        output.EndElement();
    }
}
