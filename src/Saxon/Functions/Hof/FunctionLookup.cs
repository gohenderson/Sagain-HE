// Ported from net/sf/saxon/functions/hof/FunctionLookup.java (Saxon-HE 13.1).
// Copyright (c) 2011-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Style;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Functions.Hof;

/// <summary>
/// The function <c>function-lookup()</c> in XPath 3.0. It takes as arguments a function name
/// (QName) and arity, and returns a function item representing that function if found, or an
/// empty sequence if not found.
/// </summary>
/// <remarks>
/// A stylesheet that calls it keeps its unused functions, as in the Java. The rest of the Java's
/// handling of stylesheet packages (a package's own function library, abstract functions,
/// declaring components) and its export agent aren't ported; the configuration's list of
/// disabled functions isn't ported either.
/// </remarks>
internal class FunctionLookup : ContextAccessorFunction
{
    private IXPathContext? _boundContext;

    /// <summary>Whether two calls are equivalent: the same function, with the same static context.</summary>
    /// <param name="obj">The other.</param>
    public override bool Equals(object? obj) =>
        base.Equals(obj) && Equals(LocalRetainedStaticContext, ((FunctionLookup)obj!).LocalRetainedStaticContext);

    /// <inheritdoc/>
    public override int GetHashCode() => base.GetHashCode();

    /// <summary>
    /// Makes the call. A stylesheet that looks functions up keeps its unused functions, since the
    /// lookup might need them.
    /// </summary>
    /// <param name="arguments">The arguments.</param>
    public override Expression MakeFunctionCall(params Expression[] arguments)
    {
        if (RetainedStaticContext.PackageData is StylesheetPackage pack)
        {
            pack.SetRetainUnusedFunctions();
        }
        return base.MakeFunctionCall(arguments);
    }

    /// <summary>
    /// Binds the context to the function's closure: the context item and position at the point of
    /// the call are used in preference to those where the function is actually called.
    /// </summary>
    /// <param name="context">The context to which the function applies.</param>
    public override IFunctionItem BindContext(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var bound = (FunctionLookup)MakeFunction("function-lookup", RetainedStaticContext, 2);
        var focusIterator = context.CurrentIterator;
        if (focusIterator is not null)
        {
            var c2 = context.NewMinorContext();
            var mi = new ManualIterator(context.ContextItem, focusIterator.Position);
            c2.CurrentIterator = mi;
            bound._boundContext = c2;
        }
        else
        {
            bound._boundContext = context;
        }
        return bound;
    }

    /// <summary>Finds a function by name and arity.</summary>
    /// <param name="name">The function's name.</param>
    /// <param name="arity">The function's arity.</param>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The function, or null if there's none.</returns>
    /// <exception cref="XPathException">A dynamic error.</exception>
    public IFunctionItem? Lookup(StructuredQName name, int arity, IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (context.Configuration.IsDisabledFunction(name))
        {
            return null;
        }
        var controller = context.Controller;
        var exec = controller?.Executable;
        var rsc = RetainedStaticContext;
        var ic = rsc.Reinstate();
        var pd = rsc.PackageData;
        var lib = pd is Style.StylesheetPackage pack ? pack.FunctionLibrary : exec?.FunctionLibrary;
        if (lib is null)
        {
            return null;
        }
        var sn = new SymbolicName.F(name, arity);
        try
        {
            var foundFunction = lib.GetFunctionItem(sn, ic);
            if (foundFunction is null)
            {
                return null;
            }
            if (foundFunction is IContextAccessorFunction { DependsOnContext: true } caf)
            {
                // The function is context-dependent, so it needs to be bound to the
                // dynamic context of the call on function-lookup
                return caf.BindContext(context);
            }
            // A function with no dynamic context dependencies
            if (foundFunction is Expr.Instruct.UserFunction { DeclaredVisibility: Visibility.Abstract })
            {
                return null;
            }
            return foundFunction;
        }
        catch (XPathException e) when (e.HasErrorCode("XPST0017"))
        {
            return null;
        }
    }

    /// <summary>
    /// The special properties of a call: it has side effects, which prevents the inlining of
    /// functions or variables that call <c>function-lookup()</c>, because the dynamic context
    /// might be different.
    /// </summary>
    /// <param name="arguments">The actual arguments.</param>
    public override int GetSpecialProperties(Expression[] arguments) =>
        base.GetSpecialProperties(arguments) | StaticProperty.HasSideEffects;

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var c = _boundContext ?? context;
        var qname = (QNameValue)arguments[0].Head()!;
        var arity = (IntegerValue)arguments[1].Head()!;
        var fi = Lookup(qname.StructuredQName, (int)arity.ToLong(), c);
        if (fi is null)
        {
            return EmptySequence.Instance;
        }
        var target = fi is Expr.Instruct.UserFunction uf ? uf.DeclaringComponent : null;
        if (fi is ContextAccessorFunction caf)
        {
            fi = caf.BindContext(c);
        }
        return new UserFunctionReference.BoundUserFunction(fi, (int)arity.ToLong(), target, c.Controller!);
    }
}
