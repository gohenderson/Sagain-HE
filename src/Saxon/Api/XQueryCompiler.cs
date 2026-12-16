// Ported from net/sf/saxon/s9api/XQueryCompiler.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Query;
using Sagain.Trans;

namespace Sagain.Api;

/// <summary>
/// Compiles queries. Made by <see cref="Processor.NewXQueryCompiler"/>; its settings apply to
/// every query it compiles. (Java <c>s9api.XQueryCompiler</c>.)
/// </summary>
/// <remarks>
/// Saxon-HE has no schemas, streaming, XQuery Update or separately compiled libraries, so
/// those settings can't be turned on; tracing isn't ported (ARCHITECTURE.md, "Differences").
/// Not ported: <c>useSchema</c> (schemas), and <c>setErrorListener</c> and
/// <c>getErrorListener</c> (JAXP; <see cref="ErrorReporter"/> instead).
/// </remarks>
public class XQueryCompiler
{
    private XdmItemType? _requiredContextItemType;
    private int _languageVersion;
    private IErrorReporter _errorReporter;

    internal XQueryCompiler(Processor processor)
    {
        Processor = processor;
        UnderlyingStaticContext = processor.Implementation.NewStaticQueryContext();
        _errorReporter = processor.Implementation.MakeErrorReporter();
        UnderlyingStaticContext.ErrorReporter = _errorReporter;
    }

    /// <summary>The processor that made this compiler.</summary>
    public Processor Processor { get; }

    /// <summary>The static context the queries are compiled with.</summary>
    internal StaticQueryContext UnderlyingStaticContext { get; }

    /// <summary>The static base URI of the queries, or null.</summary>
    /// <exception cref="ArgumentException">The URI isn't absolute.</exception>
    public Uri? BaseUri
    {
        get
        {
            var b = UnderlyingStaticContext.BaseUri;
            if (b is null)
            {
                return null;
            }
            return Uri.TryCreate(b, UriKind.RelativeOrAbsolute, out var u)
                ? u
                : throw new InvalidOperationException("Invalid base URI for query: " + b);
        }
        set
        {
            if (value is null)
            {
                UnderlyingStaticContext.BaseUri = null;
            }
            else
            {
                if (!value.IsAbsoluteUri)
                {
                    throw new ArgumentException("Base URI must be an absolute URI: " + value);
                }
                UnderlyingStaticContext.BaseUri = value.AbsoluteUri;
            }
        }
    }

    /// <summary>Receives the static errors and warnings.</summary>
    public ErrorReporter ErrorReporter
    {
        get => ErrorReporterWrapper.Unwrap(UnderlyingErrorReporter)!;
        set => UnderlyingErrorReporter = ErrorReporterWrapper.Wrap(value ?? throw new ArgumentNullException(nameof(value)))!;
    }

    /// <summary>The engine's error reporter that <see cref="ErrorReporter"/> sets.</summary>
    internal IErrorReporter UnderlyingErrorReporter
    {
        get => _errorReporter;
        set
        {
            _errorReporter = value ?? throw new ArgumentNullException(nameof(value));
            UnderlyingStaticContext.ErrorReporter = value;
            UnderlyingStaticContext.WarningHandler = (message, code, location) =>
            {
                var incident = code is null ? new XmlProcessingIncident(message) : new XmlProcessingIncident(message, code);
                incident.Location = location ?? Loc.None;
                incident.HostLanguage = HostLanguage.XQUERY;
                value.Report(incident.AsWarning());
            };
        }
    }

    /// <summary>Collects the static errors and warnings in a list, in place of the error
    /// reporter.</summary>
    /// <param name="errorList">The list to add them to.</param>
    internal void SetErrorList(IList<IXmlProcessingError> errorList)
    {
        if (errorList is null)
        {
            throw new ArgumentNullException(nameof(errorList));
        }
        UnderlyingErrorReporter = new ErrorListReporter(errorList);
    }

    /// <summary>Whether queries are compiled with trace code, so that a trace listener hears of
    /// their execution.</summary>
    public bool CompileWithTracing
    {
        get => UnderlyingStaticContext.IsCompileWithTracing;
        set => UnderlyingStaticContext.SetCompileWithTracing(value);
    }

