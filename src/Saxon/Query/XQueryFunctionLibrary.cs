// Ported from net/sf/saxon/query/XQueryFunctionLibrary.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Api;
using Saxon.Expr;
using Saxon.Expr.Instruct;
using Saxon.Expr.Parser;
using Saxon.Functions;
using Saxon.Functions.Hof;
using Saxon.Om;
using Saxon.Trace;
using Saxon.Trans;

namespace Saxon.Query;

/// <summary>The functions declared in a query's modules, by namespace and local name.</summary>
/// <remarks>
/// The Java keeps, for each namespace, an immutable map from local name to a list of the
/// functions of that name, newest first, so that <c>copy</c> can share them; here each copy
/// has its own dictionaries and lists. Not ported: functions with optional parameters (XQuery
/// 4.0) and keyword arguments.
/// </remarks>
public class XQueryFunctionLibrary : IXQueryFunctionBinder
{
    private Dictionary<NamespaceUri, Dictionary<string, List<XQueryFunction>>> _functionsByNamespace = new(20);

    /// <summary>An empty library.</summary>
    /// <param name="config">The configuration.</param>
    public XQueryFunctionLibrary(Configuration config) =>
        Configuration = config ?? throw new ArgumentNullException(nameof(config));

    /// <summary>The configuration.</summary>
    public Configuration Configuration { get; set; }

    /// <summary>Declares a function.</summary>
    /// <param name="function">The function.</param>
    /// <exception cref="XPathException">XQST0034: a function of the same name and arity is already declared.</exception>
    public void DeclareFunction(XQueryFunction function)
    {
        if (function is null)
        {
            throw new ArgumentNullException(nameof(function));
        }
        var functionName = function.FunctionName;
        if (!_functionsByNamespace.TryGetValue(functionName.NamespaceUri, out var localMap))
        {
            localMap = new Dictionary<string, List<XQueryFunction>>();
            _functionsByNamespace[functionName.NamespaceUri] = localMap;
        }
        if (!localMap.TryGetValue(functionName.LocalPart, out var existingFunctions))
        {
            existingFunctions = [];
            localMap[functionName.LocalPart] = existingFunctions;
        }
        foreach (var existing in existingFunctions)
        {
            if (existing == function)
            {
                return;
            }
            if (HasOverlappingArity(function, existing))
            {
                throw new XPathException("Conflicting definition of function " + function.DisplayName +
                                         " (see line " + existing.LineNumber + " in " + (existing.SystemId ?? "null") + ')')
                    .WithErrorCode("XQST0034").AsStaticError().WithLocation(function);
            }
        }
        existingFunctions.Insert(0, function);
    }

    private static bool HasOverlappingArity(XQueryFunction f1, XQueryFunction f2) =>
        f1.MinimumArity <= f2.NumberOfParameters && f2.MinimumArity <= f1.NumberOfParameters;

    /// <inheritdoc/>
    public IFunctionItem? GetFunctionItem(SymbolicName.F functionName, IStaticContext staticContext)
    {
        if (functionName is null)
        {
            throw new ArgumentNullException(nameof(functionName));
        }
        if (staticContext is null)
        {
            throw new ArgumentNullException(nameof(staticContext));
        }
        var fd = GetDeclaration(functionName.ComponentName, functionName.Arity);
        if (fd is null)
        {
            return null;
        }
        if (fd.IsPrivate && fd.SystemId != staticContext.StaticBaseUri)
        {
            throw new XPathException("Cannot call the private function " +
                                     functionName.ComponentName.DisplayName + " from outside its module", "XPST0017");
        }
        var fn = fd.UserFunction;
        if (fn is null)
        {
            // Create a dummy user function to act as the target of the reference
            var uf = new UserFunction { FunctionName = functionName.ComponentName };
            uf.SetResultType(fd.ResultType);
            uf.SetParameterDefinitions(fd.ParameterDefinitions);
            var reference = new UserFunctionReference(uf, functionName);
            fd.RegisterReference(reference);
            return new UnresolvedXQueryFunctionItem(fd, functionName, reference);
        }
        // The Java makes a reduced-arity function for a function with optional parameters
        // (XQuery 4.0), which isn't ported: the arity here always matches.
        return fn;
    }

