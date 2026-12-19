// Ported from net/sf/saxon/s9api/DocumentBuilder.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Xml;
using System.Xml.Linq;
using Sagain.Event;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Serialize;
using Sagain.Trans;

namespace Sagain.Api;

/// <summary>
/// Builds XDM document trees from XML sources. Make one with
/// <see cref="Processor.NewDocumentBuilder"/>. (Java <c>s9api.DocumentBuilder</c>.)
/// </summary>
/// <remarks>Saxon-HE has no schema validation; the port's parser has no DTD validation and no SAX
/// or StAX building, so there is no schema validator, document projection, or building content
/// handler or stream writer (ARCHITECTURE.md). Not ported: <c>setSchemaValidator</c>,
/// <c>getSchemaValidator</c> and <c>injectValidator</c> (schema validation),
/// <c>setDocumentProjectionQuery</c> and <c>getDocumentProjectionQuery</c> (Saxon-EE),
/// <c>newBuildingContentHandler</c> with its <c>BuildingContentHandlerImpl</c> (SAX), and
/// <c>newBuildingStreamWriter</c> (StAX).</remarks>
public class DocumentBuilder
{
    private readonly Configuration _config;
    private Uri? _baseUri;
    private SchemaValidationMode _schemaValidationMode = SchemaValidationMode.Unspecified;

    internal DocumentBuilder(Configuration config) => _config = config;

    /// <summary>The kind of tree to build: the tiny tree by default.
    /// <see cref="Api.TreeModel.Unspecified"/> uses the configuration's default tree model.</summary>
    public TreeModel TreeModel
    {
        get => TreeModels.FromEngine(UnderlyingTreeModel);
        set => UnderlyingTreeModel = value.ToEngine();
    }

    /// <summary>The engine's tree model to build, or null for the configuration's default.</summary>
    internal Sagain.Om.TreeModel? UnderlyingTreeModel { get; set; } = Sagain.Om.TreeModel.TinyTree;

    /// <summary>Whether to keep line and column numbers in the tree.</summary>
    public bool LineNumbering { get; set; }

#pragma warning disable CA1822 // An instance member, as in the Java
    /// <summary>Whether to validate against the DTD: always false, as the port's parser can't.
    /// Setting it true throws <see cref="NotSupportedException"/>.</summary>
    public bool DtdValidation
    {
        get => false;
        set
        {
            if (value)
            {
                throw new NotSupportedException("DTD validation is not available in the port");
            }
        }
    }
#pragma warning restore CA1822

    /// <summary>Which whitespace text nodes to remove: <see cref="WhitespacePolicy.Unspecified"/>
    /// by default. (Java <c>setWhitespaceStrippingPolicy</c> and <c>getWhitespaceStrippingPolicy</c>.)</summary>
    public WhitespacePolicy WhitespacePolicy { get; set; } = WhitespacePolicy.Unspecified;

    /// <summary>
    /// Whether to validate documents against a schema. Saxon-HE has no schema processor, so
    /// <see cref="SchemaValidationMode.Strict"/> and <see cref="SchemaValidationMode.Lax"/>
    /// throw <see cref="NotSupportedException"/>; the others build an untyped tree.
    /// </summary>
    public SchemaValidationMode SchemaValidationMode
    {
        get => _schemaValidationMode;
        set => _schemaValidationMode = SchemaValidationModes.Check(value);
    }

    /// <summary>
    /// The name the document element must have when a document is validated against a schema,
    /// or null for any. Saxon-HE doesn't validate, so the name is kept but not checked, as in
    /// Saxon-HE's Java.
    /// </summary>
    public QName? TopLevelElementName { get; set; }

    /// <summary>
    /// Receives the errors from parsing, or null for none. A document that isn't well-formed
    /// is reported here, then <c>Build</c> throws <see cref="SaxonApiException"/>.
    /// </summary>
    public ErrorReporter? ErrorReporter { get; set; }

