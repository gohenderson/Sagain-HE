// Ported from net/sf/saxon/expr/ConsumingOperand.java (Saxon-HE 13.1).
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

/// <summary>
/// An operand that is evaluated by consuming the value on top of the stack frame's dynamic
/// stack, when there is one, and otherwise by evaluating the expression it wraps. Saxon's own
/// compiler doesn't make one; a compiled (SEF) package can hold one (<c>consume</c>).
/// </summary>
internal sealed class ConsumingOperand : UnaryExpression
{
    /// <summary>Makes the operand.</summary>
    /// <param name="subExpression">The expression evaluated when the stack frame holds no dynamic value.</param>
    public ConsumingOperand(Expression subExpression)
        : base(subExpression)
    {
    }

    /// <inheritdoc/>
    protected override OperandRole OperandRole => new(0, OperandUsage.Absorption);

    /// <inheritdoc/>
    public override IItemType ItemType => BaseExpression.ItemType;

    /// <inheritdoc/>
    public override int IntrinsicDependencies => BaseExpression.IntrinsicDependencies;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => BaseExpression.Cardinality;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new ConsumingOperand(BaseExpression.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, exp);
        return exp;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => EvaluateMethod | IterateMethod;

    /// <summary>
    /// The value: the dynamic value popped from the stack frame if it holds one, else the
    /// expression's value, read lazily.
    /// </summary>
    /// <param name="c">The dynamic context.</param>
    public ISequence Evaluate(IXPathContext c)
    {
        if (c.StackFrame.HoldsDynamicValue)
        {
            return c.StackFrame.PopDynamicValue();
        }
        return new LazySequence(BaseExpression.Iterate(c));
    }

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => Evaluate(context).Iterate();

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => Evaluate(context).Head();

    /// <inheritdoc/>
    public override string ExpressionName => "consume";

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter destination)
    {
        if (destination.Options.Target == "JS")
        {
            BaseExpression.Export(destination);
        }
        else
        {
            destination.StartElement("consume", this);
            BaseExpression.Export(destination);
            destination.EndElement();
        }
    }

    /// <inheritdoc/>
    public override string ToString() => "consume(" + BaseExpression + ")";

    /// <inheritdoc/>
    public override string ToShortString() => "consume(" + BaseExpression.ToShortString() + ")";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new ConsumingOperandElaborator();

    private sealed class ConsumingOperandElaborator : PullElaborator
    {
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (ConsumingOperand)Expression;
            var baseEval = expr.BaseExpression.MakeElaborator().ElaborateForPull();
            return context => context.StackFrame.HoldsDynamicValue
                ? context.StackFrame.PopDynamicValue().Iterate()
                : baseEval(context);
        }

        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (ConsumingOperand)Expression;
            var baseEval = expr.BaseExpression.MakeElaborator().ElaborateForItem();
            return context => context.StackFrame.HoldsDynamicValue
                ? context.StackFrame.PopDynamicValue().Head()
                : baseEval(context);
        }
    }
}
