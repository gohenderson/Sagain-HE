// Ported from net/sf/saxon/functions/IntegratedFunctionLibrary.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Functions;

/// <summary>The library of integrated extension functions registered with a configuration.</summary>
internal class IntegratedFunctionLibrary : IFunctionLibrary
{
    private Dictionary<StructuredQName, ExtensionFunctionDefinition> _functions = [];

    /// <summary>Registers a function, replacing any with the same name.</summary>
    /// <param name="function">The function.</param>
    public void RegisterFunction(ExtensionFunctionDefinition function)
    {
        if (function is null)
        {
            throw new ArgumentNullException(nameof(function));
        }
        _functions[function.FunctionQName] = function;
    }

    /// <inheritdoc/>
    public Expression? Bind(SymbolicName.F symbolicName, Expression[] staticArgs, IDictionary<StructuredQName, int>? keywords,
                            IStaticContext env, IList<string> reasons)
    {
        if (symbolicName is null)
        {
            throw new ArgumentNullException(nameof(symbolicName));
        }
        if (!_functions.TryGetValue(symbolicName.ComponentName, out var defn))
        {
            return null;
        }
        if (keywords is not null && keywords.Count != 0)
        {
            reasons?.Add("Calls to external Java functions cannot use keyword arguments");
            return null;
        }
        return MakeFunctionCall(defn, staticArgs);
    }

    /// <summary>Makes a call to an integrated extension function.</summary>
    /// <param name="defn">The function's definition.</param>
    /// <param name="staticArgs">The argument expressions.</param>
    public static Expression MakeFunctionCall(ExtensionFunctionDefinition defn, Expression[] staticArgs)
    {
        if (defn is null)
        {
            throw new ArgumentNullException(nameof(defn));
        }
        var f = defn.MakeCallExpression();
        f.Definition = defn;
        var fc = new IntegratedFunctionCall(defn.FunctionQName, f);
        fc.SetArguments(staticArgs);
        return fc;
    }

    /// <inheritdoc/>
    public IFunctionItem? GetFunctionItem(SymbolicName.F functionName, IStaticContext staticContext)
    {
        if (functionName is null)
        {
            throw new ArgumentNullException(nameof(functionName));
        }
        if (!_functions.TryGetValue(functionName.ComponentName, out var defn))
        {
            return null;
        }
        try
        {
            return defn.AsFunction(functionName.Arity);
        }
        catch (Exception err) when (err is not OutOfMemoryException)
        {
            throw new XPathException("Failed to create call to extension function " + functionName.ComponentName.DisplayName, err);
        }
    }

    /// <inheritdoc/>
    public bool IsAvailable(SymbolicName.F symbolicName, int languageLevel)
    {
        if (symbolicName is null)
        {
            throw new ArgumentNullException(nameof(symbolicName));
        }
        var arity = symbolicName.Arity;
        return _functions.TryGetValue(symbolicName.ComponentName, out var defn)
               && defn.MaximumNumberOfArguments >= arity && defn.MinimumNumberOfArguments <= arity;
    }

    /// <inheritdoc/>
    public IFunctionLibrary Copy() =>
        new IntegratedFunctionLibrary { _functions = new Dictionary<StructuredQName, ExtensionFunctionDefinition>(_functions) };
}
