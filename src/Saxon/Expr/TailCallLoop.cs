// Ported from net/sf/saxon/expr/TailCallLoop.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Elab;
using Saxon.Expr.Instruct;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Type;

namespace Saxon.Expr;

/// <summary>
/// The body of a user function that contains tail calls: evaluates the body, and if the body
/// ended by asking for a tail call (<see cref="XPathContextMajor.RequestTailCall"/>), evaluates it
/// again with the new arguments in place, or calls the other function the tail call is on. Deep
/// recursion through tail calls so runs as a loop, in a fixed amount of stack.
/// </summary>
/// <remarks>Not ported: export.</remarks>
public sealed class TailCallLoop : UnaryExpression
{
    /// <summary>Creates the loop.</summary>
    /// <param name="function">The function whose body this is.</param>
    /// <param name="body">The function body (before wrapping in the loop).</param>
    public TailCallLoop(UserFunction function, Expression body)
        : base(body)
    {
        ContainingFunction = function;
    }

    /// <summary>The function whose body this is.</summary>
    public UserFunction ContainingFunction { get; }

    /// <summary>Type-checks the body; the loop itself stays.</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">What is known about the context item.</param>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        BaseExpression.TypeCheck(visitor, contextInfo);
        return this;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => BaseExpression.GetImplementationMethod();

    /// <inheritdoc/>
    protected override OperandRole OperandRole => OperandRole.SameFocusAction;

    /// <inheritdoc/>
    /// <exception cref="NotSupportedException">Always, as in the Java.</exception>
    public override Expression Copy(RebindingMap rebindings) => throw new NotSupportedException("TailCallLoop.copy()");

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => MakeElaborator().ElaborateForPull()(context);

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => MakeElaborator().ElaborateForItem()(context);

    /// <inheritdoc/>
    public override IItemType ItemType => BaseExpression.ItemType;

    /// <inheritdoc/>
    public override string ExpressionName => "tailCallLoop";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new TailCallLoopElaborator();

    private static UserFunction EstablishTargetFunction(ITailCallInfo tail, XPathContextMajor cm)
    {
        switch (tail)
        {
            case TailCallFunction f:
                return f.Function;
            case TailCallComponent c:
                cm.SetCurrentComponent(c.Component);
                return (UserFunction)c.Component.Actor;
            default:
                throw new InvalidOperationException("Unexpected tail call " + tail.GetType().Name);
        }
    }

    // A tail call on a different function. This reuses the context object and the stack frame
    // where possible, but it does use some stack: still worth it, as the call doesn't go back
    // down to the level of the loop.
    private ISequence TailCallDifferentFunction(UserFunction userFunction, XPathContextMajor cm)
    {
        cm.ResetStackFrameMap(userFunction.StackFrameMap ?? SlotManager.Empty, userFunction.Arity);
        try
        {
            return userFunction.BodyEvaluator.Evaluate(cm);
        }
        catch (XPathException err)
        {
            throw err.MaybeWithLocation(Location).MaybeWithContext(cm);
        }
    }

    /// <summary>A tail call on a function reached through a component (XSLT).</summary>
    public sealed class TailCallComponent : ITailCallInfo
    {
        /// <summary>Creates the tail call.</summary>
        /// <param name="component">The function's component.</param>
        /// <param name="function">The function.</param>
        public TailCallComponent(Component component, UserFunction function)
        {
            Component = component;
            Function = function;
        }

        /// <summary>The function's component.</summary>
        public Component Component { get; }

        /// <summary>The function.</summary>
        public UserFunction Function { get; }
    }

    /// <summary>A tail call on a function called directly.</summary>
    public sealed class TailCallFunction : ITailCallInfo
    {
        /// <summary>Creates the tail call.</summary>
        /// <param name="function">The function.</param>
        public TailCallFunction(UserFunction function)
        {
            Function = function;
        }

        /// <summary>The function.</summary>
        public UserFunction Function { get; }
    }

    private sealed class TailCallLoopElaborator : PullElaborator
    {
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (TailCallLoop)Expression;
            var contentEval = expr.BaseExpression.MakeElaborator().ElaborateForPull();
            return context =>
            {
                var cm = (XPathContextMajor)context;
                while (true)
                {
                    var extent = SequenceTool.ToGroundedValue(contentEval(context));
                    var tail = cm.GetTailCallInfo();
                    if (tail is null)
                    {
                        return extent.Iterate();
                    }
                    var target = EstablishTargetFunction(tail, cm);
                    if (target != expr.ContainingFunction)
                    {
                        return expr.TailCallDifferentFunction(target, cm).Iterate();
                    }
                    // otherwise, loop round to make the tail call
                }
            };
        }

        public override PushEvaluator ElaborateForPush()
        {
            var expr = (TailCallLoop)Expression;
            var contentPush = expr.BaseExpression.MakeElaborator().ElaborateForPush();
            return (output, context) =>
            {
                var cm = (XPathContextMajor)context;
                while (true)
                {
                    // A function body holds no template calls, so leaves no tail call of that kind.
                    DispatchTailCall(contentPush(output, context));
                    var tail = cm.GetTailCallInfo();
                    if (tail is null)
                    {
                        return null;
                    }
                    var target = EstablishTargetFunction(tail, cm);
                    if (target != expr.ContainingFunction)
                    {
                        SequenceTool.Process(expr.TailCallDifferentFunction(target, cm), output, expr.Location);
                        return null;
                    }
                    // otherwise, loop round to make the tail call
                }
            };
        }

        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (TailCallLoop)Expression;
            var contentEval = expr.BaseExpression.MakeElaborator().ElaborateForItem();
            return context =>
            {
                var cm = (XPathContextMajor)context;
                while (true)
                {
                    var item = contentEval(context);
                    var tail = cm.GetTailCallInfo();
                    if (tail is null)
                    {
                        return item;
                    }
                    var target = EstablishTargetFunction(tail, cm);
                    if (target != expr.ContainingFunction)
                    {
                        return expr.TailCallDifferentFunction(target, cm).Head();
                    }
                    // otherwise, loop round to make the tail call
                }
            };
        }
    }
}
