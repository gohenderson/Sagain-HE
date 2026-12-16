// Ported from net/sf/saxon/s9api/XsltCompiler.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using System.Xml;
using Saxon;
using Saxon.Expr.Parser;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Style;
using Saxon.Trans;
using Saxon.Trans.Packages;

namespace Sagain.Api;

/// <summary>
/// Compiles XSLT stylesheets and packages. Made by <see cref="Processor.NewXsltCompiler"/>;
/// its settings apply to every stylesheet it compiles. (Java <c>s9api.XsltCompiler</c>.)
/// </summary>
/// <remarks>
/// Saxon-HE has no schemas, so <c>useSchema</c> isn't ported. Tracing and just-in-time compilation aren't available
/// (ARCHITECTURE.md, "Differences"). Not ported: <c>useSchema</c>,
/// <c>clearRegisteredSchemas</c> and <c>getUsedSchema</c> (schemas), <c>setURIResolver</c> and
/// <c>getURIResolver</c> (JAXP; <see cref="ResourceResolver"/> and
/// <see cref="StylesheetModuleResolver"/> instead), <c>setErrorListener</c> and
/// <c>getErrorListener</c> (JAXP; <see cref="ErrorReporter"/> instead),
/// <c>setGenerateByteCode</c> and <c>isGenerateByteCode</c> (deprecated in the Java, where
/// they do nothing), <c>importXQueryEnvironment</c> (<c>saxon:import-query</c>, Saxon-PE), and
/// <c>getPackageLibrary</c>, which the port reads in line.
/// </remarks>
public class XsltCompiler
{
    private readonly Configuration _config;

    internal XsltCompiler(Processor processor)
    {
        Processor = processor;
        _config = processor.Implementation;
        UnderlyingCompilerInfo = new CompilerInfo(_config.DefaultXsltCompilerInfo)
        {
            TargetEdition = _config.EditionCode,
        };
    }

    /// <summary>The processor that made this compiler.</summary>
    public Processor Processor { get; }

    /// <summary>The compiler's settings, shared with the stylesheets it compiles.</summary>
    internal CompilerInfo UnderlyingCompilerInfo { get; }

    /// <summary>The compiler's settings: <see cref="UnderlyingCompilerInfo"/>.</summary>
#pragma warning disable CA1024 // A method, as in SaxonCS
    internal CompilerInfo GetUnderlyingCompilerInfo() => UnderlyingCompilerInfo;
#pragma warning restore CA1024

    /// <summary>
    /// The base URI of a stylesheet compiled from a <see cref="Stream"/>, <see cref="TextReader"/>
    /// or <see cref="XmlReader"/> that has none of its own, for resolving its <c>xsl:include</c>,
    /// <c>xsl:import</c> and the like; null for none.
    /// </summary>
    public Uri? BaseUri { get; set; }

    /// <summary>
    /// The default collation's URI, or null for the configuration's default. Setting it is
    /// <see cref="DeclareDefaultCollation"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">On set: the collation is unknown.</exception>
    public string? DefaultCollationName
    {
        get => DefaultCollation;
        set
        {
            if (value is null)
            {
                UnderlyingCompilerInfo.DefaultCollation = null;
            }
            else
            {
                DeclareDefaultCollation(value);
            }
        }
    }

    /// <summary>Resolves the URIs of <c>xsl:include</c>, <c>xsl:import</c> and
    /// <c>xsl:use-package</c>, and of compile-time <c>doc()</c> calls.</summary>
    internal IResourceResolver? ResourceResolver
    {
        get => UnderlyingCompilerInfo.ResourceResolver;
        set => UnderlyingCompilerInfo.ResourceResolver = value;
    }

