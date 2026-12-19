// Ported from net/sf/saxon/expr/instruct/ComponentTracer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Type;

namespace Sagain.Expr.Instruct;

/// <summary>
/// A wrapper put round the body of a component (a template, function, global variable and the
/// like) when it is compiled for tracing: while the controller is tracing, evaluating it tells
/// the trace listener before and after the component is evaluated.
/// </summary>
/// <remarks>
/// XQuery Update isn't ported, so there is no update evaluator. In push mode the body's tail
/// call is made here, before the trace listener is told the body has finished.
/// </remarks>
internal class ComponentTracer : Instruction
{
    private Operand _baseOp = null!;
    private Dictionary<string, object?> _properties = new(10);
    private ITraceableComponent _component = null!;

    /// <summary>Wraps a component's body.</summary>
    /// <param name="component">The component.</param>
    public ComponentTracer(ITraceableComponent component)
    {
        _component = component ?? throw new ArgumentNullException(nameof(component));
        _baseOp = new Operand(this, component.Body ?? throw new ArgumentException("The component has no body", nameof(component)), OperandRole.SameFocusAction);
        component.GatherProperties((k, v) => _properties[k] = v);
    }

    private ComponentTracer()
    {
    }

    /// <summary>The wrapped body.</summary>
    public Expression Child => _baseOp.ChildExpression;

    /// <summary>The wrapped body.</summary>
    public Expression Body => _baseOp.ChildExpression;

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => [_baseOp];

    /// <inheritdoc/>
    public override string ExpressionName => "trace";

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var t = new ComponentTracer
        {
            _component = _component,
            _properties = new Dictionary<string, object?>(_properties),
        };
        var newBody = Child.Copy(rebindings); // Bug 4642
        t._baseOp = new Operand(t, newBody, OperandRole.SameFocusAction);
        t.AdoptChildExpression(newBody);
        t.SetLocation(Location); // Bug 3034
        return t;
    }

    /// <inheritdoc/>
    public override bool IsUpdatingExpression => Child.IsUpdatingExpression;

    /// <inheritdoc/>
    public override bool IsVacuousExpression => Child.IsVacuousExpression;

    /// <inheritdoc/>
    public override int GetImplementationMethod() => Child.GetImplementationMethod();

    /// <summary>Sets a property given to the trace listener.</summary>
    /// <param name="name">The property's name.</param>
    /// <param name="value">Its value.</param>
    public void SetProperty(string name, object? value) => _properties[name] = value;

    /// <inheritdoc/>
    public override IItemType ItemType => Child.ItemType;

    /// <inheritdoc/>
    public override int Cardinality => Child.Cardinality;

    /// <inheritdoc/>
    public override int Dependencies => Child.Dependencies;

    /// <inheritdoc/>
    public sealed override bool MayCreateNewNodes => !Child.HasSpecialProperty(StaticProperty.NoNodesNewlyCreated);

    /// <inheritdoc/>
    public override int NetCost => 0;

    /// <inheritdoc/>
    public override int InstructionNameCode => Child is Instruction i ? i.InstructionNameCode : -1;

    /// <inheritdoc/>
    public override string ToShortString() => Child.ToShortString();

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new ComponentTracerElaborator();

    private sealed class ComponentTracerElaborator : PullElaborator
    {
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (ComponentTracer)Expression;
            var baseEval = expr.Body.MakeElaborator().ElaborateForPull();
            return context =>
            {
                var controller = context.Controller!;
                if (controller.IsTracing)
                {
                    var listener = controller.TraceListener!;
                    listener.Enter(expr._component, expr._properties, context);
                    var extent = SequenceTool.ToGroundedValue(baseEval(context));
                    listener.Leave(expr._component);
                    return extent.Iterate();
                }
                return baseEval(context);
            };
        }

        public override PushEvaluator ElaborateForPush()
        {
            var expr = (ComponentTracer)Expression;
            var baseEval = expr.Body.MakeElaborator().ElaborateForPush();
            return (output, context) =>
            {
                var controller = context.Controller!;
                if (controller.IsTracing)
                {
                    var listener = controller.TraceListener!;
                    listener.Enter(expr._component, expr._properties, context);
                    Expression.DispatchTailCall(baseEval(output, context));
                    listener.Leave(expr._component);
                }
                else
                {
                    Expression.DispatchTailCall(baseEval(output, context));
                }
                return null;
            };
        }

        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (ComponentTracer)Expression;
            var baseEval = expr.Body.MakeElaborator().ElaborateForItem();
            return context =>
            {
                var controller = context.Controller!;
                if (controller.IsTracing)
                {
                    var listener = controller.TraceListener!;
                    listener.Enter(expr._component, expr._properties, context);
                    var result = baseEval(context);
                    listener.Leave(expr._component);
                    return result;
                }
                return baseEval(context);
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output) => Child.Export(output);
}
