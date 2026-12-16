// Ported from net/sf/saxon/trans/CompilerInfo.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr.Instruct;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Om;

namespace Sagain.Trans;

/// <summary>
/// The options for compiling a stylesheet: the error reporter, resource resolver, static
/// parameters, XSLT version and so on. (Java <c>CompilerInfo</c>.)
/// </summary>
/// <remarks>
/// Not ported: the deprecated JAXP <c>URIResolver</c>, <c>OutputURIResolver</c> and
/// <c>ErrorListener</c> (<c>setURIResolver</c>, <c>getURIResolver</c>,
/// <c>setOutputURIResolver</c>, <c>getOutputURIResolver</c>, <c>setErrorListener</c>,
/// <c>getErrorListener</c>), superseded by <see cref="ResourceResolver"/>,
/// <see cref="ErrorReporter"/> and the controller's result document resolver; XQuery libraries
/// for <c>saxon:import-query</c> (<c>setXQueryLibraries</c>, <c>getQueryLibraries</c>), a
/// Saxon-PE extension; pre-loaded schemas (<c>preLoadSchema</c>, <c>getPreLoadedSchema</c>,
/// <c>getPreLoadedSchemata</c>), which need Saxon-EE; and <c>importStubFunctionLibrary</c>, which
/// Saxon-HE's configuration can't do. Just-in-time compilation is Saxon-EE's, so it is off.
/// </remarks>
internal class CompilerInfo
{
    /// <summary>Options for a configuration, with its error reporter.</summary>
    public CompilerInfo(Configuration config)
    {
        Configuration = config;
        ErrorReporter = config.MakeErrorReporter();
        PackageLibrary = new Packages.PackageLibrary(this);
        OptimizerOptions = config.OptimizerOptions;
    }

    /// <summary>A copy of other options.</summary>
    public CompilerInfo(CompilerInfo info)
    {
        Configuration = info.Configuration;
        ErrorReporter = info.ErrorReporter;
        PackageLibrary = info.PackageLibrary;
        CopyFrom(info);
    }

    /// <summary>Copies other options into these.</summary>
    public void CopyFrom(CompilerInfo info)
    {
        Configuration = info.Configuration;
        ResourceResolver = info.ResourceResolver;
        ErrorReporter = info.ErrorReporter;
        CodeInjector = info.CodeInjector;
        RecoveryPolicy = info.RecoveryPolicy;
        IsSchemaAware = info.IsSchemaAware;
        DefaultInitialMode = info.DefaultInitialMode;
        DefaultInitialTemplate = info.DefaultInitialTemplate;
        Parameters = new GlobalParameterSet(info.Parameters);
        DefaultCollation = info.DefaultCollation;
        IsAssertionsEnabled = info.IsAssertionsEnabled;
        TargetEdition = info.TargetEdition;
        PackageLibrary = new Packages.PackageLibrary(info.PackageLibrary);
        IsRelocatable = info.IsRelocatable;
        DefaultElementNamespace = info.DefaultElementNamespace;
        UnprefixedElementMatchingPolicy = info.UnprefixedElementMatchingPolicy;
        XsltVersion = info.XsltVersion;
        StubFunctionLibrary = info.StubFunctionLibrary;
        IsCompileForExport = info.IsCompileForExport;
        OptimizerOptions = info.OptimizerOptions;
        IsXslEvaluateDisabled = info.IsXslEvaluateDisabled;
    }

    /// <summary>
    /// Whether <c>xsl:evaluate</c> is unavailable in the stylesheets compiled, as well as when
    /// the configuration disables it. New in the port: <c>fn:transform</c> sets it for the
    /// requested property <c>supports-dynamic-evaluation</c> = false, where the Java disables
    /// <c>xsl:evaluate</c> in the caller's whole configuration (SAXON-BUGS.md).
    /// </summary>
    public bool IsXslEvaluateDisabled { get; set; }

    /// <summary>The optimizations to make: the configuration's unless set.</summary>
    public Expr.Parser.OptimizerOptions OptimizerOptions { get; set; } = null!;

    /// <summary>The packages that <c>xsl:use-package</c> can find.</summary>
    public Packages.PackageLibrary PackageLibrary { get; set; }

    /// <summary>The configuration.</summary>
    public Configuration Configuration { get; private set; }

    /// <summary>
    /// Whether templates and functions are compiled only when first used: a Saxon-EE
    /// optimization, so always false.
    /// </summary>
    public static bool IsJustInTimeCompilation => false;

    /// <summary>
    /// Resolves the URIs of <c>xsl:include</c>, <c>xsl:import</c> and the like; null for the
    /// configuration's.
    /// </summary>
    public IResourceResolver? ResourceResolver { get; set; }

    /// <summary>Receives the compiler's errors and warnings.</summary>
    public IErrorReporter ErrorReporter { get; set; }

    /// <summary>What to do with recoverable errors; recover with warnings by default.</summary>
    public RecoveryPolicy RecoveryPolicy { get; set; } = RecoveryPolicy.RecoverWithWarnings;

    /// <summary>Whether the stylesheet is compiled with schema awareness.</summary>
    public bool IsSchemaAware { get; set; }

    /// <summary>The default initial mode, or null.</summary>
    public StructuredQName? DefaultInitialMode { get; set; }

    /// <summary>The default initial named template, or null.</summary>
    public StructuredQName? DefaultInitialTemplate { get; set; }

    /// <summary>The values of static parameters.</summary>
    public GlobalParameterSet Parameters { get; private set; } = new();

    /// <summary>Sets the value of a static parameter.</summary>
    public void SetParameter(StructuredQName name, IGroundedValue seq) => Parameters.Put(name, seq);

    /// <summary>Removes the values of all static parameters.</summary>
    public void ClearParameters() => Parameters.Clear();

    /// <summary>The Saxon edition to compile for: "HE" by default.</summary>
    public string TargetEdition { get; set; } = "HE";

    /// <summary>Whether the compiled stylesheet may be moved, keeping relative URIs relative.</summary>
    public bool IsRelocatable { get; set; }

    /// <summary>Whether <c>xsl:assert</c> is enabled.</summary>
    public bool IsAssertionsEnabled { get; set; }

    /// <summary>The default collation URI, or null for the configuration's.</summary>
    public string? DefaultCollation { get; set; }

    /// <summary>What adds tracing code to the compiled stylesheet, or null for none.</summary>
    public Expr.Parser.ICodeInjector? CodeInjector { get; set; }

    /// <summary>Whether tracing code is compiled in: whether there is a code injector.</summary>
    public bool IsCompileWithTracing => CodeInjector is not null;

    /// <summary>Whether the stylesheet is compiled for export.</summary>
    public bool IsCompileForExport { get; set; }

    /// <summary>The XSLT version: 30 for 3.0 (the default), 40 for 4.0.</summary>
    public int XsltVersion { get; set; } = 30;

    /// <summary>The default namespace for unprefixed element and type names in XPath expressions.</summary>
    public NamespaceUri DefaultElementNamespace { get; set; } = NamespaceUri.Null;

    /// <summary>How unprefixed element names in path expressions and patterns are matched.</summary>
    public UnprefixedElementMatchingPolicy UnprefixedElementMatchingPolicy { get; set; } =
        UnprefixedElementMatchingPolicy.DefaultNamespace;

    /// <summary>A library of functions known to the compiler but not yet compiled, or null.</summary>
    public IFunctionLibrary? StubFunctionLibrary { get; set; }
}
