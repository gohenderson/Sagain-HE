// Ported from net/sf/saxon/s9api/AbstractXsltTransformer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Event;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Serialize;
using Sagain.Trans;

namespace Sagain.Api;

/// <summary>
/// What <see cref="Xslt30Transformer"/> and <see cref="XsltTransformer"/> share: the controller
/// of one transformation, and its options. (Java <c>AbstractXsltTransformer</c>.)
/// </summary>
/// <remarks>The port has no streaming, schema validation, tracing or JAXP listeners, so a
/// transformer has no trace listener, validation mode or error listener of its own, and no
/// JAXP <c>URIResolver</c> (ARCHITECTURE.md). Not ported: <c>setURIResolver</c> and
/// <c>getURIResolver</c> (JAXP; <see cref="ResourceResolver"/> instead), <c>setErrorListener</c>
/// and <c>getErrorListener</c> (JAXP; <see cref="ErrorReporter"/> instead),
/// <c>getMessageListener2</c> (the deprecated <c>MessageListener2</c>; <see cref="MessageListener"/>
/// instead), <c>isStreamableSource</c> (streaming, Saxon-EE) and <c>makeTreeReceiver</c> (a
/// receiver that runs the transformation when the document is closed stands in for it).</remarks>
public abstract class AbstractXsltTransformer
{
    private protected readonly Processor _processor;
    private protected readonly XsltController _controller;
    private protected bool _baseOutputUriWasSet;

    private protected AbstractXsltTransformer(Processor processor, XsltController controller)
    {
        _processor = processor;
        _controller = controller;
    }

    /// <summary>The base output URI: where the principal result is taken to be written, and the
    /// base for the href of <c>xsl:result-document</c>. Each transformer gives it SaxonCS's name
    /// and type. (Java <c>setBaseOutputURI</c> and <c>getBaseOutputURI</c>.)</summary>
    private protected string? BaseOutputUriString
    {
        get => _controller.BaseOutputUri;
        set
        {
            _controller.BaseOutputUri = value;
            _baseOutputUriWasSet = value is not null;
        }
    }

    /// <summary>
    /// Whether to validate source documents against a schema. Saxon-HE has no schema processor,
    /// so <see cref="SchemaValidationMode.Strict"/> and <see cref="SchemaValidationMode.Lax"/>
    /// throw <see cref="NotSupportedException"/>.
    /// </summary>
    public SchemaValidationMode SchemaValidationMode
    {
        get => _schemaValidationMode;
        set => _schemaValidationMode = SchemaValidationModes.Check(value);
    }

    private SchemaValidationMode _schemaValidationMode = SchemaValidationMode.Unspecified;

    /// <summary>
    /// The resource resolver for the documents the stylesheet reads while it runs (with
    /// <c>doc()</c>, <c>document()</c>, <c>xsl:source-document</c> and their relatives),
    /// asked before the configuration's; null (the default) for the configuration's alone.
    /// </summary>
    internal IResourceResolver? ResourceResolver
    {
        get => _controller.ResourceResolver;
        set => _controller.ResourceResolver = value;
    }

    /// <summary>What reads the text for <c>unparsed-text()</c> and its relatives. (Java <c>getUnparsedTextURIResolver()</c> and <c>setUnparsedTextURIResolver</c>.)</summary>
    internal IUnparsedTextUriResolver UnparsedTextResolver
    {
        get => _controller.UnparsedTextUriResolver;
        set => _controller.UnparsedTextUriResolver = value;
    }

    /// <summary>
    /// The resource resolver for the documents the stylesheet reads while it runs, as a
    /// <see cref="Api.ResourceResolver"/>: SaxonCS's shape of <see cref="ResourceResolver"/>.
    /// </summary>
    public ResourceResolver? XmlDocumentResolver
    {
        get => ResourceResolverWrapper.Unwrap(ResourceResolver, _processor);
        set => ResourceResolver = ResourceResolverWrapper.Wrap(value);
    }

    /// <summary>
    /// The resource resolver for <c>unparsed-text()</c> and its relatives, asked before the
    /// <see cref="UnparsedTextResolver"/>; null (the default) for that alone.
    /// </summary>
    public ResourceResolver? TextResolver
    {
        get => (UnparsedTextResolver as TextResolverWrapper)?.Resolver;
        set => UnparsedTextResolver = value is null
            ? (UnparsedTextResolver as TextResolverWrapper)?.Fallback ?? UnparsedTextResolver
            : new TextResolverWrapper(value, (UnparsedTextResolver as TextResolverWrapper)?.Fallback ?? UnparsedTextResolver);
    }

