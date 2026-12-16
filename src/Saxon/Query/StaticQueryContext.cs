// Ported from net/sf/saxon/query/StaticQueryContext.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Sxpath;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Query;

/// <summary>
/// The static context a user sets up for compiling queries: the base URI, predeclared
/// namespaces, external variables and so on. <see cref="CompileQuery(string)"/> compiles a
/// query.
/// </summary>
/// <remarks>
/// <para>
/// The Java copies a configuration's default static query context; here a new context
/// starts with those defaults (the configuration has no default context to change).
/// </para>
/// <para>
/// Not ported: schema-awareness, streaming (<c>setStreaming</c>, <c>isStreaming</c>) and XQuery
/// Update (<c>isUpdating</c>), which need Saxon-EE; separately compiled libraries
/// (<c>compileLibrary</c>, <c>getCompiledLibrary</c>, <c>getCompiledLibraries</c>: Saxon-EE);
/// tracing (code injectors); the error listener (<c>setErrorListener</c>,
/// <c>getErrorListener</c>); reporting warnings to the error reporter (they go to
/// <see cref="WarningHandler"/>); the name pool (<c>getNamePool</c>); preloaded schemas
/// (<c>preLoadSchema</c>, <c>getPreLoadedSchema</c>); and <c>getExtensionFunctionLibrary</c>
/// (Java extension functions).
/// </para>
/// </remarks>
internal class StaticQueryContext
{
    private HashSet<GlobalVariable>? _userDeclaredVariables;

    /// <summary>A context with the defaults.</summary>
    /// <param name="config">The configuration.</param>
    public StaticQueryContext(Configuration config)
    {
        Configuration = config ?? throw new ArgumentNullException(nameof(config));
        _userDeclaredVariables = [];
        OptimizerOptions = config.OptimizerOptions;
        ClearNamespaces();
    }

    /// <summary>A copy of another context.</summary>
    /// <param name="c">The context to copy.</param>
    public StaticQueryContext(StaticQueryContext c)
    {
        if (c is null)
        {
            throw new ArgumentNullException(nameof(c));
        }
        Configuration = c.Configuration;
        OptimizerOptions = c.OptimizerOptions;
        CopyFrom(c);
    }

    /// <summary>Copies the settings of another context.</summary>
    /// <param name="c">The context to copy.</param>
    public void CopyFrom(StaticQueryContext c)
    {
        if (c is null)
        {
            throw new ArgumentNullException(nameof(c));
        }
        Configuration = c.Configuration;
        BaseUri = c.BaseUri;
        ModuleUriResolver = c.ModuleUriResolver;
        PredeclaredNamespaces = c.PredeclaredNamespaces;
        if (c._userDeclaredVariables is not null)
        {
            _userDeclaredVariables = new HashSet<GlobalVariable>(c._userDeclaredVariables);
        }
        IsInheritNamespaces = c.IsInheritNamespaces;
        IsPreserveNamespaces = c.IsPreserveNamespaces;
        ConstructionMode = c.ConstructionMode;
        CodeInjector = c.CodeInjector;
        DefaultElementNamespace = c.DefaultElementNamespace;
        DefaultFunctionNamespace = c.DefaultFunctionNamespace;
        RequiredContextValueType = c.RequiredContextValueType;
        IsPreserveBoundarySpace = c.IsPreserveBoundarySpace;
        IsEmptyLeast = c.IsEmptyLeast;
        WarningHandler = c.WarningHandler;
        ErrorReporter = c.ErrorReporter;
        OptimizerOptions = c.OptimizerOptions;
        UnprefixedElementMatchingPolicy = c.UnprefixedElementMatchingPolicy;
    }

    /// <summary>Resets the context to the initial state (with no predeclared namespaces, unlike a new context).</summary>
    public void Reset()
    {
        PredeclaredNamespaces = NamespaceMap.Empty;
        ErrorReporter = null;
        ConstructionMode = Validation.Strip;
        IsPreserveBoundarySpace = false;
        IsEmptyLeast = true;
        RequiredContextValueType = SequenceType.SingleItem;
        DefaultFunctionNamespace = NamespaceUri.Fn;
        DefaultElementNamespace = NamespaceUri.Null;
        ModuleUriResolver = null;
        DefaultCollationName = Configuration.DefaultCollationName;
        ClearNamespaces();
        OptimizerOptions = Configuration.OptimizerOptions;
        UnprefixedElementMatchingPolicy = UnprefixedElementMatchingPolicy.DefaultNamespace;
    }

