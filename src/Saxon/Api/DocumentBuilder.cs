// Ported from net/sf/saxon/s9api/DocumentBuilder.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Saxon.Event;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Serialize;
using Saxon.Trans;

namespace Saxon.Api;

/// <summary>
/// Builds XDM document trees from XML sources. Make one with
/// <see cref="Processor.NewDocumentBuilder"/>. (Java <c>s9api.DocumentBuilder</c>.)
/// </summary>
/// <remarks>Saxon-HE has no schema validation; the port's parser has no DTD validation, no SAX
/// or StAX building, and reports errors as exceptions, so there is no schema validator,
/// building content handler or stream writer, or error reporter (ARCHITECTURE.md).</remarks>
public class DocumentBuilder
{
    private readonly Configuration _config;
    private Uri? _baseUri;

    internal DocumentBuilder(Configuration config) => _config = config;

    /// <summary>The kind of tree to build: the tiny tree by default.</summary>
    public TreeModel TreeModel { get; set; } = TreeModel.TinyTree;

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

    /// <summary>Which whitespace text nodes to remove: <see cref="WhitespaceStrippingPolicy.Unspecified"/>
    /// by default.</summary>
    public WhitespaceStrippingPolicy WhitespaceStrippingPolicy { get; set; } = WhitespaceStrippingPolicy.Unspecified;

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
        PrepareSource(source);
        try
        {
            var pipe = _config.MakePipelineConfiguration();
            var builder = (TreeModel ?? TreeModel.TinyTree).MakeBuilder(pipe);
            // As the Java's Configuration.buildDocumentTree: the configuration's line numbering too
            builder.LineNumbering = LineNumbering || _config.LineNumbering;
            builder.SystemId = source.SystemId;
            Sender.Send(source, MakeStripper(builder));
            var newDoc = builder.CurrentRoot!;
            if (newDoc.NodeKind != Type.SaxonType.Document)
            {
                throw new XPathException("Source object represents a node other than a document node");
            }
            builder.Reset();
            return new XdmNode(newDoc.TreeInfo.RootNode);
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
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

    /// <summary>Wraps a node as an <see cref="XdmNode"/>. The port has no external object
    /// models, so the node must be an <see cref="INodeInfo"/>.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The wrapped node.</returns>
    /// <exception cref="ArgumentException">The node isn't an <see cref="INodeInfo"/> of a
    /// compatible configuration.</exception>
    public XdmNode Wrap(object node)
    {
        if (node is INodeInfo nodeInfo)
        {
            if (nodeInfo.Configuration.IsCompatible(_config))
            {
                return new XdmNode(nodeInfo);
            }
            throw new ArgumentException("Supplied NodeInfo was created using a different Configuration", nameof(node));
        }
        throw new ArgumentException("Class " + node?.GetType() + " is not a recognized external node type", nameof(node));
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
        PrepareSource(source);
        try
        {
            var pipe = _config.MakePipelineConfiguration();
            Sender.Send(source, MakeStripper(destination.GetReceiver(pipe, new SerializationProperties())));
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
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

    private void PrepareSource(Source source)
    {
        if (source.SystemId is null && _baseUri is not null)
        {
            source.SystemId = _baseUri.ToString();
        }
    }

    // The Java's getParseOptions, applied as config.buildDocumentTree and Sender apply them.
    private IReceiver MakeStripper(IReceiver next)
    {
        var policy = WhitespaceStrippingPolicy;
        if (policy is null || policy == WhitespaceStrippingPolicy.Unspecified)
        {
            return next;
        }
        if (policy.Ordinal == WhitespaceStrippingPolicy.PolicyXslt)
        {
            return policy.MakeStripper(next);
        }
        var rule = policy.SpaceStrippingRule;
        if (rule is null || rule == NoElementsSpaceStrippingRule.Instance)
        {
            return next;
        }
        return rule.MakeStripper(next) ?? next;
    }
}
