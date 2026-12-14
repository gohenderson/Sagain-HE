// Ported from net/sf/saxon/expr/UserFunctionCall.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Runtime.CompilerServices;
using Saxon.Expr.Elab;
using Saxon.Expr.Instruct;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Trace;
using Saxon.Trans;
using Saxon.Tree.Iter;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Expr;

/// <summary>A call to a user-defined function: in XQuery, a function declared in the prolog.</summary>
/// <remarks>
/// As the Java does for XQuery, the call goes straight to its function. Not ported: XSLT's
/// components and binding slots (by which a call is redirected to an overriding function),
/// streamed and indexed arguments, inlining, update evaluation and <c>process</c> (push evaluation
/// goes through the elaborator). A call in a tail position of a function body (<see cref="MarkTailFunctionCalls"/>)
/// doesn't call the function: it asks the <see cref="TailCallLoop"/> around the body to make the
/// call. Where the Java catches a
/// <c>StackOverflowError</c> to raise SXLM0001, .NET can't catch a stack overflow, so the
/// call checks there is stack left before calling, and raises SXLM0001 when there isn't.
/// </remarks>
internal class UserFunctionCall : FunctionCall, IUserFunctionResolvable, IComponentInvocation, IContextOriginator
{
    /// <summary>Not a tail call.</summary>
    public const int NotTailCall = 0;

    /// <summary>A tail call to another function.</summary>
    public const int ForeignTailCall = 1;

    /// <summary>A tail call to the function itself.</summary>
    public const int SelfTailCall = 2;

    // The dependencies that rule out lazy evaluation of an argument.
    private const int UnhandledDependencies =
        StaticProperty.DependsOnPosition | StaticProperty.DependsOnLast |
        StaticProperty.DependsOnXsltContext | StaticProperty.DependsOnUserFunctions;

    private SequenceType? _staticType;
    private UserFunction? _function;
    private StructuredQName? _name;
    private int _tailCall = NotTailCall;

    /// <summary>A call whose function and arguments are set later.</summary>
    public UserFunctionCall()
    {
    }

    /// <summary>The function called, once it's known.</summary>
    public UserFunction? Function => _function;

    /// <summary>The name of the function called, for traces.</summary>
    public override StructuredQName? ObjectName => FunctionName;

    /// <summary>A property for traces: "target" gives the function called; others as for any expression.</summary>
    /// <param name="name">The property's name.</param>
    public override object? GetProperty(string name) =>
        name == "target" ? _function : base.GetProperty(name);

    /// <inheritdoc/>
    public void SetFunction(UserFunction target) => _function = target;

    /// <summary>Sets the name of the function called.</summary>
    /// <param name="name">The name.</param>
    public void SetFunctionName(StructuredQName name) => _name = name;

    /// <summary>Sets the static type of the result.</summary>
    /// <param name="type">The type.</param>
    public void SetStaticType(SequenceType type) => _staticType = type;

    /// <inheritdoc/>
    public override StructuredQName? FunctionName => _name ?? _function?.FunctionName;

    /// <summary>The symbolic name: the function's name and arity.</summary>
    public SymbolicName.F SymbolicName => new(FunctionName!, Arity);

    SymbolicName IComponentInvocation.SymbolicName => SymbolicName;

    /// <inheritdoc/>
    public int BindingSlot { get; set; } = -1;

    /// <summary>The function's component, if it can't be overridden (private or final); otherwise null.</summary>
    public Component? FixedTarget
    {
        get
        {
            var c = _function?.DeclaringComponent;
            return c is not null && c.Visibility is Visibility.Private or Visibility.Final ? c : null;
        }
    }

    /// <summary>The component called: through the binding slot when there is one (XSLT), otherwise the function's own.</summary>
    /// <param name="context">The dynamic context.</param>
    public Component GetTargetComponent(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        return BindingSlot == -1
            ? _function?.DeclaringComponent ?? throw new InvalidOperationException("The function has no component")
            : context.GetTargetComponent(BindingSlot) ?? throw new InvalidOperationException("No component in binding slot");
    }

    /// <summary>Whether the call is a tail call (not necessarily a recursive one).</summary>
    public bool IsTailCall => _tailCall != NotTailCall;

    /// <summary>Whether the call is a tail call on the function it's in.</summary>
    public bool IsRecursiveTailCall => _tailCall == SelfTailCall;

    /// <summary>The kind of tail call this is (<see cref="NotTailCall"/>,
    /// <see cref="ForeignTailCall"/> or <see cref="SelfTailCall"/>), as a SEF file records it.</summary>
    internal int TailCallKind
    {
        get => _tailCall;
        set => _tailCall = value;
    }