    /// <summary>Whether XQuery Update is allowed. Always false: it needs Saxon-EE.</summary>
    /// <exception cref="NotSupportedException">Set to true.</exception>
#pragma warning disable CA1822 // An instance member, as in the Java
    public bool UpdatingEnabled
    {
        get => false;
        set
        {
            if (value)
            {
                throw new NotSupportedException("XQuery Update is not supported in this Saxon Configuration");
            }
        }
    }

    /// <summary>Whether queries are schema-aware. Always false: it needs Saxon-EE.</summary>
    /// <exception cref="NotSupportedException">Set to true.</exception>
    public bool SchemaAware
    {
        get => false;
        set
        {
            if (value)
            {
                throw new NotSupportedException("Schema-awareness requires a Saxon-EE license");
            }
        }
    }

    /// <summary>Whether queries are compiled for streaming. Always false: it needs Saxon-EE. (Java <c>setStreaming</c> and <c>isStreaming</c>.)</summary>
    /// <exception cref="NotSupportedException">Set to true.</exception>
    public bool StreamingEnabled
    {
        get => false;
        set
        {
            if (value)
            {
                throw new NotSupportedException("Streaming requires Saxon-EE");
            }
        }
    }
#pragma warning restore CA1822

    /// <summary>Finds the modules named in <c>import module</c>, or null for the default.</summary>
    internal IModuleUriResolver? ModuleUriResolver
    {
        get => UnderlyingStaticContext.ModuleUriResolver;
        set => UnderlyingStaticContext.ModuleUriResolver = value;
    }

    /// <summary>
    /// What finds the library modules a query imports, as an <see cref="Api.XQueryResolver"/>:
    /// SaxonCS's shape of <see cref="ModuleUriResolver"/>.
    /// </summary>
    public XQueryResolver? XQueryResolver
    {
        get => (ModuleUriResolver as XQueryResolverWrapper)?.Resolver;
        set => ModuleUriResolver = value is null ? null : new XQueryResolverWrapper(value);
    }

    /// <summary>The encoding of queries compiled from bytes, or null to use their encoding
    /// declaration (or UTF-8).</summary>
    public string? Encoding { get; set; }

    /// <summary>The XQuery version: "3.1" or "4.0".</summary>
    /// <exception cref="ArgumentException">The version is neither.</exception>
    public string XQueryLanguageVersion
    {
        get => _languageVersion == 40 ? "4.0" : "3.1";
        set
        {
            _languageVersion = value switch
            {
                "3.1" => 31,
                "4.0" => 40,
                _ => throw new ArgumentException("XQuery version must be 3.1 or 4.0 (not " + value + ")"),
            };
            UnderlyingStaticContext.SetLanguageVersion(_languageVersion);
        }
    }

    /// <summary>Declares a namespace prefix, as if declared in the query prolog.</summary>
    /// <param name="prefix">The prefix, or "" for the default element namespace.</param>
    /// <param name="uri">The namespace URI.</param>
    public void DeclareNamespace(string prefix, string uri) =>
        UnderlyingStaticContext.DeclareNamespace(prefix, NamespaceUri.Of(uri));

    /// <summary>How unprefixed element names in paths match.</summary>
    public UnprefixedElementMatchingPolicy UnprefixedElementMatchingPolicy
    {
        get => UnderlyingStaticContext.UnprefixedElementMatchingPolicy;
        set => UnderlyingStaticContext.UnprefixedElementMatchingPolicy = value;
    }

    /// <summary>Makes a collation the default for the queries compiled.</summary>
    /// <param name="uri">The collation URI.</param>
    public void DeclareDefaultCollation(string uri) => UnderlyingStaticContext.DeclareDefaultCollation(uri);

    /// <summary>The default collation's URI. Setting it is <see cref="DeclareDefaultCollation"/>.</summary>
    public string? DefaultCollationName
    {
        get => UnderlyingStaticContext.DefaultCollationName;
        set => DeclareDefaultCollation(value ?? throw new ArgumentNullException(nameof(value)));
    }

    /// <summary>The required type of the context item, or null if none was set.</summary>
    public XdmItemType? ContextItemType
    {
        get => _requiredContextItemType;
        set
        {
            if (value is null)
            {
                throw new ArgumentNullException(nameof(value));
            }
            _requiredContextItemType = value;
            UnderlyingStaticContext.SetRequiredContextItemType(value.UnderlyingItemType);
        }
    }