    /// <summary>The configuration.</summary>
    public Configuration Configuration { get; private set; }

    /// <summary>Makes the executable a query is compiled into.</summary>
    public Executable MakeExecutable() =>
        new(Configuration) { IsSchemaAware = IsSchemaAware, HostLanguage = HostLanguage.XQUERY };

    /// <summary>Whether queries are schema-aware (never, in Saxon-HE).</summary>
    public static bool IsSchemaAware => false;

    /// <summary>The static base URI of the query, and its location for messages.</summary>
    public string? BaseUri { get; set; }

    /// <summary>
    /// The resolver that finds the library modules an <c>import module</c> declaration names, or
    /// null for the configuration's standard resolver. It's also used when it gives null.
    /// </summary>
    public Lib.IModuleUriResolver? ModuleUriResolver { get; set; }

    /// <summary>The system identifier of the query: its base URI.</summary>
    public string? SystemId => BaseUri;

    /// <summary>The XQuery version: 31 (3.1, which also accepts 1.0 and 3.0), or 40 (Saxon-PE).</summary>
    public int LanguageVersion { get; private set; } = 31;

    /// <summary>Sets the XQuery version.</summary>
    /// <param name="version">10, 30 or 31 (all of which mean 3.1), or 40.</param>
    /// <exception cref="ArgumentException">Another version.</exception>
    /// <exception cref="LicenseException">4.0, which needs Saxon-PE.</exception>
    public void SetLanguageVersion(int version)
    {
        if (version is 10 or 30 or 31)
        {
            LanguageVersion = 31;
        }
        else if (version == 40)
        {
            Configuration.CheckLicensedFeature(Configuration.LicenseFeature.ProfessionalEdition, "XQuery 4.0", -1);
            LanguageVersion = 40;
        }
        else
        {
            throw new ArgumentException("languageVersion = " + version, nameof(version));
        }
    }

    /// <summary>Whether queries are compiled with trace code: whether the code injector is a
    /// <see cref="TraceCodeInjector"/>.</summary>
    public bool IsCompileWithTracing => CodeInjector is TraceCodeInjector;

    /// <summary>Sets whether queries are compiled with trace code (an <see cref="XQueryTraceCodeInjector"/>).</summary>
    /// <param name="trace">Whether to.</param>
    public void SetCompileWithTracing(bool trace) => CodeInjector = trace ? new XQueryTraceCodeInjector() : null;

    /// <summary>What adds tracing code to queries, or null for none.</summary>
    public ICodeInjector? CodeInjector { get; set; }

    /// <summary>Whether XQuery Update is enabled (never: it needs Saxon-EE).</summary>
    public static bool IsUpdatingEnabled => false;

    /// <summary>Whether namespaces are inherited by copied elements.</summary>
    public bool IsInheritNamespaces { get; set; } = true;

    /// <summary>Whether namespaces are kept on copied elements.</summary>
    public bool IsPreserveNamespaces { get; set; } = true;

    /// <summary>The construction mode, <see cref="Validation.Preserve"/> or <see cref="Validation.Strip"/>.</summary>
    public int ConstructionMode { get; set; } = Validation.Preserve;

    /// <summary>The location of the module, for messages; null to use the base URI.</summary>
    public ILocation? ModuleLocation { get; set; }

    /// <summary>The optimizer options.</summary>
    public OptimizerOptions OptimizerOptions { get; set; }

    /// <summary>Where warnings go (by default, the standard error stream).</summary>
    public WarningHandler WarningHandler { get; set; } = (message, code, locator) =>
        Console.Error.WriteLine("Warning" + (locator is null || locator.LineNumber < 0 ? "" : " on line " + locator.LineNumber) + ": " + message);

