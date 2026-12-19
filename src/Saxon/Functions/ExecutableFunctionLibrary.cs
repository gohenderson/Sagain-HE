// Ported from net/sf/saxon/functions/ExecutableFunctionLibrary.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Functions;

/// <summary>
/// The user-defined functions of a compiled stylesheet, as they are bound at run time (for
/// <c>function-lookup()</c>, for example): unlike the library used while compiling, every
/// function in it is already compiled.
/// </summary>
internal class ExecutableFunctionLibrary : IFunctionLibrary
{
    private readonly Configuration _config;
    private Dictionary<SymbolicName, UserFunction> _functions = new(20);

    /// <summary>Makes an empty library.</summary>
    /// <param name="config">The configuration.</param>
    public ExecutableFunctionLibrary(Configuration config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
    }

    /// <summary>Adds a function, replacing any with the same name and arity.</summary>
    /// <param name="fn">The function.</param>
    public void AddFunction(UserFunction fn) =>
        _functions[(fn ?? throw new ArgumentNullException(nameof(fn))).SymbolicName] = fn;

    /// <inheritdoc/>
    public Expression? Bind(SymbolicName.F symbolicName, Expression[] staticArgs, IDictionary<StructuredQName, int>? keywords,
                            IStaticContext env, IList<string> reasons)
    {
        if (symbolicName is null)
        {
            throw new ArgumentNullException(nameof(symbolicName));
        }
        if (!_functions.TryGetValue(symbolicName, out var fn))
        {
            return null;
        }
        var fc = new UserFunctionCall();
        fc.SetFunctionName(symbolicName.ComponentName);
        fc.SetArguments(staticArgs);
        fc.SetFunction(fn);
        fc.SetStaticType(fn.ResultType);
        return fc;
    }

    /// <inheritdoc/>
    public IFunctionItem? GetFunctionItem(SymbolicName.F functionName, IStaticContext staticContext)
    {
        if (functionName is null)
        {
            throw new ArgumentNullException(nameof(functionName));
        }
        return _functions.TryGetValue(functionName, out var fn) ? fn : null;
    }

    /// <inheritdoc/>
    public bool IsAvailable(SymbolicName.F symbolicName, int languageLevel) =>
        _functions.ContainsKey(symbolicName ?? throw new ArgumentNullException(nameof(symbolicName)));

    /// <inheritdoc/>
    public IFunctionLibrary Copy() => new ExecutableFunctionLibrary(_config) { _functions = new Dictionary<SymbolicName, UserFunction>(_functions) };

    /// <summary>All the functions.</summary>
    public IEnumerable<UserFunction> AllFunctions => _functions.Values;
}