    /// <summary>Where warnings and recoverable errors are reported.</summary>
    public ErrorReporter ErrorReporter
    {
        get => ErrorReporterWrapper.Unwrap(_controller.ErrorReporter)!;
        set => _controller.ErrorReporter = ErrorReporterWrapper.Wrap(value ?? throw new ArgumentNullException(nameof(value)))!;
    }

    /// <summary>
    /// What gives the destination for each secondary result (<c>xsl:result-document</c>), from
    /// its <c>href</c> and the base output URI; null (the default) for the standard handling.
    /// </summary>
    public ResultDocumentHandler? ResultDocumentHandler
    {
        get => (_controller.ResultDocumentResolver as HandlerResolver)?.Handler;
        set => _controller.ResultDocumentResolver = value is null
            ? new StandardResultDocumentResolver()
            : new HandlerResolver(value);
    }

    /// <summary>
    /// Sends each secondary result (<c>xsl:result-document</c>) to the destination a function
    /// gives for its absolute URI.
    /// </summary>
    /// <param name="handler">The function.</param>
    public void SetResultDocumentHandler(Func<Uri, IDestination> handler)
    {
        if (handler is null)
        {
            throw new ArgumentNullException(nameof(handler));
        }
        _controller.ResultDocumentResolver = new HandlerResolver((href, baseUri) =>
        {
            Uri abs;
            try
            {
                // The Java's resolved file URIs are file:/a/b, which System.Uri doesn't take.
                abs = Sagain.Lib.EntityResolverWrappingResourceResolver.ToDotNetUri(
                    Sagain.Functions.ResolveUri.MakeAbsolute(href, baseUri?.ToString()).ToString());
            }
            catch (UriFormatException e)
            {
                throw new XPathException(e);
            }
            return handler(abs);
        });
    }

    private sealed class HandlerResolver(ResultDocumentHandler handler) : IResultDocumentResolver
    {
        public ResultDocumentHandler Handler { get; } = handler;

        public IReceiver Resolve(IXPathContext context, string href, string? baseUri, SerializationProperties properties)
        {
            Uri? @base = null;
            if (baseUri is not null && !Uri.TryCreate(baseUri, UriKind.RelativeOrAbsolute, out @base))
            {
                throw new XPathException("Invalid base output URI " + baseUri, "SXRD0001");
            }
            IDestination destination;
            try
            {
                destination = Handler(href, @base);
            }
            catch (SaxonApiUncheckedException e)
            {
                var xe = e.InnerException as XPathException ?? new XPathException(e);
                xe.MaybeSetErrorCode("SXRD0001");
                throw xe;
            }
            try
            {
                var pipe = context.Controller!.MakePipelineConfiguration();
                return destination.GetReceiver(pipe, properties);
            }
            catch (SaxonApiException e)
            {
                throw e.InnerException as XPathException ?? new XPathException(e);
            }
        }
    }

    /// <summary>What receives <c>xsl:message</c> output; by default the messages are written to
    /// the standard error stream. (Java <c>setMessageHandler</c> and <c>getMessageHandler</c>.)</summary>
    public Action<Message> MessageListener
    {
        get => _controller.MessageHandler;
        set => _controller.MessageHandler = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Whether <c>xsl:assert</c> is evaluated.</summary>
    public bool AssertionsEnabled
    {
        get => _controller.AssertionsEnabled;
        set => _controller.AssertionsEnabled = value;
    }

    /// <summary>The trace listener told of the execution, or null for none: the stylesheet or
    /// query must have been compiled with tracing for it to hear much.</summary>
    internal Sagain.Lib.ITraceListener? TraceListener
    {
        get => _controller.TraceListener;
        set => _controller.TraceListener = value;
    }

    /// <summary>
    /// Where <c>fn:trace</c> writes: the processor's <see cref="Processor.ErrorWriter"/> unless
    /// set. Setting null writes nothing (when there is no trace listener). Null is also given
    /// when <see cref="TraceFunctionLogger"/> is a logger that isn't a writer's.
    /// </summary>
    public TextWriter? TraceFunctionDestination
    {
        get => (_controller.TraceFunctionDestination as StandardLogger)?.Writer;
        set => _controller.TraceFunctionDestination = value is null ? null : new StandardLogger(value);
    }

    /// <summary>The engine's <see cref="Logger"/> for <c>fn:trace</c>, or null to write nothing.</summary>
    public Logger? TraceFunctionLogger
    {
        get => _controller.TraceFunctionDestination;
        set => _controller.TraceFunctionDestination = value;
    }

    // A source for a stream or reader of lexical XML, with a base URI.
    private protected static Source MakeSource(Stream input, Uri? baseUri) =>
        new StreamSource(input ?? throw new ArgumentNullException(nameof(input)), baseUri?.ToString());

    private protected static Source MakeSource(TextReader input, Uri? baseUri) =>
        new StreamSource(input ?? throw new ArgumentNullException(nameof(input)), baseUri?.ToString());

    private protected static Source MakeSource(System.Xml.XmlReader input) => new XmlReaderSource(input, null);

    // Applies templates to a source: a node, or a stream source that is parsed first.
    private protected void ApplyTemplatesToSource(Source source, IReceiver output)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        var node = _controller.MakeSourceTree(source);
        _controller.ApplyTemplates(node, output);
    }