    /// <summary>Compiles a query.</summary>
    /// <param name="query">The text of the query.</param>
    /// <returns>The compiled query.</returns>
    /// <exception cref="XPathException">A static error in the query.</exception>
    public XQueryExpression CompileQuery(string query)
    {
        var mainModule = new QueryModule(this);
        var qp = new XQueryParser(mainModule);
        if (CodeInjector is not null)
        {
            qp.CodeInjector = CodeInjector;
        }
        else if (Configuration.IsCompileWithTracing)
        {
            qp.CodeInjector = new TraceCodeInjector();
        }
        return qp.MakeXQueryExpression(query ?? throw new ArgumentNullException(nameof(query)), mainModule, Configuration);
    }

    /// <summary>Compiles a query read from characters.</summary>
    /// <param name="source">The text of the query.</param>
    /// <returns>The compiled query.</returns>
    /// <exception cref="XPathException">A static error in the query.</exception>
    public XQueryExpression CompileQuery(TextReader source) =>
        CompileQuery((source ?? throw new ArgumentNullException(nameof(source))).ReadToEnd());

    /// <summary>Compiles a query read from bytes, decoded as its encoding declaration says, or
    /// with the given encoding.</summary>
    /// <param name="source">The bytes of the query.</param>
    /// <param name="encoding">The encoding, or null to use the declaration (or UTF-8).</param>
    /// <returns>The compiled query.</returns>
    /// <exception cref="XPathException">A static error in the query, or it can't be decoded.</exception>
    public XQueryExpression CompileQuery(Stream source, string? encoding) =>
        CompileQuery(QueryReader.ReadInputStream(source, encoding, Configuration.ValidCharacterChecker));

    /// <summary>
    /// Where static errors are reported, as well as being thrown. Null (the default) reports
    /// them nowhere; the Java's default is the configuration's error reporter, writing to the
    /// standard error stream. Warnings go to <see cref="WarningHandler"/>.
    /// </summary>
    public IErrorReporter? ErrorReporter { get; set; }

    /// <summary>Declares a namespace prefix for the queries compiled, as if declared in the prolog.</summary>
    /// <param name="prefix">The prefix, or "" for the default element namespace.</param>
    /// <param name="uri">The namespace; the empty namespace undeclares the prefix.</param>
    /// <exception cref="ArgumentException">A misdeclaration of the xml or xmlns namespace.</exception>
    public void DeclareNamespace(string prefix, NamespaceUri uri)
    {
        if (prefix is null)
        {
            throw new ArgumentNullException(nameof(prefix), "Null prefix supplied to declareNamespace()");
        }
        if (uri is null)
        {
            throw new ArgumentNullException(nameof(uri), "Null namespace URI supplied to declareNamespace()");
        }
        if ((prefix == "xml") != (uri == NamespaceUri.Xml))
        {
            throw new ArgumentException("Misdeclaration of XML namespace", nameof(prefix));
        }
        if (prefix == "xmlns" || uri == NamespaceUri.Xmlns)
        {
            throw new ArgumentException("Misdeclaration of xmlns namespace", nameof(prefix));
        }
        if (prefix.Length == 0)
        {
            DefaultElementNamespace = uri;
        }
        PredeclaredNamespaces = uri.IsEmpty ? PredeclaredNamespaces.Remove(prefix) : PredeclaredNamespaces.Put(prefix, uri);
    }

    /// <summary>Resets the predeclared namespaces to XQuery's standard ones (xml, xs, xsi, fn, local, saxon and so on).</summary>
    public void ClearNamespaces() => PredeclaredNamespaces = NamespaceMap.StandardQueryNamespaces;

    /// <summary>The predeclared namespaces.</summary>
    protected internal NamespaceMap PredeclaredNamespaces { get; private set; } = NamespaceMap.StandardQueryNamespaces;

    /// <summary>The predeclared prefixes.</summary>
    public IEnumerable<string> DeclaredPrefixes => PredeclaredNamespaces.Prefixes();

