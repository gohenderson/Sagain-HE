// Ported from net/sf/saxon/style/StylesheetFunctionLibrary.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Style;

/// <summary>
/// The functions declared with <c>xsl:function</c> in a stylesheet package, while it is
/// compiled. There are two in a package's function library: one before the extension
/// functions, for functions that override them, and one after, for those that don't.
/// </summary>
/// <remarks>XSLT 4.0's optional parameters (a call with fewer arguments than the function has) aren't supported.</remarks>
internal class StylesheetFunctionLibrary : IFunctionLibrary
{
    private Dictionary<StructuredQName, List<Component>>? _functionIndex;

    /// <summary>Makes the library.</summary>
    /// <param name="sheet">The package.</param>
    /// <param name="overrideExtensionFunction">Whether this library holds the functions that override extension functions.</param>
    public StylesheetFunctionLibrary(StylesheetPackage sheet, bool overrideExtensionFunction)
    {
        StylesheetPackage = sheet ?? throw new ArgumentNullException(nameof(sheet));
        IsOverrideExtensionFunction = overrideExtensionFunction;
    }

    /// <summary>Whether this library holds the functions that override extension functions.</summary>
    public bool IsOverrideExtensionFunction { get; }

    /// <summary>The package.</summary>
    public StylesheetPackage StylesheetPackage { get; }

    /// <summary>
    /// A call on a function in the package, or null if there's none with that name and an
    /// arity range that fits (or it belongs to the other library of the pair).
    /// </summary>
    public Expression? Bind(SymbolicName.F symbolicName, Expression[] staticArgs, IDictionary<StructuredQName, int>? keywords,
                            IStaticContext env, IList<string> reasons)
    {
        if (symbolicName is null)
        {
            throw new ArgumentNullException(nameof(symbolicName));
        }
        if (staticArgs is null)
        {
            throw new ArgumentNullException(nameof(staticArgs));
        }
        var c = GetFunction(symbolicName.ComponentName, staticArgs.Length);
        if (c is null)
        {
            return null;
        }
        var fn = (UserFunction)c.Actor;
        fn.IncrementReferenceCount();
        if (fn.IsOverrideExtensionFunction != IsOverrideExtensionFunction)
        {
            return null;
        }
        var fc = new UserFunctionCall();
        fc.SetFunction(fn);
        fc.SetFunctionName(fn.FunctionName);
        if (staticArgs.Length == fn.Arity && (keywords is null || keywords.Count == 0))
        {
            fc.SetArguments(staticArgs);
        }
        else
        {
            throw new XPathException("Calls with keyword arguments or omitted optional arguments (XSLT 4.0) are not supported", "XPST0017");
        }
        var elem = ExpressionContext.GetXsltElement(env);
        if (elem is not null)
        {
            var psm = elem.Compilation.PrincipalStylesheetModule!;
            psm.AddFixupAction(() =>
            {
                if (fc.Function is null)
                {
                    var target = psm.GetComponent(fc.SymbolicName);
                    if (target?.Actor is UserFunction fn1)
                    {
                        fc.SetStaticType(fn1.ResultType);
                    }
                    else
                    {
                        throw new XPathException("There is no available function named " + fc.DisplayName +
                                                 " with " + fc.Arity + " arguments", "XPST0017").WithLocation(fc.Location);
                    }
                }
            });
        }
        return fc;
    }

    private void BuildFunctionIndex()
    {
        _functionIndex = [];
        foreach (var entry in StylesheetPackage.ComponentIndex)
        {
            if (entry.Value.ComponentKind == StandardNames.XslFunction)
            {
                var functionName = entry.Key.ComponentName;
                if (!_functionIndex.TryGetValue(functionName, out var list))
                {
                    list = [];
                    _functionIndex[functionName] = list;
                }
                list.Add(entry.Value);
            }
        }
    }

    private Component? GetFunction(StructuredQName name, int actualArgs)
    {
        if (_functionIndex is null)
        {
            BuildFunctionIndex();
        }
        if (!_functionIndex!.TryGetValue(name, out var candidates))
        {
            return null;
        }
        foreach (var c in candidates)
        {
            var fn = (UserFunction)c.Actor;
            if (fn.MinimumArity <= actualArgs && fn.Arity >= actualArgs)
            {
                fn.IncrementReferenceCount();
                return c;
            }
        }
        return null;
    }

    /// <inheritdoc/>
    public IFunctionItem? GetFunctionItem(SymbolicName.F functionName, IStaticContext staticContext)
    {
        if (functionName is null)
        {
            throw new ArgumentNullException(nameof(functionName));
        }
        var c = GetFunction(functionName.ComponentName, functionName.Arity);
        if (c is null)
        {
            return null;
        }
        var uf = (UserFunction)c.Actor;
        if (uf.Arity > functionName.Arity)
        {
            // The Java makes a ContextDependentUserFunction, for XSLT 4.0's optional parameters.
            throw new XPathException("Function items for functions with optional parameters (XSLT 4.0) are not supported");
        }
        return uf;
    }

    /// <inheritdoc/>
    public bool IsAvailable(SymbolicName.F symbolicName, int languageLevel) =>
        StylesheetPackage.GetFunction(symbolicName) is not null;

    /// <inheritdoc/>
    public IFunctionLibrary Copy() => this;
}
