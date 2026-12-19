// Ported from net/sf/saxon/expr/TailExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Type;

namespace Sagain.Expr;

/// <summary>The items of a sequence from a position on: <c>tail(E)</c>, or <c>E[position() ge N]</c>.</summary>
/// <remarks>Streaming isn't ported.</remarks>
internal sealed class TailExpression : UnaryExpression
{
    /// <summary>Creates the expression.</summary>
    /// <param name="base">The sequence.</param>
    /// <param name="start">The position (from 1) of the first item wanted.</param>
    public TailExpression(Expression @base, int start)
        : base(@base)
    {
        Start = start;
    }

    /// <summary>The position (from 1) of the first item wanted.</summary>
    public int Start { get; }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        Operand.Optimize(visitor, contextInfo);
        if (BaseExpression is Literal)
        {
            var value = SequenceTool.ToGroundedValue(Iterate(visitor.StaticContext.MakeEarlyEvaluationContext()));
            return Literal.MakeLiteral(value, this);
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new TailExpression(BaseExpression.Copy(rebindings), Start);
        ExpressionTool.CopyLocationInfo(this, exp);
        return exp;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod;

    /// <inheritdoc/>
    public override IItemType ItemType => BaseExpression.ItemType;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => // bug 6313
        BaseExpression.Cardinality | StaticProperty.AllowsZero | StaticProperty.AllowsOne;

    /// <inheritdoc/>
    protected override OperandRole OperandRole => OperandRole.SameFocusAction;

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is TailExpression t && BaseExpression.IsEqual(t.BaseExpression) && Start == t.Start;

    /// <inheritdoc/>
    protected override int ComputeHashCode() => base.ComputeHashCode() ^ Start;

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) =>
        TailIterator.Make(BaseExpression.Iterate(context), Start);

    /// <inheritdoc/>
    public override string ExpressionName => "tail";

    /// <inheritdoc/>
    public override string ToString() =>
        Start == 2
            ? "tail(" + BaseExpression + ")"
            : ExpressionTool.Parenthesize(BaseExpression) + "[position() ge " + Start + "]";

    /// <inheritdoc/>
    public override string ToShortString() =>
        Start == 2
            ? "tail(" + BaseExpression.ToShortString() + ")"
            : BaseExpression.ToShortString() + "[position() ge " + Start + "]";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new TailExprElaborator();

    /// <summary>Evaluates the expression by skipping the items before the start.</summary>
    public class TailExprElaborator : PullElaborator
    {
        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (TailExpression)Expression;
            var baseEval = expr.BaseExpression.MakeElaborator().ElaborateForPull();
            var start = expr.Start;
            return context => TailIterator.Make(baseEval(context), start);
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("tail", this);
        output.EmitAttribute("start", Start);
        BaseExpression.Export(output);
        output.EndElement();
    }
}
