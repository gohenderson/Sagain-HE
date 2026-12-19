// Ported from net/sf/saxon/query/ImportedFunctionLibrary.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Query;

/// <summary>
/// The functions a module can call from the modules it imports: those of the query's global
/// library in the imported namespaces.
/// </summary>
internal class ImportedFunctionLibrary : IXQueryFunctionBinder
{
    private readonly XQueryFunctionLibrary _baseLibrary;
    private readonly HashSet<NamespaceUri> _namespaces = new();

    /// <summary>A library with no namespaces imported yet.</summary>
    /// <param name="importingModule">The module that imports.</param>
    /// <param name="baseLibrary">The query's library of all functions.</param>
    public ImportedFunctionLibrary(QueryModule importingModule, XQueryFunctionLibrary baseLibrary)
    {
        ImportingModule = importingModule;
        _baseLibrary = baseLibrary ?? throw new ArgumentNullException(nameof(baseLibrary));
    }

    /// <summary>The module that imports.</summary>
    public QueryModule ImportingModule { get; set; }

    /// <summary>Adds a namespace whose functions can be called.</summary>
    /// <param name="ns">The namespace.</param>
    public void AddImportedNamespace(NamespaceUri ns) => _namespaces.Add(ns);

    /// <inheritdoc/>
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
        var uri = symbolicName.ComponentName.NamespaceUri;
        var rsc = new RetainedStaticContext(env);
        foreach (var arg in staticArgs)
        {
            if (arg.LocalRetainedStaticContext is null)
            {
                arg.SetRetainedStaticContext(rsc);
            }
        }
        return _namespaces.Contains(uri) ? _baseLibrary.Bind(symbolicName, staticArgs, keywords, env, reasons) : null;
    }

    /// <inheritdoc/>
    public XQueryFunction? GetDeclaration(StructuredQName functionName, int staticArgs) =>
        _namespaces.Contains((functionName ?? throw new ArgumentNullException(nameof(functionName))).NamespaceUri)
            ? _baseLibrary.GetDeclaration(functionName, staticArgs)
            : null;

    /// <inheritdoc/>
    public IFunctionLibrary Copy()
    {
        var lib = new ImportedFunctionLibrary(ImportingModule, _baseLibrary);
        foreach (var ns in _namespaces)
        {
            lib.AddImportedNamespace(ns);
        }
        return lib;
    }

    /// <inheritdoc/>
    public IFunctionItem? GetFunctionItem(SymbolicName.F functionName, IStaticContext staticContext) =>
        _namespaces.Contains((functionName ?? throw new ArgumentNullException(nameof(functionName))).ComponentName.NamespaceUri)
            ? _baseLibrary.GetFunctionItem(functionName, staticContext)
            : null;

    /// <inheritdoc/>
    public bool IsAvailable(SymbolicName.F symbolicName, int languageLevel) =>
        _namespaces.Contains((symbolicName ?? throw new ArgumentNullException(nameof(symbolicName))).ComponentName.NamespaceUri)
        && _baseLibrary.IsAvailable(symbolicName, languageLevel);
}
