// Ported from net/sf/saxon/functions/FunctionLibraryList.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Functions;

/// <summary>A list of function libraries, searched in order.</summary>
/// <remarks>
/// Not ported: XQuery's <c>getDeclaration</c> and the tracing of external function lookups
/// (<c>Feature.TRACE_EXTERNAL_FUNCTIONS</c>), which come with XQuery and extension functions.
/// </remarks>
internal class FunctionLibraryList : IFunctionLibrary
{
    private readonly List<IFunctionLibrary> _libraryList = new(8);

    /// <summary>Adds a library to the end of the list.</summary>
    /// <param name="lib">The library.</param>
    /// <returns>Its position in the list.</returns>
    public int AddFunctionLibrary(IFunctionLibrary lib)
    {
        _libraryList.Add(lib ?? throw new ArgumentNullException(nameof(lib)));
        return _libraryList.Count - 1;
    }

    /// <summary>The library at a position.</summary>
    /// <param name="n">The position.</param>
    public IFunctionLibrary Get(int n) => _libraryList[n];

    /// <summary>The libraries.</summary>
    public IReadOnlyList<IFunctionLibrary> LibraryList => _libraryList;

    /// <inheritdoc/>
    public bool IsAvailable(SymbolicName.F symbolicName, int languageLevel)
    {
        foreach (var lib in _libraryList)
        {
            if (lib.IsAvailable(symbolicName, languageLevel))
            {
                return true;
            }
        }
        return false;
    }

    /// <inheritdoc/>
    public Expression? Bind(SymbolicName.F symbolicName, Expression[] staticArgs, IDictionary<StructuredQName, int>? keywords,
                            IStaticContext env, IList<string> reasons)
    {
        if (symbolicName is null)
        {
            throw new ArgumentNullException(nameof(symbolicName));
        }
        if (env is null)
        {
            throw new ArgumentNullException(nameof(env));
        }
        var config = env.Configuration;
        var debug = config.GetBooleanProperty(Lib.Feature.TraceExternalFunctions)
                    && !NamespaceUri.IsReserved(symbolicName.ComponentName.NamespaceUri);
        var err = config.Logger;
        if (debug)
        {
            err.LogInfo("Looking for function " + symbolicName.ComponentName.EQName + "#" + symbolicName.Arity);
        }
        foreach (var lib in _libraryList)
        {
            if (debug && lib is not FunctionLibraryList)
            {
                // The Java names the library's Java class; this names its .NET type.
                err.LogInfo("Trying " + lib.GetType().FullName);
            }
            var func = lib.Bind(symbolicName, staticArgs, keywords, env, reasons);
            if (func is not null)
            {
                return func;
            }
        }
        if (debug)
        {
            err.LogInfo("Function " + symbolicName.ComponentName.EQName + " not found!");
        }
        return null;
    }

    /// <inheritdoc/>
    public IFunctionItem? GetFunctionItem(SymbolicName.F functionName, IStaticContext staticContext)
    {
        foreach (var lib in LibraryList)
        {
            var fi = lib.GetFunctionItem(functionName, staticContext);
            if (fi is not null)
            {
                return fi;
            }
        }
        return null;
    }

    /// <inheritdoc/>
    public IFunctionLibrary Copy()
    {
        var fll = new FunctionLibraryList();
        foreach (var lib in _libraryList)
        {
            fll._libraryList.Add(lib.Copy());
        }
        return fll;
    }
}