    /// <summary>
    /// Marks the call as a tail call: <see cref="SelfTailCall"/> if it's a call on the function
    /// whose body this is, otherwise <see cref="ForeignTailCall"/>.
    /// </summary>
    /// <param name="qName">The name of the function whose body this is.</param>
    /// <param name="arity">Its arity.</param>
    /// <returns>What the call was marked.</returns>
    public override int MarkTailFunctionCalls(StructuredQName qName, int arity)
    {
        _tailCall = FunctionName!.Equals(qName) && arity == Arity ? SelfTailCall : ForeignTailCall;
        return _tailCall;
    }

    /// <inheritdoc/>
    public override IFunctionItem GetTargetFunction(IXPathContext context) =>
        _function ?? throw new InvalidOperationException("The function call is not bound");

    /// <inheritdoc/>
    public override Expression PreEvaluate(ExpressionVisitor visitor) => this;

    /// <inheritdoc/>
    public override IItemType ItemType => _staticType is null ? AnyItemType.Instance : _staticType.PrimaryType;

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) =>
        _function is null ? UType.Any : _function.ResultType.PrimaryType.UType;

    /// <inheritdoc/>
    public override int IntrinsicDependencies => StaticProperty.DependsOnUserFunctions;

    /// <inheritdoc/>
    public override bool IsUpdatingExpression => false;

    // The Java takes the special properties of a private or final function's body: those are
    // XSLT's visibilities, so an XQuery function call has the default properties.

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        if (_function is null)
        {
            throw new NotSupportedException("UserFunctionCall.copy()");
        }
        var ufc = new UserFunctionCall();
        ufc.SetFunction(_function);
        if (_staticType is not null)
        {
            ufc.SetStaticType(_staticType);
        }
        ExpressionTool.CopyLocationInfo(this, ufc);
        var a2 = new Expression[Arity];
        for (var i = 0; i < a2.Length; i++)
        {
            a2[i] = GetArg(i).Copy(rebindings);
        }
        ufc.SetArguments(a2);
        return ufc;
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality() =>
        _staticType is null ? StaticProperty.AllowsZeroOrMore : _staticType.Cardinality;

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        var e = base.TypeCheck(visitor, contextInfo);
        if (e != this)
        {
            return e;
        }
        if (_function is not null)
        {
            CheckFunctionCall(_function, visitor);
            if (_staticType is null || _staticType.Equals(SequenceType.AnySequence))
            {
                // Try to get a better static type.
                _staticType = _function.ResultType;
            }
        }
        return this;
    }

    // The Java's optimize tries to inline the function; inlining isn't ported.

    /// <inheritdoc/>
    public override int GetImplementationMethod() =>
        Saxon.Value.Cardinality.AllowsMany(Cardinality) ? IterateMethod | ProcessMethod : EvaluateMethod;

    /// <inheritdoc/>
    public override string ExpressionName => "userFunctionCall";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() =>
        IsTailCall ? new TailCallElaborator() : new UserFunctionCallElaborator();

    // Makes the evaluator of each argument: eager where the argument depends on the focus
    // position or size, or calls user functions; otherwise lazy.
    private ISequenceEvaluator[] AllocateArgumentEvaluators()
    {
        var evaluators = new ISequenceEvaluator[Arity];
        var i = 0;
        foreach (var o in Operands())
        {
            var arg = o.ChildExpression;
            // The Java substitutes a parameter's default value (XQuery 4.0) and uses streamed and
            // indexed evaluators here.
            if ((arg.Dependencies & UnhandledDependencies) != 0)
            {
                evaluators[i] = arg.MakeElaborator().Eagerly();
            }
            else if (arg is Instruct.Block block && block.IsCandidateForSharedAppend())
            {
                // If the expression is a Block, that is, it is appending a value to a sequence,
                // then we have the opportunity to use a shared list underpinning the old value and
                // the new. This takes precedence over lazy evaluation.
                evaluators[i] = new SharedAppendEvaluator(block);
            }
            else
            {
                evaluators[i] = LearningEvaluator.MakeLearningEvaluator(arg, arg.MakeElaborator().Lazily(true, false));
            }
            i++;
        }
        return evaluators;
    }

    // A call in a tail position: evaluates the arguments and asks the TailCallLoop around the
    // function body to make the call, returning nothing itself.
    private sealed class TailCallElaborator : PullElaborator
    {
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (UserFunctionCall)Expression;
            var argEvaluators = expr.AllocateArgumentEvaluators();
            if (expr.BindingSlot >= 0)
            {
                return context =>
                {
                    var target = expr.GetTargetComponent(context);
                    if (target.IsHiddenAbstractComponent)
                    {
                        throw new XPathException("Cannot call an abstract function (" + expr.FunctionName!.DisplayName +
                                                 ") with no implementation", "XTDE3052");
                    }
                    var info = new TailCallLoop.TailCallComponent(target, (UserFunction)target.Actor);
                    context.MajorContext.RequestTailCall(info, EvaluateArguments(argEvaluators, context));
                    return EmptyIterator.Instance;
                };
            }
            var fixedInfo = new TailCallLoop.TailCallFunction(
                expr._function ?? throw new InvalidOperationException("The function call is not bound"));
            return context =>
            {
                context.MajorContext.RequestTailCall(fixedInfo, EvaluateArguments(argEvaluators, context));
                return EmptyIterator.Instance;
            };
        }
    }

    private static ISequence[] EvaluateArguments(ISequenceEvaluator[] argEvaluators, IXPathContext context)
    {
        var actualArgs = new ISequence[argEvaluators.Length];
        for (var i = 0; i < actualArgs.Length; i++)
        {
            actualArgs[i] = argEvaluators[i].Evaluate(context);
        }
        return actualArgs;
    }

    private sealed class UserFunctionCallElaborator : PullElaborator
    {
        private static ISequence Call(UserFunctionCall expr, UserFunction? fixedTarget, ISequenceEvaluator[] argEvaluators, IXPathContext context)
        {
            var (target, c2, actualArgs) = Prepare(expr, fixedTarget, argEvaluators, context);
            return target.Call(c2, actualArgs);
        }

        private static (UserFunction Target, IXPathContext Context, ISequence[] Arguments) Prepare(
            UserFunctionCall expr, UserFunction? fixedTarget, ISequenceEvaluator[] argEvaluators, IXPathContext context)
        {
            try
            {
                RuntimeHelpers.EnsureSufficientExecutionStack();
            }
            catch (InsufficientExecutionStackException)
            {
                throw new XPathException.StackOverflow(
                    "Too many nested function calls. May be due to infinite recursion",
                    "SXLM0001", expr.Location);
            }
            Component? component = null;
            if (expr.BindingSlot >= 0)
            {
                component = expr.GetTargetComponent(context);
                if (component.IsHiddenAbstractComponent)
                {
                    throw new XPathException("Cannot call an abstract function (" + expr.FunctionName!.DisplayName +
                                             ") with no implementation", "XTDE3052");
                }
            }
            var actualArgs = EvaluateArguments(argEvaluators, context);
            var target = component is null ? fixedTarget! : (UserFunction)component.Actor;
            var c2 = target.MakeNewContext(context, expr);
            if (component is not null)
            {
                ((XPathContextMajor)c2).SetCurrentComponent(component);
            }
            return (target, c2, actualArgs);
        }

        public override PullEvaluator ElaborateForPull()
        {
            var expr = (UserFunctionCall)Expression;
            var target = expr.BindingSlot >= 0 ? null : expr._function ?? throw new InvalidOperationException("The function call is not bound");
            var argEvaluators = expr.AllocateArgumentEvaluators();
            return context => Call(expr, target, argEvaluators, context).Iterate();
        }

        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (UserFunctionCall)Expression;
            var target = expr.BindingSlot >= 0 ? null : expr._function ?? throw new InvalidOperationException("The function call is not bound");
            var argEvaluators = expr.AllocateArgumentEvaluators();
            return context => Call(expr, target, argEvaluators, context).Head();
        }

        /// <inheritdoc/>
        /// <remarks>Calls the function in push mode (<see cref="UserFunction.Process"/>), so the
        /// nodes its body constructs go straight to the output.</remarks>
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (UserFunctionCall)Expression;
            var target = expr.BindingSlot >= 0 ? null : expr._function ?? throw new InvalidOperationException("The function call is not bound");
            var argEvaluators = expr.AllocateArgumentEvaluators();
            return (output, context) =>
            {
                var (function, c2, actualArgs) = Prepare(expr, target, argEvaluators, context);
                function.Process((XPathContextMajor)c2, actualArgs, output);
                return null;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("ufCall", this);
        if (FunctionName is not null)
        {
            output.EmitAttribute("name", FunctionName);
            output.EmitAttribute("tailCall",
                _tailCall == NotTailCall ? "false" : _tailCall == SelfTailCall ? "self" : "foreign");
        }
        output.EmitAttribute("bSlot", BindingSlot);
        foreach (var o in Operands())
        {
            o.ChildExpression.Export(output);
        }
        if (FunctionName is null)
        {
            output.SetChildRole("inline");
            _function!.Body!.Export(output);
            output.EndElement();
        }
        output.EndElement();
    }
}