    /// <summary>
    /// The resource resolver for stylesheet modules (<c>xsl:include</c>, <c>xsl:import</c>), as
    /// a <see cref="Api.ResourceResolver"/>: SaxonCS's shape of <see cref="ResourceResolver"/>.
    /// </summary>
    public ResourceResolver? StylesheetModuleResolver
    {
        get => ResourceResolverWrapper.Unwrap(ResourceResolver, Processor);
        set => ResourceResolver = ResourceResolverWrapper.Wrap(value);
    }

    /// <summary>Sets the value of a static stylesheet parameter.</summary>
    /// <param name="name">The parameter's name.</param>
    /// <param name="value">Its value.</param>
    public void SetParameter(QName name, XdmValue value)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        UnderlyingCompilerInfo.SetParameter(name.StructuredQName, value.UnderlyingValue.Materialize());
    }

    /// <summary>Clears the static parameters set with <see cref="SetParameter"/>.</summary>
    public void ClearParameters() => UnderlyingCompilerInfo.ClearParameters();

    /// <summary>Collects the compile-time errors and warnings in a list, in place of the
    /// error reporter.</summary>
    /// <param name="errorList">The list to add them to.</param>
    internal void SetErrorList(IList<IXmlProcessingError> errorList)
    {
        if (errorList is null)
        {
            throw new ArgumentNullException(nameof(errorList));
        }
        UnderlyingCompilerInfo.ErrorReporter = new ErrorListReporter(errorList);
    }

    /// <summary>Receives the compile-time errors and warnings.</summary>
    public ErrorReporter ErrorReporter
    {
        get => ErrorReporterWrapper.Unwrap(UnderlyingErrorReporter)!;
        set => UnderlyingErrorReporter = ErrorReporterWrapper.Wrap(value ?? throw new ArgumentNullException(nameof(value)))!;
    }

    /// <summary>The engine's error reporter that <see cref="ErrorReporter"/> sets.</summary>
    internal IErrorReporter UnderlyingErrorReporter
    {
        get => UnderlyingCompilerInfo.ErrorReporter;
        set => UnderlyingCompilerInfo.ErrorReporter = value;
    }

    /// <summary>Whether stylesheets are compiled schema-aware. Saxon-HE has no schemas, so a
    /// schema-aware stylesheet fails when it imports a schema.</summary>
    public bool SchemaAware
    {
        get => UnderlyingCompilerInfo.IsSchemaAware;
        set => UnderlyingCompilerInfo.IsSchemaAware = value;
    }

    /// <summary>Whether a compiled stylesheet may be moved, so its static base URI isn't
    /// kept.</summary>
    public bool Relocatable
    {
        get => UnderlyingCompilerInfo.IsRelocatable;
        set => UnderlyingCompilerInfo.IsRelocatable = value;
    }

    /// <summary>The Saxon edition the stylesheet is compiled for: EE, PE, HE, JS, JS2 or
    /// JS3.</summary>
    /// <exception cref="ArgumentException">The edition is unknown.</exception>
    public string TargetEdition
    {
        get => UnderlyingCompilerInfo.TargetEdition;
        set
        {
            switch (value)
            {
                case "EE":
                case "PE":
                case "HE":
                case "JS":
                case "JS2":
                case "JS3":
                    UnderlyingCompilerInfo.TargetEdition = value;
                    return;
                default:
                    throw new ArgumentException("Unknown Saxon edition " + value);
            }
        }
    }

    /// <summary>Makes a collation the default for the stylesheets compiled.</summary>
    /// <param name="uri">The collation URI.</param>
    /// <exception cref="InvalidOperationException">The collation is unknown.</exception>
    public void DeclareDefaultCollation(string uri)
    {
        IStringCollator? c;
        try
        {
            c = _config.GetCollation(uri);
        }
        catch (XPathException)
        {
            c = null;
        }
        if (c is null)
        {
            throw new InvalidOperationException("Unknown collation " + uri);
        }
        UnderlyingCompilerInfo.DefaultCollation = uri;
    }

    /// <summary>The default collation's URI, or null for the configuration's default.</summary>
    public string? DefaultCollation => UnderlyingCompilerInfo.DefaultCollation;

    /// <summary>The XSLT version the processor implements: "3.0" or "4.0".</summary>
    /// <exception cref="ArgumentException">The version is neither.</exception>
    public string XsltLanguageVersion
    {
        get => UnderlyingCompilerInfo.XsltVersion == 40 ? "4.0" : "3.0";
        set => UnderlyingCompilerInfo.XsltVersion = value switch
        {
            "3" or "3.0" => 30,
            "4" or "4.0" => 40,
            _ => throw new ArgumentException("Language version must be 3.0|4.0"),
        };
    }

    /// <summary>Whether <c>xsl:assert</c> is checked.</summary>
    public bool AssertionsEnabled
    {
        get => UnderlyingCompilerInfo.IsAssertionsEnabled;
        set => UnderlyingCompilerInfo.IsAssertionsEnabled = value;
    }

    /// <summary>Whether to compile quickly, with no optimization beyond just-in-time
    /// compilation of template rules.</summary>
    public bool FastCompilation
    {
        get => UnderlyingCompilerInfo.OptimizerOptions.Options == OptimizerOptions.Jit;
        set => UnderlyingCompilerInfo.OptimizerOptions =
            value ? new OptimizerOptions(OptimizerOptions.Jit) : _config.OptimizerOptions;
    }

    /// <summary>
    /// Whether stylesheets are compiled with trace code, so that a trace listener hears of
    /// their execution. Setting it to true also turns off the optimizations that reorganize the
    /// code most (common subexpressions, constant folding, inlining, loop lifting and extracting
    /// globals), as they make the trace harder to follow.
    /// </summary>
    public bool CompileWithTracing
    {
        get => UnderlyingCompilerInfo.IsCompileWithTracing;
        set
        {
            if (value)
            {
                UnderlyingCompilerInfo.CodeInjector = new Saxon.Trace.XsltTraceCodeInjector();
                UnderlyingCompilerInfo.OptimizerOptions = UnderlyingCompilerInfo.OptimizerOptions.Except(
                    new OptimizerOptions(OptimizerOptions.CommonSubexpressions | OptimizerOptions.ConstantFolding |
                                         OptimizerOptions.InlineFunctions | OptimizerOptions.InlineVariables |
                                         OptimizerOptions.LoopLifting | OptimizerOptions.ExtractGlobals));
            }
            else
            {
                UnderlyingCompilerInfo.CodeInjector = null;
            }
        }
    }


    /// <summary>Whether template rules are compiled when first used. Always false: it needs
    /// Saxon-EE.</summary>
    /// <exception cref="NotSupportedException">Set to true.</exception>