    /// <summary>The namespace predeclared for a prefix, or null.</summary>
    /// <param name="prefix">The prefix.</param>
    public NamespaceUri? GetNamespaceForPrefix(string prefix) => PredeclaredNamespaces.GetNamespaceUri(prefix);

    /// <summary>The default function namespace.</summary>
    public NamespaceUri DefaultFunctionNamespace { get; set; } = NamespaceUri.Fn;

    /// <summary>The default element namespace.</summary>
    public NamespaceUri DefaultElementNamespace { get; private set; } = NamespaceUri.Null;

    /// <summary>Sets the default element namespace, declaring it for the prefix "".</summary>
    /// <param name="uri">The namespace.</param>
    public void SetDefaultElementNamespace(NamespaceUri uri)
    {
        DefaultElementNamespace = uri ?? throw new ArgumentNullException(nameof(uri));
        DeclareNamespace("", uri);
    }

    /// <summary>How unprefixed element names in paths match.</summary>
    public UnprefixedElementMatchingPolicy UnprefixedElementMatchingPolicy { get; set; } = UnprefixedElementMatchingPolicy.DefaultNamespace;

    /// <summary>
    /// Declares a global variable for the queries compiled, as if declared in the prolog: an
    /// external one, or one with a value.
    /// </summary>
    /// <param name="qName">The variable's name.</param>
    /// <param name="type">Its type.</param>
    /// <param name="value">Its value, or null for an external variable with no default.</param>
    /// <param name="external">Whether it's external.</param>
    /// <exception cref="XPathException">The value doesn't match the type.</exception>
    public void DeclareGlobalVariable(StructuredQName qName, SequenceType type, IGroundedValue? value, bool external)
    {
        if (type is null)
        {
            throw new ArgumentNullException(nameof(type));
        }
        if (value is null && !external)
        {
            throw new ArgumentNullException(nameof(value), "No initial value for declared variable");
        }
        if (value is not null && !type.Matches(value))
        {
            throw new XPathException("Value of declared variable does not match its type");
        }
        var variable = external ? new GlobalParam() : new GlobalVariable();
        variable.VariableQName = qName;
        variable.RequiredType = type;
        if (value is not null)
        {
            variable.Body = Literal.MakeLiteral(value.Materialize());
        }
        (_userDeclaredVariables ??= []).Add(variable);
    }

    /// <summary>The global variables declared with <see cref="DeclareGlobalVariable"/>.</summary>
    public IEnumerable<GlobalVariable> DeclaredGlobalVariables =>
        _userDeclaredVariables is null ? [] : _userDeclaredVariables;

    /// <summary>Forgets the global variables declared.</summary>
    public void ClearDeclaredGlobalVariables() => _userDeclaredVariables = null;

    /// <summary>Sets the default collation.</summary>
    /// <param name="name">The collation URI.</param>
    /// <exception cref="InvalidOperationException">The collation isn't known.</exception>
    public void DeclareDefaultCollation(string name)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        IStringCollator? c;
        try
        {
            c = Configuration.GetCollation(name);
        }
        catch (XPathException)
        {
            c = null;
        }
        if (c is null)
        {
            throw new InvalidOperationException("Unknown collation " + name);
        }
        DefaultCollationName = name;
    }

    /// <summary>The default collation's URI, or null for the configuration's default.</summary>
    public string? DefaultCollationName { get; private set; }

    /// <summary>Sets the required type of the context item.</summary>
    /// <param name="type">The type.</param>
    public void SetRequiredContextItemType(IItemType type) => RequiredContextValueType = SequenceType.MakeSequenceType(type, StaticProperty.ExactlyOne);

    /// <summary>The required type of the context value.</summary>
    public SequenceType RequiredContextValueType { get; set; } = SequenceType.SingleItem;

    /// <summary>The required type of the context item.</summary>
    public IItemType RequiredContextItemType => RequiredContextValueType.PrimaryType;

    /// <summary>Whether boundary whitespace is kept in element constructors.</summary>
    public bool IsPreserveBoundarySpace { get; set; }

    /// <summary>Whether empty sequences sort first by default.</summary>
    public bool IsEmptyLeast { get; set; } = true;
}