    /// <summary>The initial mode: null means the stylesheet's default mode.</summary>
    /// <exception cref="SaxonApiException">On set: the mode doesn't exist (XTDE0045).</exception>
    public QName? InitialMode
    {
        get => _controller.InitialModeName is { } mode ? new QName(mode) : null;
        set
        {
            try
            {
                _controller.SetInitialMode(value?.StructuredQName);
            }
            catch (XPathException e)
            {
                throw new SaxonApiException(e);
            }
        }
    }

    /// <summary>The controller of the transformation.</summary>
    internal XsltController UnderlyingController => _controller;

    /// <summary>Makes the receiver for the principal result: the destination's, with the
    /// stylesheet's serialization parameters.</summary>
    /// <param name="controller">The controller.</param>
    /// <param name="destination">The destination.</param>
    internal IReceiver GetDestinationReceiver(XsltController controller, IDestination destination)
    {
        if (controller is null)
        {
            throw new ArgumentNullException(nameof(controller));
        }
        if (destination is null)
        {
            throw new ArgumentNullException(nameof(destination));
        }
        controller.PrincipalDestination = (p, props) => destination.GetReceiver(p, props);
        var pipe = controller.MakePipelineConfiguration();
        var parameters = controller.Executable!.PrimarySerializationProperties;
        var receiver = destination.GetReceiver(pipe, parameters);
        if (_baseOutputUriWasSet)
        {
            if (destination.DestinationBaseUri is null && controller.BaseOutputUri is { } b)
            {
                try
                {
                    destination.DestinationBaseUri = new Uri(b, UriKind.RelativeOrAbsolute);
                }
                catch (UriFormatException)
                {
                    // as in the Java, an unparseable base output URI is not passed on
                }
            }
        }
        else if (destination.DestinationBaseUri is not null)
        {
            controller.BaseOutputUri = destination.DestinationBaseUri.ToString();
        }
        receiver.SystemId = controller.BaseOutputUri;
        return receiver;
    }

    // A receiver that builds the source tree from the events it is sent, and when it is closed
    // runs the transformation on that tree. (The Java's getReceivingTransformer and its
    // TreeReceiver.)
    private protected IReceiver GetReceivingTransformer(XsltController controller, GlobalParameterSet parameters, IDestination finalDestination)
    {
        var builder = controller.MakeBuilder();
        builder.Durability = Durability.Lasting;
        if (builder is Sagain.Tree.Tiny.TinyBuilder tiny)
        {
            tiny.Statistics = controller.Configuration.TreeStatistics.SourceDocumentStatistics;
        }
        IReceiver stripper = controller.MakeStripper(builder);
        return new TransformingReceiver(this, stripper, builder, controller, parameters, finalDestination);
    }

    private sealed class TransformingReceiver(
        AbstractXsltTransformer owner,
        IReceiver next,
        Builder sourceTreeBuilder,
        XsltController controller,
        GlobalParameterSet parameters,
        IDestination finalDestination) : ProxyReceiver(next)
    {
        private bool _closed;

        public override void Close()
        {
            if (_closed)
            {
                return;
            }
            base.Close();
            _closed = true;
            var doc = sourceTreeBuilder.CurrentRoot;
            if (doc is not null)
            {
                doc.TreeInfo.SpaceStrippingRule = controller.SpaceStrippingRule;
                try
                {
                    var result = owner.GetDestinationReceiver(controller, finalDestination);
                    controller.SetGlobalContextItem(doc);
                    controller.InitializeController(parameters);
                    controller.ApplyTemplates(doc, result);
                }
                catch (SaxonApiException e)
                {
                    throw e.InnerException as XPathException ?? new XPathException(e);
                }
            }
        }
    }
}