#pragma warning disable CA1822 // An instance member, as in the Java
    public bool JustInTimeCompilation
    {
        get => false;
        set
        {
            if (value)
            {
                throw new NotSupportedException("XSLT just-in-time compilation requires a Saxon-EE license");
            }
        }
    }
#pragma warning restore CA1822

    /// <summary>The default namespace for unprefixed element names, as if set by
    /// <c>xpath-default-namespace</c> on the outermost element.</summary>
    public string DefaultElementNamespace
    {
        get => UnderlyingCompilerInfo.DefaultElementNamespace.ToString();
        set => UnderlyingCompilerInfo.DefaultElementNamespace = NamespaceUri.Of(value);
    }

    /// <summary>How unprefixed element names in paths and patterns match.</summary>
    public UnprefixedElementMatchingPolicy UnprefixedElementMatchingPolicy
    {
        get => UnderlyingCompilerInfo.UnprefixedElementMatchingPolicy;
        set => UnderlyingCompilerInfo.UnprefixedElementMatchingPolicy = value;
    }

    /// <summary>Whether stylesheets are compiled for export. Saxon-HE can't export, so this
    /// only records the setting.</summary>
    public bool CompileForExport
    {
        get => UnderlyingCompilerInfo.IsCompileForExport;
        set => UnderlyingCompilerInfo.IsCompileForExport = value;
    }

    /// <summary>Compiles a library package.</summary>
    /// <param name="source">The package's source.</param>
    /// <returns>The compiled package.</returns>
    /// <exception cref="SaxonApiException">The package has static errors.</exception>
    public XsltPackage CompilePackage(Source source)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        try
        {
            // A source that is an already-built stylesheet tree is compiled with the compilation
            // that built it.
            Compilation? compilation = null;
            if (source is NodeSource { Node: Saxon.Tree.Linked.DocumentImpl doc } && doc.DocumentElement is StyleElement elem)
            {
                compilation = elem.Compilation;
            }
            compilation ??= new Compilation(_config, new CompilerInfo(UnderlyingCompilerInfo));
            compilation.IsLibraryPackage = true;
            var pack = new XsltPackage(this, compilation.CompilePackage(source).StylesheetPackage);
            var errors = compilation.ErrorCount;
            if (errors > 0)
            {
                var count = errors == 1 ? "one error" : errors + " errors";
                throw new SaxonApiException("Package compilation failed: " + count + " reported");
            }
            return pack;
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>Compiles a library package from a file.</summary>
    /// <param name="file">The package's file.</param>
    /// <returns>The compiled package.</returns>
    /// <exception cref="SaxonApiException">The package has static errors.</exception>
    public XsltPackage CompilePackage(FileInfo file) => CompilePackage(FileSource(file));

    /// <summary>Compiles a library package held as a document node.</summary>
    /// <param name="node">The package's document node.</param>
    /// <returns>The compiled package.</returns>
    /// <exception cref="SaxonApiException">The package has static errors.</exception>
    public XsltPackage CompilePackage(XdmNode node) => CompilePackage(NodeSourceOf(node));

    /// <summary>Loads an exported (SEF) package from a file or a remote location: one written
    /// by <c>XsltPackage.save</c>, or by the <c>-export</c> option of Saxon's command line. The
    /// package isn't imported to this compiler; to use it in later compilations, import it.</summary>
    /// <param name="location">The package's location.</param>
    /// <returns>The package.</returns>
    /// <exception cref="SaxonApiException">The package can't be read, isn't an exported
    /// package, or uses features this edition doesn't have.</exception>
    public XsltPackage LoadLibraryPackage(Uri location)
    {
        if (location is null)
        {
            throw new ArgumentNullException(nameof(location));
        }
        return LoadLibraryPackage(new StreamSource { SystemId = location.ToString() });
    }

    /// <summary>Loads an exported (SEF) package from a source.</summary>
    /// <param name="input">The package's source.</param>
    /// <returns>The package.</returns>
    /// <exception cref="SaxonApiException">The package can't be read, isn't an exported
    /// package, or uses features this edition doesn't have.</exception>
    public XsltPackage LoadLibraryPackage(Source input)
    {
        try
        {
            var loader = Processor.Implementation.MakePackageLoader();
            var pack = loader.LoadPackage(input);
            return new XsltPackage(this, pack);
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>Loads an exported (SEF) package and links it, to run as a complete stylesheet
    /// rather than as a library package.</summary>
    /// <param name="location">The package's location.</param>
    /// <returns>The executable stylesheet.</returns>
    /// <exception cref="SaxonApiException">The package can't be loaded or linked.</exception>
    public XsltExecutable LoadExecutablePackage(Uri location) => LoadLibraryPackage(location).Link();

    /// <summary>Loads an exported (SEF) package from a source and links it, to run as a
    /// complete stylesheet.</summary>
    /// <param name="source">The package's source.</param>
    /// <returns>The executable stylesheet.</returns>
    /// <exception cref="SaxonApiException">The package can't be loaded or linked.</exception>
    public XsltExecutable LoadExecutablePackage(Source source) => LoadLibraryPackage(source).Link();

    /// <summary>Makes a compiled package available to <c>xsl:use-package</c> in stylesheets
    /// this compiler compiles.</summary>
    /// <param name="thePackage">The package.</param>
    /// <exception cref="SaxonApiException">The package belongs to another processor.</exception>
    public void ImportPackage(XsltPackage thePackage)
    {
        if (thePackage is null)
        {
            throw new ArgumentNullException(nameof(thePackage));
        }
        if (thePackage.Processor != Processor)
        {
            throw new SaxonApiException("The imported package and the XsltCompiler must belong to the same Processor");
        }
        UnderlyingCompilerInfo.PackageLibrary.AddPackage(thePackage.UnderlyingPreparedPackage);
    }

    /// <summary>Makes a compiled package available to <c>xsl:use-package</c> under another
    /// name or version.</summary>
    /// <param name="thePackage">The package.</param>
    /// <param name="packageName">The name to use, or null for the package's own.</param>
    /// <param name="version">The version to use, or null for the package's own.</param>
    /// <exception cref="SaxonApiException">The package belongs to another processor, or the
    /// version is invalid.</exception>
    public void ImportPackage(XsltPackage thePackage, string? packageName, string? version)
    {
        if (thePackage is null)
        {
            throw new ArgumentNullException(nameof(thePackage));
        }
        try
        {
            if (thePackage.Processor != Processor)
            {
                throw new SaxonApiException("The imported package and the XsltCompiler must belong to the same Processor");
            }
            // The Java would put a null name in the library; the port's names can't be null.
            var name = packageName ?? thePackage.PackageName
                ?? throw new SaxonApiException("The package has no name, and none was supplied");
            var details = new PackageDetails(new VersionedPackageName(name, version ?? thePackage.Version))
            {
                LoadedPackage = thePackage.UnderlyingPreparedPackage,
            };
            UnderlyingCompilerInfo.PackageLibrary.AddPackage(details);
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>Finds a package in the compiler's package library, compiling it if need be.</summary>
    /// <param name="packageName">The package's name.</param>
    /// <param name="versionRange">The versions acceptable, such as "*" or "1.0-".</param>
    /// <returns>The package, or null if there is none.</returns>
    /// <exception cref="SaxonApiException">The range is invalid, or the package has errors.</exception>
    public XsltPackage? ObtainPackage(string packageName, string versionRange)
    {
        try
        {
            var pvr = new PackageVersionRanges(versionRange);
            var details = UnderlyingCompilerInfo.PackageLibrary.FindPackage(packageName, pvr);
            if (details is not null)
            {
                if (details.LoadedPackage is not null)
                {
                    return new XsltPackage(this, details.LoadedPackage);
                }
                if (details.SourceLocation is not null)
                {
                    var pack = CompilePackage(details.SourceLocation);
                    details.LoadedPackage = pack.UnderlyingPreparedPackage;
                    return pack;
                }
            }
            return null;
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>Finds a package in the compiler's package library by its short name.</summary>
    /// <param name="alias">The short name, from the package library's configuration.</param>
    /// <returns>The package.</returns>
    /// <exception cref="SaxonApiException">There is no such package, or it has errors.</exception>
    public XsltPackage ObtainPackageWithAlias(string alias)
    {
        var details = UnderlyingCompilerInfo.PackageLibrary.FindDetailsForAlias(alias)
            ?? throw new SaxonApiException("No package with alias " + alias + " found in package library");
        try
        {
            var pack = UnderlyingCompilerInfo.PackageLibrary.ObtainLoadedPackage(details, new List<VersionedPackageName>());
            return new XsltPackage(this, pack!);
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>
    /// Gets the stylesheet that a document names in an <c>xml-stylesheet</c> processing
    /// instruction (W3C "Associating Style Sheets with XML Documents") matching the criteria.
    /// When several match, the result is a stylesheet that imports them in turn.
    /// </summary>
    /// <remarks>
    /// The stylesheet's URI is resolved against the document's base URI, through this
    /// compiler's <see cref="ResourceResolver"/>. A <see cref="StreamSource"/> is read only as
    /// far as the document element, so it can't be used again.
    /// </remarks>
    /// <param name="source">The document; for an <see cref="XdmNode"/>, use <see cref="XdmNode.AsSource"/>.</param>
    /// <param name="media">The media to match, or null. Saxon doesn't implement CSS 3 media
    /// queries: by default the media is ignored (<see cref="Configuration.MediaQueryEvaluator"/>).</param>
    /// <param name="title">The title to match, or null for the preferred stylesheets.</param>
    /// <param name="charset">The charset to match, or null.</param>
    /// <returns>A source to pass to <see cref="Compile(Source)"/>.</returns>
    /// <exception cref="SaxonApiException">No matching processing instruction is found, or the
    /// document can't be read.</exception>
    public Source GetAssociatedStylesheet(Source source, string? media, string? title, string? charset)
    {
        try
        {
            return Saxon.Style.StylesheetModule.GetAssociatedStylesheet(_config, UnderlyingCompilerInfo.ResourceResolver,
                                                                  source, media, title, charset);
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>Compiles a stylesheet.</summary>
    /// <param name="source">The stylesheet's source.</param>
    /// <returns>The compiled stylesheet.</returns>
    /// <exception cref="SaxonApiException">The stylesheet has static errors.</exception>
    public XsltExecutable Compile(Source source)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        try
        {
            var ci2 = new CompilerInfo(UnderlyingCompilerInfo);
            var pss = Compilation.CompileSingletonPackage(_config, ci2, source);
            return new XsltExecutable(Processor, pss, UnderlyingCompilerInfo.XsltVersion);
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>Compiles a stylesheet from a file.</summary>
    /// <param name="file">The stylesheet's file.</param>
    /// <returns>The compiled stylesheet.</returns>
    /// <exception cref="SaxonApiException">The stylesheet has static errors.</exception>
    public XsltExecutable Compile(FileInfo file) => Compile(FileSource(file));

    /// <summary>Compiles a stylesheet held as a document node.</summary>
    /// <param name="node">The stylesheet's document node.</param>
    /// <returns>The compiled stylesheet.</returns>
    /// <exception cref="SaxonApiException">The stylesheet has static errors.</exception>
    public XsltExecutable Compile(XdmNode node) => Compile(NodeSourceOf(node));

    /// <summary>Compiles a stylesheet read from a stream. Its base URI is <see cref="BaseUri"/>.</summary>
    /// <param name="input">The stylesheet, as lexical XML. The caller closes it.</param>
    /// <exception cref="SaxonApiException">The stylesheet has static errors.</exception>
    public XsltExecutable Compile(Stream input) => Compile(input, BaseUri);

    /// <summary>Compiles a stylesheet read from a stream.</summary>
    /// <param name="input">The stylesheet, as lexical XML. The caller closes it.</param>
    /// <param name="baseUri">The stylesheet's base URI, or null for none.</param>
    /// <exception cref="SaxonApiException">The stylesheet has static errors.</exception>
    public XsltExecutable Compile(Stream input, Uri? baseUri) =>
        Compile(new StreamSource(input ?? throw new ArgumentNullException(nameof(input)), baseUri?.ToString()));

    /// <summary>Compiles a stylesheet read from a reader. Its base URI is <see cref="BaseUri"/>.</summary>
    /// <param name="input">The stylesheet, as lexical XML. The caller closes it.</param>
    /// <exception cref="SaxonApiException">The stylesheet has static errors.</exception>
    public XsltExecutable Compile(TextReader input) =>
        Compile(new StreamSource(input ?? throw new ArgumentNullException(nameof(input)), BaseUri?.ToString()));

    /// <summary>Compiles the stylesheet an absolute URI names; the URI is its base URI.</summary>
    /// <param name="uri">The URI. Only <c>file:</c> URIs are read (SECURITY.md).</param>
    /// <exception cref="ArgumentException">The URI is relative.</exception>
    /// <exception cref="SaxonApiException">The stylesheet can't be read, or has static errors.</exception>
    public XsltExecutable Compile(Uri uri) => Compile(UriSource(uri));

    /// <summary>
    /// Compiles a stylesheet that an <see cref="XmlReader"/> parses, with its own settings. Its
    /// base URI is the reader's, or <see cref="BaseUri"/> if the reader has none.
    /// </summary>
    /// <param name="reader">The reader. The caller closes it.</param>
    /// <exception cref="SaxonApiException">The stylesheet has static errors.</exception>
    public XsltExecutable Compile(XmlReader reader) => Compile(new XmlReaderSource(reader, BaseUri));

    /// <summary>
    /// Compiles the stylesheet that a document names in an <c>xml-stylesheet</c> processing
    /// instruction (<see cref="GetAssociatedStylesheet"/>).
    /// </summary>
    /// <param name="uri">The document's absolute URI.</param>
    /// <param name="media">The media to match, or null.</param>
    /// <exception cref="SaxonApiException">No matching processing instruction is found, the
    /// document or stylesheet can't be read, or the stylesheet has static errors.</exception>
    public XsltExecutable CompileAssociatedStylesheet(Uri uri, string? media) =>
        CompileAndClose(GetAssociatedStylesheet(UriSource(uri), media, null, null));

    /// <summary>
    /// Compiles the stylesheet that a document names in an <c>xml-stylesheet</c> processing
    /// instruction (<see cref="GetAssociatedStylesheet"/>), whatever its media.
    /// </summary>
    /// <param name="source">The document node.</param>
    /// <exception cref="SaxonApiException">No matching processing instruction is found, the
    /// stylesheet can't be read, or it has static errors.</exception>
    public XsltExecutable CompileAssociatedStylesheet(XdmNode source) =>
        CompileAndClose(GetAssociatedStylesheet(NodeSourceOf(source), null, null, null));

    // The resolver opened the stylesheet's file, and the port's parser doesn't close a source's
    // stream (the Java's SAX parser closes it), as in the command line's Transform
    private XsltExecutable CompileAndClose(Source style)
    {
        try
        {
            return Compile(style);
        }
        finally
        {
            (style as StreamSource)?.Stream?.Dispose();
        }
    }

    /// <summary>Compiles a library package read from a stream. Its base URI is <see cref="BaseUri"/>.</summary>
    /// <param name="input">The package, as lexical XML. The caller closes it.</param>
    /// <exception cref="SaxonApiException">The package has static errors.</exception>
    public XsltPackage CompilePackage(Stream input) => CompilePackage(input, BaseUri);

    /// <summary>Compiles a library package read from a stream.</summary>
    /// <param name="input">The package, as lexical XML. The caller closes it.</param>
    /// <param name="baseUri">The package's base URI, or null for none.</param>
    /// <exception cref="SaxonApiException">The package has static errors.</exception>
    public XsltPackage CompilePackage(Stream input, Uri? baseUri) =>
        CompilePackage(new StreamSource(input ?? throw new ArgumentNullException(nameof(input)), baseUri?.ToString()));

    private static StreamSource UriSource(Uri uri)
    {
        if (uri is null)
        {
            throw new ArgumentNullException(nameof(uri));
        }
        if (!uri.IsAbsoluteUri)
        {
            throw new ArgumentException("Supplied URI must be absolute", nameof(uri));
        }
        return new StreamSource((Stream?)null, uri.AbsoluteUri);
    }

    private static StreamSource FileSource(FileInfo file)
    {
        if (file is null)
        {
            throw new ArgumentNullException(nameof(file));
        }
        return new StreamSource((Stream?)null, new Uri(file.FullName).AbsoluteUri);
    }

    private static NodeSource NodeSourceOf(XdmNode node)
    {
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        return new NodeSource(node.UnderlyingNode);
    }
}
