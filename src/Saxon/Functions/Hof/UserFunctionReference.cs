// Ported from net/sf/saxon/functions/hof/UserFunctionReference.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Functions.Hof;

/// <summary>
/// A reference to a user-defined function as a value: in XPath, an inline function expression,
/// which delivers the function item.
/// </summary>
/// <remarks>
/// In XSLT, a reference has a binding slot in its component's bindings, by which it finds the
/// function's component at run time (which may be an overriding function in a package that
/// uses this one).
/// </remarks>
internal class UserFunctionReference : Expression, ICallable, IUserFunctionResolvable, IComponentInvocation
{
    private readonly SymbolicName.F _functionName;
    private int _optimizeCounter;
    private int _typeCheckCounter;

    /// <summary>Creates a reference to a function.</summary>
    /// <param name="target">The function.</param>
    public UserFunctionReference(UserFunction target)
    {
        NominalTarget = target ?? throw new ArgumentNullException(nameof(target));
        _functionName = (SymbolicName.F)target.SymbolicName;
    }

    /// <summary>Creates a reference to a function, under a name.</summary>
    /// <param name="target">The function.</param>
    /// <param name="name">The name and arity.</param>
    public UserFunctionReference(UserFunction target, SymbolicName.F name)
    {
        NominalTarget = target ?? throw new ArgumentNullException(nameof(target));
        _functionName = name ?? throw new ArgumentNullException(nameof(name));
    }

    /// <summary>Creates a reference to a function known only by its name and arity, as an SEF
    /// file has it; the loader binds it (<see cref="SetFunction"/>) before it's used.</summary>
    /// <param name="name">The name and arity.</param>
    public UserFunctionReference(SymbolicName.F name)
    {
        _functionName = name ?? throw new ArgumentNullException(nameof(name));
        NominalTarget = null!; // bound by SetFunction, as in the Java
    }

    /// <summary>The function.</summary>
    public UserFunction NominalTarget { get; private set; }

    /// <summary>
    /// Binds the reference to the function now compiled (in XQuery, a reference made before its
    /// function was compiled first refers to a place-holder).
    /// </summary>
    /// <param name="target">The function.</param>
    /// <exception cref="ArgumentException">The function's name or arity doesn't match.</exception>
    public void SetFunction(UserFunction target)
    {
        if (target is null)
        {
            throw new ArgumentNullException(nameof(target));
        }
        if (!target.SymbolicName.ComponentName.Equals(_functionName.ComponentName))
        {
            throw new ArgumentException("Function name does not match", nameof(target));
        }
        if (target.MinimumArity > _functionName.Arity || target.Arity < _functionName.Arity)
        {
            throw new ArgumentException("Function arity does not match", nameof(target));
        }
        NominalTarget = target;
    }

    /// <inheritdoc/>
    public override Expression Simplify()
    {
        if (NominalTarget.FunctionName.HasUri(NamespaceUri.Anonymous) && _typeCheckCounter == 0)
        {
            _typeCheckCounter++;
            NominalTarget.Body = NominalTarget.Body!.Simplify();
            _typeCheckCounter--;
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (NominalTarget.FunctionName.HasUri(NamespaceUri.Anonymous) && _typeCheckCounter == 0)
        {
            _typeCheckCounter++;
            NominalTarget.TypeCheck(visitor);
            _typeCheckCounter--;
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        if (NominalTarget.FunctionName.HasUri(NamespaceUri.Anonymous) && _optimizeCounter == 0)
        {
            _optimizeCounter++;
            var o = NominalTarget.Body!.Optimize(visitor, ContextItemStaticInfo.Absent);
            NominalTarget.Body = o;
            var slotManager = new SlotManager();
            for (var i = 0; i < Arity; i++)
            {
                var param = NominalTarget.ParameterDefinitions[i];
                slotManager.AllocateSlotNumber(param.VariableQName, param);
            }
            ExpressionTool.AllocateSlots(o, Arity, slotManager);
            NominalTarget.StackFrameMap = slotManager;
            _optimizeCounter--;
        }
        return this;
    }

    /// <summary>The names of the function's parameters.</summary>
    public StructuredQName[] ParameterNames => NominalTarget.ParameterNames;

    /// <summary>The function's name and arity.</summary>
    public SymbolicName.F SymbolicName => _functionName;

    SymbolicName IComponentInvocation.SymbolicName => _functionName;

    /// <inheritdoc/>
    public int BindingSlot { get; set; } = -1;

    /// <inheritdoc/>
    public Component? FixedTarget => NominalTarget.DeclaringComponent;

    /// <summary>The function's name.</summary>
    public StructuredQName FunctionName => NominalTarget.FunctionName;

    /// <summary>The arity.</summary>
    public int Arity => _functionName.Arity;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override int GetImplementationMethod() => EvaluateMethod;

    /// <inheritdoc/>
    // the target is null while an SEF file is being loaded
    public override IItemType ItemType => NominalTarget is null ? AnyFunctionType.Instance : NominalTarget.FunctionItemType;

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() => StaticProperty.ComputedFunction;

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) => UType.Function;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings) =>
        new UserFunctionReference(NominalTarget, _functionName)
        {
            _optimizeCounter = _optimizeCounter,
            _typeCheckCounter = _typeCheckCounter,
        };

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => MakeElaborator().ElaborateForItem()(context);

