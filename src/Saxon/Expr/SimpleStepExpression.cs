// Ported from net/sf/saxon/expr/SimpleStepExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Elab;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Tree.Iter;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Expr;

/// <summary>
/// A path <c>E/axis::test</c> where <c>E</c> delivers at most one node: the axis step is
/// evaluated directly from that node, without setting the focus.
/// </summary>
/// <remarks>XPath 4.0's <c>SelectorTest</c> (for JNodes) isn't ported. Export and streaming aren't ported.</remarks>
public sealed class SimpleStepExpression : SlashExpression
{
    private static readonly OperandRole StepRole =
        new(OperandRole.UsesNewFocus | OperandRole.HigherOrder, OperandUsage.Transmission, SequenceType.AnySequence);

    /// <summary>Creates the expression.</summary>
    /// <param name="start">The expression giving the node to start from (at most one).</param>
    /// <param name="step">The axis step.</param>
    /// <exception cref="ArgumentException">The step isn't an <see cref="AxisExpression"/>.</exception>
    public SimpleStepExpression(Expression start, Expression step)
        : base(start, step)
    {
        if (step is not AxisExpression)
        {
            throw new ArgumentException("The step must be an axis expression", nameof(step));
        }
    }

    /// <summary>The axis step.</summary>
    public AxisExpression AxisStep => (AxisExpression)Step;

    /// <inheritdoc/>
    protected override OperandRole GetOperandRole(int arg) => arg == 0 ? OperandRole.FocusControllingSelect : StepRole;

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        Lhs.TypeCheck(visitor, contextInfo);
        var selectType = Start.ItemType;
        if (ReferenceEquals(selectType, ErrorType.Instance))
        {
            return Literal.MakeEmptySequence();
        }
        var cit = visitor.Configuration.MakeContextItemStaticInfo(selectType).WithContextSetter(Start);
        Rhs.TypeCheck(visitor, cit);
        if (Step is not AxisExpression axis)
        {
            if (Literal.IsEmptySequence(Step))
            {
                return Step;
            }
            var se = new SlashExpression(Start, Step);
            ExpressionTool.CopyLocationInfo(this, se);
            return se;
        }
        if (Start is ContextItemExpression && AxisInfo.IsForwards[axis.Axis])
        {
            return Step;
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo) => this;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var lhs = Start.Copy(rebindings);
        var rhs = Step.Copy(rebindings);
        if (rhs is not AxisExpression)
        {
            // Saxon bug 6698. As in the Java, this keeps the original operands rather than the
            // copies; it isn't reached, since a copy of an axis step is an axis step.
            var se = new SlashExpression(Start, Step);
            ExpressionTool.CopyLocationInfo(this, se);
            return se;
        }
        var exp = new SimpleStepExpression(lhs, rhs);
        ExpressionTool.CopyLocationInfo(this, exp);
        return exp;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod;

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => MakeElaborator().ElaborateForPull()(context);

    /// <inheritdoc/>
    public override string ExpressionName => "simpleStep";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new SimpleStepExprElaborator();

    /// <summary>Evaluates the step from the single starting node, with an evaluator for each axis.</summary>
    public class SimpleStepExprElaborator : PullElaborator
    {
        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (SimpleStepExpression)Expression;
            var select = expr.SelectExpression.MakeElaborator().ElaborateForItem();
            var step = (AxisExpression)expr.Step;
            var axis = step.Axis;
            var test = step.NodeTest;
            Func<IGNode, ISequenceIterator> iterate = axis switch
            {
                AxisInfo.Ancestor => origin => origin.IterateAncestorAxis(test),
                AxisInfo.AncestorOrSelf => origin => origin.IterateAncestorOrSelfAxis(test),
                AxisInfo.Attribute => origin => origin.IterateAttributeAxis(test),
                AxisInfo.Child => origin => origin.IterateChildAxis(test),
                AxisInfo.Descendant => origin => origin.IterateDescendantAxis(test),
                AxisInfo.DescendantOrSelf => origin => origin.IterateDescendantOrSelfAxis(test),
                AxisInfo.Following => origin => origin.IterateFollowingAxis(test),
                AxisInfo.FollowingOrSelf => origin => origin.IterateFollowingOrSelfAxis(test),
                AxisInfo.FollowingSibling => origin => origin.IterateFollowingSiblingAxis(test),
                AxisInfo.FollowingSiblingOrSelf => origin => origin.IterateFollowingSiblingOrSelfAxis(test),
                AxisInfo.Namespace => origin => origin.IterateNamespaceAxis(test),
                AxisInfo.Parent => origin => origin.IterateParentAxis(test),
                AxisInfo.Preceding => origin => origin.IteratePrecedingAxis(test),
                AxisInfo.PrecedingOrSelf => origin => origin.IteratePrecedingOrSelfAxis(test),
                AxisInfo.PrecedingSibling => origin => origin.IteratePrecedingSiblingAxis(test),
                AxisInfo.PrecedingSiblingOrSelf => origin => origin.IteratePrecedingSiblingOrSelfAxis(test),
                AxisInfo.Self => origin => origin.IterateSelfAxis(test),
                _ => throw new ArgumentException("Unknown axis number " + axis),
            };
            return context =>
            {
                var origin = (IGNode?)select(context);
                return origin is null ? EmptyIterator.Instance : iterate(origin);
            };
        }
    }
}
