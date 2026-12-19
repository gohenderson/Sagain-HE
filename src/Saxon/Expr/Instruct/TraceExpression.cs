// Ported from net/sf/saxon/expr/instruct/TraceExpression.java (Saxon-HE 13.1).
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
/// A wrapper put round an expression when a stylesheet or query is compiled for tracing: while
/// the controller is tracing, evaluating it tells the trace listener before and after the
/// wrapped expression is evaluated.
/// </summary>
/// <remarks>
/// XQuery Update isn't ported, so there is no update evaluator. In push mode the body's tail
/// call is made here, before the trace listener is told the body has finished.
/// </remarks>
internal class TraceExpression : Instruction
{
    private readonly Operand _baseOp;
    private Dictionary<string, object?> _properties = new();

    /// <summary>Wraps an expression.</summary>
    /// <param name="child">The expression.</param>
    public TraceExpression(Expression child)
    {
        if (child is null)
        {
            throw new ArgumentNullException(nameof(child));
        }
        _baseOp = new Operand(this, child, OperandRole.SameFocusAction);
        AdoptChildExpression(child);
        child.GatherProperties((k, v) => _properties[k] = v);
    }

    /// <summary>The wrapped expression.</summary>
    public Expression Child => _baseOp.ChildExpression;

    /// <summary>The wrapped expression.</summary>
    public Expression Body => _baseOp.ChildExpression;

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => [_baseOp];

    /// <summary>Sets a property given to the trace listener.</summary>
    /// <param name="name">The property's name.</param>
    /// <param name="value">Its value.</param>
    public void SetProperty(string name, object? value) => _properties[name] = value;

    /// <summary>A property given to the trace listener, or null.</summary>
    /// <param name="name">The property's name.</param>
    public override object? GetProperty(string name) => _properties.TryGetValue(name, out var v) ? v : null;

    /// <summary>The names of the properties given to the trace listener.</summary>
    public override IEnumerable<string> GetProperties() => _properties.Keys;

    /// <inheritdoc/>
    public override string ExpressionName => "trace";

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var t = new TraceExpression(Child.Copy(rebindings));
        t.SetLocation(Location); // Bug 3034
        t._properties = _properties;
        return t;
    }

    /// <inheritdoc/>
    public override bool IsUpdatingExpression => Child.IsUpdatingExpression;

    /// <inheritdoc/>
    public override bool IsVacuousExpression => Child.IsVacuousExpression;

    /// <inheritdoc/>
    public override int GetImplementationMethod() => Child.GetImplementationMethod();

    /// <inheritdoc/>
    public override IItemType ItemType => Child.ItemType;

    /// <inheritdoc/>
    public override int Cardinality => Child.Cardinality;

    /// <inheritdoc/>
    public override int Dependencies => Child.Dependencies;

    /// <inheritdoc/>
    public sealed override bool MayCreateNewNodes => !Child.HasSpecialProperty(StaticProperty.NoNodesNewlyCreated);

    /// <summary>Two trace expressions are equal if their wrapped expressions are.</summary>
    /// <param name="other">The other.</param>
    protected override bool EqualsExpression(Expression other) => other is TraceExpression t && Child.Equals(t.Child);

    /// <inheritdoc/>
    protected override int ComputeHashCode() => 0x64646464 ^ Child.GetHashCode();

    /// <inheritdoc/>
    public override int NetCost => 0;

    /// <inheritdoc/>
    public override int InstructionNameCode => Child is Instruction i ? i.InstructionNameCode : -1;

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        var t = base.Optimize(visitor, contextInfo);
        if (!ReferenceEquals(t, this))
        {
            return t;
        }
        if (Child is TraceExpression)
        {
            return Child;
        }
        return this;
    }

    /// <inheritdoc/>
    public override string ToShortString() => Child.ToShortString();

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => MakeElaborator().ElaborateForItem()(context);

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => MakeElaborator().ElaborateForPull()(context);

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new TraceExpressionElaborator();

    private sealed class TraceExpressionElaborator : FallbackElaborator
    {
        public override StringEvaluator ElaborateForString(bool zeroLengthWhenAbsent)
        {
            var expr = (TraceExpression)Expression;
            var body = expr.Body;
            var baseEval = body.MakeElaborator().ElaborateForString(zeroLengthWhenAbsent);
            return context =>
            {
                var controller = context.Controller!;
                if (controller.IsTracing)
                {
                    var listener = controller.TraceListener!;
                    listener.Enter(body, expr._properties, context);
                    var result = baseEval(context);
                    listener.Leave(body);
                    return result;
                }
                return baseEval(context);
            };
        }

        public override PullEvaluator ElaborateForPull()
        {
            var expr = (TraceExpression)Expression;
            var body = expr.Body;
            var baseEval = body.MakeElaborator().ElaborateForPull();
            return context =>
            {
                var controller = context.Controller!;
                if (controller.IsTracing)
                {
                    var listener = controller.TraceListener!;
                    listener.Enter(body, expr._properties, context);
                    var result = baseEval(context);
                    listener.Leave(body);
                    return result;
                }
                return baseEval(context);
            };
        }

        public override PushEvaluator ElaborateForPush()
        {
            var expr = (TraceExpression)Expression;
            var body = expr.Body;
            var baseEval = body.MakeElaborator().ElaborateForPush();
            return (output, context) =>
            {
                var controller = context.Controller!;
                if (controller.IsTracing)
                {
                    var listener = controller.TraceListener!;
                    listener.Enter(body, expr._properties, context);
                    Expression.DispatchTailCall(baseEval(output, context));
                    listener.Leave(body);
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
            var expr = (TraceExpression)Expression;
            var body = expr.Body;
            var baseEval = body.MakeElaborator().ElaborateForItem();
            return context =>
            {
                var controller = context.Controller!;
                if (controller.IsTracing)
                {
                    var listener = controller.TraceListener!;
                    listener.Enter(body, expr._properties, context);
                    var result = baseEval(context);
                    listener.Leave(body);
                    return result;
                }
                return baseEval(context);
            };
        }

        public override BooleanEvaluator ElaborateForBoolean()
        {
            var expr = (TraceExpression)Expression;
            var body = expr.Body;
            var baseEval = body.MakeElaborator().ElaborateForBoolean();
            return context =>
            {
                var controller = context.Controller!;
                if (controller.IsTracing)
                {
                    var listener = controller.TraceListener!;
                    listener.Enter(body, expr._properties, context);
                    var result = baseEval(context);
                    listener.Leave(body);
                    return result;
                }
                return baseEval(context);
            };
        }

        public override UnicodeStringEvaluator ElaborateForUnicodeString(bool zeroLengthWhenAbsent)
        {
            var expr = (TraceExpression)Expression;
            var body = expr.Body;
            var baseEval = body.MakeElaborator().ElaborateForUnicodeString(zeroLengthWhenAbsent);
            return context =>
            {
                var controller = context.Controller!;
                if (controller.IsTracing)
                {
                    var listener = controller.TraceListener!;
                    listener.Enter(body, expr._properties, context);
                    var result = baseEval(context);
                    listener.Leave(body);
                    return result;
                }
                return baseEval(context);
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output) => Child.Export(output);
}
