// Ported from net/sf/saxon/expr/instruct/Actor.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;

namespace Sagain.Expr.Instruct;

/// <summary>
/// What a function, template or global variable has in common: a body, a stack frame and a
/// location.
/// </summary>
/// <remarks>
/// In the Java an actor owns its body as an <c>ExpressionOwner</c>, and is its own
/// <c>Location</c>.
/// </remarks>
internal abstract class Actor : ILocation, IExportAgent
{
    private Expression? _body;

    /// <summary>The actor's symbolic name (its kind, name and arity).</summary>
    public abstract SymbolicName SymbolicName { get; }

    /// <summary>The name of the kind of component, for traces: the local name of its kind (Java <c>getTracingTag</c>).</summary>
    public virtual string TracingTag => StandardNames.GetLocalName(SymbolicName.ComponentKind);

    /// <summary>The actor's name.</summary>
    public StructuredQName ComponentName => SymbolicName.ComponentName;

    /// <summary>The package (static information shared by the expressions) it belongs to.</summary>
    public PackageData? PackageData { get; set; }

    /// <summary>The body.</summary>
    public Expression? Body
    {
        get => _body;
        set
        {
            _body = value;
            if (value is not null)
            {
                value.ParentExpression = null;
            }
        }
    }

    /// <summary>The stack frame's layout: the slots of the local variables and parameters.</summary>
    public SlotManager? StackFrameMap { get; set; }

    /// <summary>The static context kept for evaluation.</summary>
    public RetainedStaticContext? RetainedStaticContext { get; set; }

    /// <summary>The location.</summary>
    public ILocation Location => this;

    /// <inheritdoc/>
    public int LineNumber { get; set; }

    /// <inheritdoc/>
    public int ColumnNumber { get; set; }

    /// <inheritdoc/>
    public string? SystemId { get; set; }

    /// <inheritdoc/>
    public string? PublicId => null;

    /// <inheritdoc/>
    public ILocation SaveLocation() => this;

    private readonly object _lock = new();
    private Elab.PushEvaluator? _pushEvaluator;

    /// <summary>The component this actor is the code of, or null if it hasn't been made.</summary>
    public Component? DeclaringComponent { get; set; }

    /// <summary>The visibility given in the declaration, or <see cref="Visibility.Undefined"/>.</summary>
    public Visibility DeclaredVisibility { get; set; } = Visibility.Undefined;

    /// <summary>Makes the component this actor is the code of, if it hasn't been made.</summary>
    /// <param name="visibility">The component's visibility.</param>
    /// <returns>The component.</returns>
    public Component MakeDeclaringComponent(Visibility visibility) =>
        DeclaringComponent ??= Component.MakeComponent(this, visibility, VisibilityProvenance.Defaulted);

    /// <summary>Makes the component this actor is the code of, in a package, if it hasn't been made.</summary>
    /// <param name="visibility">The component's visibility.</param>
    /// <param name="declaringPackage">The package that declares it.</param>
    /// <returns>The component.</returns>
    public Component MakeDeclaringComponent(Visibility visibility, Style.StylesheetPackage declaringPackage) =>
        DeclaringComponent ??= Component.MakeComponent(this, visibility, VisibilityProvenance.Defaulted, declaringPackage, declaringPackage);

    /// <summary>
    /// The component this actor is the code of, made if it hasn't been, with the visibility
    /// its declaration gives (public for a global parameter, private otherwise, by default).
    /// </summary>
    /// <param name="declaration">The declaration.</param>
    /// <returns>The component.</returns>
    public Component ObtainDeclaringComponent(Style.StyleElement declaration)
    {
        if (declaration is null)
        {
            throw new ArgumentNullException(nameof(declaration));
        }
        if (DeclaringComponent is null)
        {
            var declaringPackage = declaration.ContainingPackage;
            var defaultVisibility = declaration is Style.XSLGlobalParam ? Visibility.Public : Visibility.Private;
            var declaredVisibility = declaration.DeclaredVisibility;
            var actualVisibility = declaredVisibility == Visibility.Undefined ? defaultVisibility : declaredVisibility;
            var provenance = declaredVisibility == Visibility.Undefined ? VisibilityProvenance.Defaulted : VisibilityProvenance.Explicit;
            DeclaringComponent = Component.MakeComponent(this, actualVisibility, provenance, declaringPackage, declaringPackage);
        }
        return DeclaringComponent;
    }