    /// <inheritdoc/>
    public bool IsAvailable(SymbolicName.F symbolicName, int languageLevel) => GetDeclarationByKey(symbolicName) is not null;

    /// <summary>The namespaces that have functions.</summary>
    public IEnumerable<NamespaceUri> Namespaces => _functionsByNamespace.Keys;

    /// <summary>Adds the functions of another library in one namespace (for a module import).</summary>
    /// <param name="ns">The namespace.</param>
    /// <param name="functions">The other library.</param>
    /// <exception cref="XPathException">XQST0034: a function is declared twice.</exception>
    /// <remarks>
    /// The Java takes the other library's map of the namespace when this library has no
    /// functions in it, and otherwise declares again this library's own functions, not the
    /// other's; this copies the other's functions in the first case and keeps that behaviour
    /// in the second.
    /// </remarks>
    public void AddFunctions(NamespaceUri ns, XQueryFunctionLibrary functions)
    {
        if (functions is null)
        {
            throw new ArgumentNullException(nameof(functions));
        }
        if (!_functionsByNamespace.TryGetValue(ns, out var localMap))
        {
            if (functions._functionsByNamespace.TryGetValue(ns, out var theirs))
            {
                _functionsByNamespace[ns] = CopyLocalMap(theirs);
            }
            return;
        }
        // A snapshot: declaring a function changes the map.
        var declared = new List<XQueryFunction>();
        foreach (var homonyms in localMap.Values)
        {
            declared.AddRange(homonyms);
        }
        foreach (var fn in declared)
        {
            DeclareFunction(fn);
        }
    }