    /// <inheritdoc/>
    public ISequence Call(IXPathContext context, ISequence[] arguments) => EvaluateItem(context)!;

    /// <inheritdoc/>
    public override string ExpressionName => "UserFunctionReference";

    /// <inheritdoc/>
    public override string ToString() => FunctionName.EQName + "#" + Arity;

    /// <inheritdoc/>
    public override string ToShortString() => FunctionName.DisplayName + "#" + Arity;

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new UserFunctionReferenceElaborator();

    private sealed class UserFunctionReferenceElaborator : ItemElaborator
    {
        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (UserFunctionReference)Expression;
            if (expr.BindingSlot == -1)
            {
                return context => new BoundUserFunction(
                    expr.NominalTarget, expr.Arity, expr.NominalTarget.DeclaringComponent, context.Controller!);
            }
            return context =>
            {
                var targetComponent = context.GetTargetComponent(expr.BindingSlot)!;
                return new BoundUserFunction(
                    (UserFunction)targetComponent.Actor, expr.Arity, targetComponent, context.Controller!);
            };
        }
    }

    /// <summary>A user-defined function as a function item, bound to the controller under which it was made.</summary>
    /// <remarks>Not ported: <c>export</c> and its export agent (SEF files).</remarks>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:Nested types should not be visible", Justification = "Keeps the Java's structure: UserFunctionReference.BoundUserFunction.")]
    public class BoundUserFunction : AbstractFunction, IContextOriginator
    {
        private readonly int _arity;
        private readonly Component? _component;

        /// <summary>Creates the function item.</summary>
        /// <param name="function">The function.</param>
        /// <param name="arity">The arity.</param>
        /// <param name="component">The function's component (XSLT), or null.</param>
        /// <param name="controller">The controller.</param>
        public BoundUserFunction(IFunctionItem function, int arity, Component? component, Controller controller)
        {
            TargetFunction = function ?? throw new ArgumentNullException(nameof(function));
            _arity = arity;
            _component = component;
            Controller = controller ?? throw new ArgumentNullException(nameof(controller));
        }

        /// <summary>The function.</summary>
        public IFunctionItem TargetFunction { get; }

        /// <summary>The controller.</summary>
        public Controller Controller { get; }

        /// <inheritdoc/>
        public override IXPathContext MakeNewContext(IXPathContext callingContext, IContextOriginator? originator)
        {
            if (callingContext is null)
            {
                throw new ArgumentNullException(nameof(callingContext));
            }
            if (Controller.Configuration != callingContext.Configuration)
            {
                throw new InvalidOperationException(
                    "A function created under one Configuration cannot be called under a different Configuration");
            }
            var c2 = Controller.NewXPathContext();
            c2.TemporaryOutputState = StandardNames.XslFunction;
            c2.CurrentOutputUri = null;
            c2.SetCurrentComponent(_component);
            c2.SetResourceResolver(callingContext.ResourceResolver);
            c2.Origin = originator;
            c2.Caller = callingContext;
            return TargetFunction.MakeNewContext(c2, originator);
        }

        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            // The Java fills in an XPath 4.0 function's defaulted arguments here.
            var c2 = TargetFunction.MakeNewContext(context, this);
            if (c2 is XPathContextMajor major && _component is not null)
            {
                major.SetCurrentComponent(_component);
            }
            return TargetFunction.Call(c2, arguments);
        }

        /// <inheritdoc/>
        public override IFunctionItemType FunctionItemType =>
            TargetFunction is UserFunction uf ? uf.GetFunctionItemType(Arity) : TargetFunction.FunctionItemType;

        /// <inheritdoc/>
        public override StructuredQName? FunctionName => TargetFunction.FunctionName;

        /// <inheritdoc/>
        public override int Arity => _arity;

        /// <inheritdoc/>
        public override string Description => TargetFunction.Description;

        /// <inheritdoc/>
        public override bool Equals(object? obj) =>
            ReferenceEquals(this, obj) ||
            (obj is BoundUserFunction buf && ReferenceEquals(TargetFunction, buf.TargetFunction) && Arity == buf.Arity);

        /// <inheritdoc/>
        public override int GetHashCode() => TargetFunction.GetHashCode() ^ (Arity << 13);

        /// <inheritdoc/>
        public override string UniqueIdentifier => TargetFunction.Description;
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        var options = output.Options;
        if (NominalTarget.DeclaringComponent is null)
        {
            // An inline function declared within a static expression, such as one bound to a static
            // global variable: it has no component of its own, so it's expanded inline.
            output.StartElement("inlineFn");
            NominalTarget.Export(output);
            output.EndElement();
        }
        else
        {
            var rootPackage = options.RootPackage;
            var containingPackage = NominalTarget.DeclaringComponent.ContainingPackage;
            if (rootPackage is not null && !(rootPackage == containingPackage || (containingPackage is not null && rootPackage.Contains(containingPackage))))
            {
                throw new XPathException("Cannot export a package containing a reference to a user-defined function (" +
                    ToShortString() + ") that is not present in the package being exported");
            }
            output.StartElement("ufRef");
            output.EmitAttribute("name", NominalTarget.FunctionName);
            output.EmitAttribute("arity", NominalTarget.Arity);
            output.EmitAttribute("bSlot", BindingSlot);
            output.EndElement();
        }
    }
}