    /// <summary>
    /// Gives each reference to another component in the body a binding slot in the component's
    /// table of bindings, if the component was declared in this package.
    /// </summary>
    /// <param name="pack">The package.</param>
    public virtual void AllocateAllBindingSlots(Style.StylesheetPackage pack)
    {
        if (Body is not null && DeclaringComponent!.DeclaringPackage == pack && PackageData!.IsXslt)
        {
            AllocateBindingSlotsRecursive(pack, this, Body, DeclaringComponent.ComponentBindings);
        }
    }

    /// <summary>Gives each component reference in an expression a binding slot.</summary>
    /// <param name="pack">The package.</param>
    /// <param name="p">The component whose code the expression is part of.</param>
    /// <param name="exp">The expression.</param>
    /// <param name="bindings">The component's bindings.</param>
    public static void AllocateBindingSlotsRecursive(Style.StylesheetPackage pack, Actor p, Expression exp, IList<ComponentBinding> bindings)
    {
        if (p is null)
        {
            throw new ArgumentNullException(nameof(p));
        }
        if (exp is null)
        {
            throw new ArgumentNullException(nameof(exp));
        }
        if (exp is IComponentInvocation invocation)
        {
            p.ProcessComponentReference(pack, invocation, bindings);
        }
        foreach (var o in exp.Operands())
        {
            AllocateBindingSlotsRecursive(pack, p, o.ChildExpression, bindings);
        }
    }

    private void ProcessComponentReference(Style.StylesheetPackage pack, IComponentInvocation invocation, IList<ComponentBinding> bindings)
    {
        var name = invocation.SymbolicName;
        if (name is null)
        {
            // there is no target component, e.g. with xsl:next-match or xsl:apply-imports
            return;
        }
        var target = pack.GetComponent(name);
        if (target is null && name.ComponentName.HasUri(NamespaceUri.Xslt) && name.ComponentName.LocalPart == "original")
        {
            target = pack.GetOverriddenComponent(SymbolicName);
        }
        if (target is null)
        {
            throw new InvalidOperationException("Target of component reference " + name + " is undefined");
        }
        if (invocation.BindingSlot >= 0)
        {
            throw new InvalidOperationException("**** Component reference " + name + " is already bound");
        }
        var cb = new ComponentBinding(name, target);
        lock (bindings)
        {
            // bug 6348
            var slot = bindings.Count;
            bindings.Add(cb);
            invocation.BindingSlot = slot;
        }
    }

    /// <summary>Evaluates the body in push mode.</summary>
    /// <param name="output">The destination.</param>
    /// <param name="context">The dynamic context.</param>
    /// <returns>Null, or a tail call the caller must make.</returns>
    protected ITailCall? Process(Event.IOutputter output, IXPathContext context)
    {
        if (System.Threading.Volatile.Read(ref _pushEvaluator) is null)
        {
            lock (_lock)
            {
                _pushEvaluator ??= (Body ?? throw new InvalidOperationException("No body")).MakeElaborator().ElaborateForPush();
            }
        }
        return _pushEvaluator!(output, context);
    }

    /// <summary>Writes the component's code to an expression presenter.</summary>
    /// <param name="output">The presenter.</param>
    /// <exception cref="XPathException">The export fails.</exception>
    public abstract void Export(ExpressionPresenter output);

    /// <summary>Whether the component can be exported (Java <c>isExportable</c>).</summary>
    public virtual bool IsExportable => true;
}