    // A copy of a namespace's functions, so that the copy can change without changing the original
    // (the Java's maps are immutable).
    private static Dictionary<string, List<XQueryFunction>> CopyLocalMap(Dictionary<string, List<XQueryFunction>> localMap)
    {
        var copy = new Dictionary<string, List<XQueryFunction>>(localMap.Count, localMap.Comparer);
        foreach (var e in localMap)
        {
            copy[e.Key] = new List<XQueryFunction>(e.Value);
        }
        return copy;
    }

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
        if (reasons is null)
        {
            throw new ArgumentNullException(nameof(reasons));
        }
        var fd = GetDeclaration(symbolicName.ComponentName, staticArgs.Length);
        if (fd is null)
        {
            return null;
        }
        if (fd.IsPrivate && fd.StaticContext != env)
        {
            reasons.Add("Cannot call the private XQuery function " +
                        symbolicName.ComponentName.DisplayName + " from outside its module");
            return null;
        }
        if (keywords is { Count: > 0 })
        {
            // Keyword arguments are XPath 4.0, which Saxon-HE doesn't parse.
            throw new NotSupportedException("Keyword arguments aren't ported");
        }
        var ufc = new UserFunctionCall();
        ufc.SetFunctionName(fd.FunctionName);
        ufc.SetArguments(staticArgs);
        ufc.SetStaticType(fd.ResultType);
        for (var i = 0; i < staticArgs.Length; i++)
        {
            if (ufc.GetArg(i) is DefaultedArgumentExpression)
            {
                // Parameters with default values (XQuery 4.0) aren't ported.
                throw new XPathException("Argument " + (i + 1) + " has no default value in function "
                                         + symbolicName.ComponentName.EQName, "XPST0017");
            }
            ufc.AdoptChildExpression(ufc.GetArg(i));
        }
        var fn = fd.UserFunction;
        if (fn is null)
        {
            // not yet compiled
            fd.RegisterReference(ufc);
        }
        else
        {
            ufc.SetFunction(fn);
        }
        return ufc;
    }

    /// <inheritdoc/>
    public XQueryFunction? GetDeclaration(StructuredQName functionName, int staticArgs)
    {
        if (functionName is null)
        {
            throw new ArgumentNullException(nameof(functionName));
        }
        if (!_functionsByNamespace.TryGetValue(functionName.NamespaceUri, out var localMap) ||
            !localMap.TryGetValue(functionName.LocalPart, out var homonyms))
        {
            return null;
        }
        foreach (var f in homonyms)
        {
            if (f.MinimumArity <= staticArgs && f.NumberOfParameters >= staticArgs)
            {
                return f;
            }
        }
        return null;
    }

    /// <summary>The declaration of a function, given its name and arity, or null.</summary>
    /// <param name="functionKey">The name and arity.</param>
    public XQueryFunction? GetDeclarationByKey(SymbolicName.F functionKey) =>
        GetDeclaration((functionKey ?? throw new ArgumentNullException(nameof(functionKey))).ComponentName, functionKey.Arity);

    /// <summary>All the functions declared (Java <c>processAllFunctions</c>, which calls an action on each).</summary>
    public IEnumerable<XQueryFunction> AllFunctions
    {
        get
        {
            var all = new List<XQueryFunction>();
            foreach (var localMap in _functionsByNamespace.Values)
            {
                foreach (var homonyms in localMap.Values)
                {
                    all.AddRange(homonyms);
                }
            }
            return all;
        }
    }

    /// <summary>
    /// Compiles every function, then type-checks the calls on them (once every function is
    /// compiled, as calls may be made before a function is declared).
    /// </summary>
    /// <param name="env">The main module.</param>
    /// <exception cref="XPathException">A static error.</exception>
    internal void FixupGlobalFunctions(QueryModule env)
    {
        var visitor = ExpressionVisitor.Make(env);
        foreach (var fn in AllFunctions)
        {
            fn.Compile();
            var body = fn.Body!;
            var e2 = body.Simplify();
            if (e2 != body)
            {
                ExpressionTool.CopyLocationInfo(body, e2);
                fn.Body = e2;
            }
        }
        foreach (var fn in AllFunctions)
        {
            fn.CheckReferences(visitor);
        }
    }

    /// <summary>Optimizes the functions declared in the query of a main module.</summary>
    /// <param name="topModule">The main module.</param>
    /// <exception cref="XPathException">A static error found while optimizing.</exception>
    internal void OptimizeGlobalFunctions(QueryModule topModule)
    {
        foreach (var fn in AllFunctions)
        {
            if (fn.StaticContext.TopLevelModule == topModule)
            {
                fn.Optimize();
            }
        }
    }

    /// <summary>The compiled function with a name and arity, or null.</summary>
    /// <param name="uri">The namespace.</param>
    /// <param name="localName">The local name.</param>
    /// <param name="arity">The arity.</param>
    public UserFunction? GetUserDefinedFunction(NamespaceUri uri, string localName, int arity) =>
        GetDeclarationByKey(new SymbolicName.F(new StructuredQName("", uri, localName), arity))?.UserFunction;

    /// <inheritdoc/>
    public IFunctionLibrary Copy()
    {
        var qfl = new XQueryFunctionLibrary(Configuration);
        qfl._functionsByNamespace = new Dictionary<NamespaceUri, Dictionary<string, List<XQueryFunction>>>(_functionsByNamespace.Count);
        foreach (var e in _functionsByNamespace)
        {
            qfl._functionsByNamespace[e.Key] = CopyLocalMap(e.Value);
        }
        return qfl;
    }

    /// <summary>Writes every function to an expression presenter.</summary>
    /// <param name="output">The presenter.</param>
    /// <exception cref="XPathException">The export fails.</exception>
    public void ExplainGlobalFunctions(ExpressionPresenter output)
    {
        foreach (var fn in AllFunctions)
        {
            fn.Explain(output);
        }
    }
}