    /// <summary>Whether to compile quickly, without optimizing.</summary>
    public bool FastCompilation
    {
        get => UnderlyingStaticContext.OptimizerOptions.Options == 0;
        set => UnderlyingStaticContext.OptimizerOptions =
            value ? new OptimizerOptions(0) : Processor.Implementation.OptimizerOptions;
    }

    /// <summary>Compiles a library module separately. Saxon-HE can't, so this always fails.</summary>
    /// <param name="query">The library module.</param>
    /// <exception cref="SaxonApiException">Always.</exception>
#pragma warning disable CA1822 // An instance member, as in the Java
    public void CompileLibrary(string query) =>
        throw new SaxonApiException(new XPathException("Separate compilation of query libraries requires Saxon-EE"));

    /// <summary>Compiles a library module separately. Saxon-HE can't, so this always fails.</summary>
    /// <param name="query">The library module.</param>
    /// <exception cref="SaxonApiException">Always.</exception>
    public void CompileLibrary(TextReader query) =>
        throw new SaxonApiException(new XPathException("Separate compilation of query libraries requires Saxon-EE"));

    /// <summary>Compiles a library module separately. Saxon-HE can't, so this always fails, as
    /// the Java does, with a different exception from the other overloads.</summary>
    /// <param name="query">The library module.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void CompileLibrary(Stream query) =>
        throw new NotSupportedException("Separate compilation of query libraries requires Saxon-EE");
#pragma warning restore CA1822

    /// <summary>Compiles a library module in a file separately. Saxon-HE can't, so once the
    /// file is opened this always fails, as the Java does, as for a <see cref="Stream"/>.</summary>
    /// <param name="query">The file.</param>
    /// <exception cref="IOException">The file can't be opened.</exception>
    /// <exception cref="NotSupportedException">Otherwise, always.</exception>
    public void CompileLibrary(FileInfo query)
    {
        if (query is null)
        {
            throw new ArgumentNullException(nameof(query));
        }
        using var stream = query.OpenRead();
        CompileLibrary(stream);
    }

    /// <summary>Compiles a query.</summary>
    /// <param name="query">The text of the query.</param>
    /// <returns>The compiled query.</returns>
    /// <exception cref="SaxonApiException">The query has static errors.</exception>
    public XQueryExecutable Compile(string query)
    {
        try
        {
            return new XQueryExecutable(Processor, UnderlyingStaticContext.CompileQuery(query));
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>Compiles a query from a file, whose URI is the query's base URI.</summary>
    /// <param name="query">The file.</param>
    /// <returns>The compiled query.</returns>
    /// <exception cref="SaxonApiException">The query has static errors.</exception>
    /// <exception cref="IOException">The file can't be read.</exception>
    public XQueryExecutable Compile(FileInfo query)
    {
        if (query is null)
        {
            throw new ArgumentNullException(nameof(query));
        }
        using var stream = query.OpenRead();
        var savedBaseUri = UnderlyingStaticContext.BaseUri;
        UnderlyingStaticContext.BaseUri = new Uri(query.FullName).AbsoluteUri;
        try
        {
            return new XQueryExecutable(Processor, UnderlyingStaticContext.CompileQuery(stream, Encoding));
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
        finally
        {
            // The Java restores the base URI only when the query compiles (SAXON-BUGS.md).
            UnderlyingStaticContext.BaseUri = savedBaseUri;
        }
    }

    /// <summary>Compiles a query read from bytes.</summary>
    /// <param name="query">The bytes of the query, decoded with <see cref="Encoding"/> or the
    /// query's encoding declaration.</param>
    /// <returns>The compiled query.</returns>
    /// <exception cref="SaxonApiException">The query has static errors, or can't be decoded.</exception>
    public XQueryExecutable Compile(Stream query)
    {
        try
        {
            return new XQueryExecutable(Processor, UnderlyingStaticContext.CompileQuery(query, Encoding));
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>Compiles a query read from characters.</summary>
    /// <param name="query">The text of the query.</param>
    /// <returns>The compiled query.</returns>
    /// <exception cref="SaxonApiException">The query has static errors.</exception>
    public XQueryExecutable Compile(TextReader query)
    {
        try
        {
            return new XQueryExecutable(Processor, UnderlyingStaticContext.CompileQuery(query));
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }
}