    /// <summary>
    /// Finds the document that <see cref="Build(Uri)"/> is asked for, or null to fetch it as
    /// usual. Its request has the nature <see cref="ResourceRequest.XML_NATURE"/>.
    /// </summary>
    public ResourceResolver? XmlDocumentResolver { get; set; }

    /// <summary>
    /// Opens the document that <see cref="Build(Uri)"/> is asked for when
    /// <see cref="XmlDocumentResolver"/> doesn't find it, or null to fetch it as usual (only
    /// <c>file:</c> URIs are read: SECURITY.md).
    /// </summary>
    public XmlResolver? XmlResolver { get; set; }

    /// <summary>The base URI of documents whose source has no system ID; must be absolute.</summary>
    /// <exception cref="ArgumentException">The URI is relative.</exception>
    public Uri? BaseUri
    {
        get => _baseUri;
        set
        {
            if (value is not null && !value.IsAbsoluteUri)
            {
                throw new ArgumentException("Supplied base URI must be absolute", nameof(value));
            }
            _baseUri = value;
        }
    }

    /// <summary>Builds a document from a source.</summary>
    /// <param name="source">The source.</param>
    /// <returns>The document node.</returns>
    /// <exception cref="SaxonApiException">The source can't be read or isn't well-formed.</exception>
    public XdmNode Build(Source source)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        var options = GetParseOptions(source);
        return Build(source.SystemId, options, receiver => Sender.Send(source, receiver, options));
    }

    /// <summary>Builds a document from a file.</summary>
    /// <param name="file">The file.</param>
    /// <returns>The document node.</returns>
    /// <exception cref="SaxonApiException">The file can't be read or isn't well-formed.</exception>
    public XdmNode Build(FileInfo file)
    {
        if (file is null)
        {
            throw new ArgumentNullException(nameof(file));
        }
        return Build(new StreamSource((Stream?)null, new Uri(file.FullName).AbsoluteUri));
    }

    /// <summary>Builds a document from the resource an absolute URI names. The URI is the
    /// document's base URI, whatever <see cref="BaseUri"/> is, and a fragment identifier is
    /// ignored. (New in the port, as SaxonCS has it.)</summary>
    /// <param name="uri">The URI. Only <c>file:</c> URIs are read (SECURITY.md).</param>
    /// <returns>The document node.</returns>
    /// <exception cref="ArgumentException">The URI is relative.</exception>
    /// <exception cref="SaxonApiException">The resource can't be read or isn't well-formed.</exception>
    public XdmNode Build(Uri uri)
    {
        if (uri is null)
        {
            throw new ArgumentNullException(nameof(uri));
        }
        if (!uri.IsAbsoluteUri)
        {
            throw new ArgumentException("Supplied URI must be absolute", nameof(uri));
        }
        var systemId = uri.Fragment.Length == 0 ? uri.AbsoluteUri : uri.GetLeftPart(UriPartial.Query);
        if (XmlDocumentResolver is { } resolver)
        {
            var request = new Sagain.Lib.ResourceRequest { Uri = systemId, Nature = Sagain.Lib.ResourceRequest.XmlNature };
            if (resolver(new ResourceRequest(request)) is { } resource)
            {
                if (resource is NodeResource { Node: var node } && node.NodeKind == XdmNodeKind.Document)
                {
                    return node;
                }
                var resolved = ApiResources.AsSource(resource);
                resolved.SystemId ??= systemId;
                return Build(resolved);
            }
        }
        if (XmlResolver?.GetEntity(new Uri(systemId), null, typeof(Stream)) is Stream stream)
        {
            using (stream)
            {
                return Build(new StreamSource(stream, systemId));
            }
        }
        return Build(new StreamSource((Stream?)null, systemId));
    }

    /// <summary>Builds a document from a stream of lexical XML. Its base URI is
    /// <see cref="BaseUri"/>, or none if that isn't set. The caller closes the stream. (New in
    /// the port, as SaxonCS has it.)</summary>
    /// <param name="input">The stream.</param>
    /// <returns>The document node.</returns>
    /// <exception cref="SaxonApiException">The stream can't be read or isn't well-formed.</exception>
    public XdmNode Build(Stream input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        return Build(new StreamSource(input, null));
    }

    /// <summary>Builds a document from a reader of lexical XML. Its base URI is
    /// <see cref="BaseUri"/>, or none if that isn't set. The caller closes the reader. (New in
    /// the port, as SaxonCS has it.)</summary>
    /// <param name="input">The reader.</param>
    /// <returns>The document node.</returns>
    /// <exception cref="SaxonApiException">The reader can't be read or isn't well-formed.</exception>
    public XdmNode Build(TextReader input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        return Build(new StreamSource(input, null));
    }

    /// <summary>
    /// Builds a document from what an <see cref="XmlReader"/> reads: the reader parses, with its
    /// own settings (its DTD processing and <see cref="XmlResolver"/> included), and the builder
    /// makes the tree. The document's base URI is the reader's <see cref="XmlReader.BaseURI"/>,
    /// or <see cref="BaseUri"/> if the reader has none. Entity references the reader reports are
    /// expanded. The caller closes the reader. (New in the port, as SaxonCS has it.)
    /// </summary>
    /// <param name="reader">The reader, positioned at the start of the document.</param>
    /// <returns>The document node.</returns>
    /// <exception cref="SaxonApiException">The document isn't well-formed, or can't be read.</exception>
    public XdmNode Build(XmlReader reader)
    {
        if (reader is null)
        {
            throw new ArgumentNullException(nameof(reader));
        }
        var source = new XmlReaderSource(reader, _baseUri);
        var options = GetParseOptions(source);
        return Build(source.SystemId, options, receiver => Sender.Send(source, receiver, options));
    }

    /// <summary>
    /// Builds a document from a System.Xml DOM node: an <see cref="XmlDocument"/>, or an element
    /// or other node, which becomes the only child of a new document. The new tree is a copy;
    /// later changes to the DOM don't show in it. Its base URI is the node's
    /// <see cref="XmlNode.BaseURI"/>, or <see cref="BaseUri"/> if the node has none. (New in the
    /// port, as SaxonCS has it.)
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>The document node.</returns>
    /// <exception cref="SaxonApiException">The node can't be read.</exception>
    public XdmNode Build(XmlNode node)
    {
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        using var reader = new XmlNodeReader(node);
        return Build(reader);
    }

    /// <summary>
    /// Builds a document from a LINQ to XML <see cref="XContainer"/>: an
    /// <see cref="XDocument"/>, or an <see cref="XElement"/>, which becomes the only child of a
    /// new document. The new tree is a copy. Its base URI is the container's
    /// <see cref="XObject.BaseUri"/>, or <see cref="BaseUri"/> if it has none. (New in the port,
    /// as SaxonCS has it.)
    /// </summary>
    /// <param name="container">The document or element.</param>
    /// <returns>The document node.</returns>
    /// <exception cref="SaxonApiException">The container can't be read.</exception>
    public XdmNode Build(XContainer container)
    {
        if (container is null)
        {
            throw new ArgumentNullException(nameof(container));
        }
        using var reader = container.CreateReader();
        return Build(reader);
    }

    // The Java's Configuration.buildDocumentTree(source, options), given how to send the source.
    private XdmNode Build(string? systemId, ParseOptions options, Action<IReceiver> send)
    {
        try
        {
            var pipe = _config.MakePipelineConfiguration();
            var builder = options.Model.MakeBuilder(pipe);
            builder.LineNumbering = _config.LineNumbering || options.IsLineNumbering;
            builder.SystemId = systemId;
            send(builder);
            var newDoc = builder.CurrentRoot!;
            if (newDoc.NodeKind != Sagain.Type.SaxonType.Document)
            {
                throw new XPathException("Source object represents a node other than a document node");
            }
            builder.Reset();
            return new XdmNode(newDoc.TreeInfo.RootNode);
        }
        catch (XPathException e)
        {
            throw Report(e);
        }
    }

    // As the Java's parse options' error reporter: the parser's errors go to it as well.
    private SaxonApiException Report(XPathException e)
    {
        ErrorReporter?.Invoke(new Error(new XmlProcessingException(e)));
        return new SaxonApiException(e);
    }

    /// <summary>Wraps a node as an <see cref="XdmNode"/>: an <see cref="INodeInfo"/>, an
    /// <see cref="XmlDocument"/> or an <see cref="XDocument"/>.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The wrapped node.</returns>
    /// <exception cref="ArgumentException">The node isn't one of those, or is an
    /// <see cref="INodeInfo"/> of a configuration that isn't compatible.</exception>
    public XdmNode Wrap(object node)
    {
        switch (node)
        {
            case XmlDocument doc:
                return Wrap(doc);
            case XDocument xdoc:
                return Wrap(xdoc);
            case INodeInfo nodeInfo:
                if (nodeInfo.Configuration.IsCompatible(_config))
                {
                    return new XdmNode(nodeInfo);
                }
                throw new ArgumentException("Supplied NodeInfo was created using a different Configuration", nameof(node));
            default:
                throw new ArgumentException("Class " + node?.GetType() + " is not a recognized external node type", nameof(node));
        }
    }

    /// <summary>
    /// Wraps a System.Xml DOM document as an <see cref="XdmNode"/>, without copying it: changes
    /// to the DOM show in the wrapped tree, and it must not be changed while a query or
    /// transformation reads it. Its base URI is <see cref="BaseUri"/>, or else the document's
    /// <see cref="XmlNode.BaseURI"/>. The builder's whitespace stripping, tree model and
    /// validation don't apply. (New in the port, as SaxonCS has it.)
    /// </summary>
    /// <param name="doc">The document.</param>
    /// <returns>The document node.</returns>
    public XdmNode Wrap(XmlDocument doc)
    {
        if (doc is null)
        {
            throw new ArgumentNullException(nameof(doc));
        }
        var baseUri = _baseUri?.ToString() ?? (string.IsNullOrEmpty(doc.BaseURI) ? null : doc.BaseURI);
        return new XdmNode(new Sagain.Dom.DocumentWrapper(doc, baseUri, _config).RootNode);
    }

    /// <summary>Wraps a node of a DOM document that was wrapped already, as
    /// <see cref="Wrap(XmlDocument)"/> does. (New in the port, as SaxonCS has it.)</summary>
    /// <param name="docWrapper">A node of the wrapped document.</param>
    /// <param name="node">A node of the same DOM document.</param>
    /// <returns>The wrapped node.</returns>
    /// <exception cref="ArgumentException"><paramref name="docWrapper"/> isn't a wrapped DOM node.</exception>
    public XdmNode Wrap(XdmNode docWrapper, XmlNode node)
    {
        if (docWrapper is null)
        {
            throw new ArgumentNullException(nameof(docWrapper));
        }
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        if (docWrapper.UnderlyingNode.TreeInfo is not Sagain.Dom.DocumentWrapper tree)
        {
            throw new ArgumentException("The node isn't a node of a wrapped DOM document", nameof(docWrapper));
        }
        if (!tree.Configuration.IsCompatible(_config))
        {
            throw new ArgumentException("Supplied node was created using a different Configuration", nameof(docWrapper));
        }
        return new XdmNode(tree.Wrap(node));
    }

    /// <summary>
    /// Wraps a LINQ to XML document as an <see cref="XdmNode"/>, without copying it: changes to
    /// the document show in the wrapped tree, and it must not be changed while a query or
    /// transformation reads it. Its base URI is <see cref="BaseUri"/>, or else the document's
    /// <see cref="XObject.BaseUri"/>. The builder's whitespace stripping, tree model and
    /// validation don't apply. (New in the port, as SaxonCS has it.)
    /// </summary>
    /// <param name="doc">The document.</param>
    /// <returns>The document node.</returns>
    public XdmNode Wrap(XDocument doc)
    {
        if (doc is null)
        {
            throw new ArgumentNullException(nameof(doc));
        }
        return new XdmNode(new Sagain.Linq.XDocumentWrapper(doc, _baseUri?.ToString(), _config).RootNode);
    }

    /// <summary>Wraps a node of a LINQ to XML document that was wrapped already, as
    /// <see cref="Wrap(XDocument)"/> does. (New in the port, as SaxonCS has it.)</summary>
    /// <param name="docWrapper">A node of the wrapped document.</param>
    /// <param name="node">A node of the same document.</param>
    /// <returns>The wrapped node.</returns>
    /// <exception cref="ArgumentException"><paramref name="docWrapper"/> isn't a wrapped LINQ
    /// to XML node, or <paramref name="node"/> isn't in its document.</exception>
    public XdmNode Wrap(XdmNode docWrapper, XNode node)
    {
        if (docWrapper is null)
        {
            throw new ArgumentNullException(nameof(docWrapper));
        }
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        if (docWrapper.UnderlyingNode.TreeInfo is not Sagain.Linq.XDocumentWrapper tree)
        {
            throw new ArgumentException("The node isn't a node of a wrapped LINQ to XML document", nameof(docWrapper));
        }
        if (!tree.Configuration.IsCompatible(_config))
        {
            throw new ArgumentException("Supplied node was created using a different Configuration", nameof(docWrapper));
        }
        return new XdmNode(tree.Wrap(node));
    }

    /// <summary>Parses a source and sends the document to a destination.</summary>
    /// <param name="source">The source.</param>
    /// <param name="destination">The destination.</param>
    /// <exception cref="SaxonApiException">The source can't be read or isn't well-formed.</exception>
    public void Parse(Source source, IDestination destination)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        if (destination is null)
        {
            throw new ArgumentNullException(nameof(destination));
        }
        try
        {
            var options = GetParseOptions(source);
            var pipe = _config.MakePipelineConfiguration();
            Sender.Send(source, destination.GetReceiver(pipe, new SerializationProperties()), options);
        }
        catch (XPathException e)
        {
            throw Report(e);
        }
    }

    /// <summary>Parses a file and sends the document to a destination.</summary>
    /// <param name="file">The file.</param>
    /// <param name="destination">The destination.</param>
    /// <exception cref="SaxonApiException">The file can't be read or isn't well-formed.</exception>
    public void Parse(FileInfo file, IDestination destination)
    {
        if (file is null)
        {
            throw new ArgumentNullException(nameof(file));
        }
        Parse(new StreamSource((Stream?)null, new Uri(file.FullName).AbsoluteUri), destination);
    }

    // The Java's getParseOptions: the configuration's options, with this builder's tree model,
    // whitespace stripping and line numbering, and the source given this builder's base URI if
    // it has no system ID. (The Java's checks of the whitespace policy against DTD and schema
    // validation can't fail here, as neither can be on, and its error reporter is the API's
    // ErrorReporter, which Report calls.)
    private ParseOptions GetParseOptions(Source source)
    {
        var options = _config.ParseOptions.WithDtdValidationMode(Validation.Strip);
        // The Java's options carry the configuration's tree model; the port's configuration
        // keeps it apart, as DefaultTreeModel.
        options = options.WithModel(UnderlyingTreeModel ?? _config.DefaultTreeModel);
        var policy = WhitespacePolicy;
        if (policy is not null && policy != WhitespacePolicy.Unspecified)
        {
            if (policy.Ordinal == WhitespacePolicy.PolicyXslt)
            {
                options = options.WithSpaceStrippingRule(NoElementsSpaceStrippingRule.Instance);
                options = options.WithFilter(policy.MakeStripper);
            }
            else
            {
                options = options.WithSpaceStrippingRule(policy.SpaceStrippingRule);
            }
        }
        options = options.WithLineNumbering(LineNumbering);
        if (source.SystemId is null && _baseUri is not null)
        {
            source.SystemId = _baseUri.ToString();
        }
        return options;
    }
}
