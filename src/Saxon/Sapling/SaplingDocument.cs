// Ported from net/sf/saxon/sapling/SaplingDocument.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Lib;
using Sagain.Ma.Trie;
using Sagain.Om;
using Sagain.Serialize;
using Sagain.Trans;
using Sagain.Type;
using TreeModel = Sagain.Om.TreeModel;

namespace Sagain.Sapling;

/// <summary>
/// A document node in a sapling tree. A document node has children (element, text, comment
/// and processing-instruction nodes) and an optional base URI.
/// </summary>
/// <remarks>
/// <para>Like all sapling nodes, a <see cref="SaplingDocument"/> is immutable: adding children
/// gives a new document. To use the tree, convert it with <see cref="ToXdmNode(Processor)"/>
/// or <see cref="ToNodeInfo(Configuration)"/>, or send it somewhere with
/// <see cref="Send(Processor, IDestination)"/> or <see cref="Serialize(Serializer)"/>.</para>
/// <para>The Java class implements <c>javax.xml.transform.Source</c> (as an
/// <c>ActiveSource</c>), so a sapling document can be given wherever Saxon takes a source. The
/// port's <see cref="Lib.Source"/> is a class, so a document implements
/// <see cref="IActiveSource"/>, and <see cref="AsSource"/> gives it as a <see cref="Lib.Source"/>
/// (for <see cref="Sagain.Api.DocumentBuilder.Build(Source)"/>, a transformation or a query). The
/// Java's <c>setSystemId</c>, which always throws, isn't ported: <see cref="SystemId"/> has no
/// setter.</para>
/// </remarks>
internal class SaplingDocument : SaplingNode, IActiveSource
{
    private ImmutableList<SaplingNode> _reversedChildren;

    /// <summary>Creates a document node with no children and no base URI (usually done with
    /// <see cref="Saplings.Doc()"/>).</summary>
    public SaplingDocument()
    {
        _reversedChildren = EmptyNodeList();
    }

    /// <summary>Creates a document node with no children and a base URI (usually done with
    /// <see cref="Saplings.Doc(string)"/>).</summary>
    /// <param name="baseUri">The base URI of the document, or null.</param>
    public SaplingDocument(string? baseUri)
    {
        _reversedChildren = EmptyNodeList();
        SystemId = baseUri;
    }

    /// <summary>The system identifier: the base URI of the document, or null.</summary>
    public string? SystemId { get; }

    /// <inheritdoc/>
    public override int NodeKind => SaxonType.Document;

    private SaplingDocument Copy() => new(SystemId) { _reversedChildren = _reversedChildren };

    /// <summary>
    /// Adds children after any the document has, giving a new document. Neither this document
    /// nor the children are changed.
    /// </summary>
    /// <param name="children">The nodes to add, in order.</param>
    /// <returns>The new document.</returns>
    /// <exception cref="ArgumentException">One of the nodes is a document node.</exception>
    public SaplingDocument WithChild(params SaplingNode[] children)
    {
        if (children is null)
        {
            throw new ArgumentNullException(nameof(children));
        }
        var e2 = Copy();
        foreach (var node in children)
        {
            if (node is null)
            {
                throw new ArgumentNullException(nameof(children), "A child is null");
            }
            switch (node.NodeKind)
            {
                case SaxonType.Document:
                    throw new ArgumentException("Cannot add document child to a document node");
                case SaxonType.Element:
                case SaxonType.Text:
                case SaxonType.Comment:
                case SaxonType.ProcessingInstruction:
                    e2._reversedChildren = e2._reversedChildren.Prepend(node);
                    break;
            }
        }
        return e2;
    }

    /// <inheritdoc cref="SaplingNode.Deliver"/>
    public override void Deliver(IReceiver receiver, ParseOptions? options)
    {
        if (receiver is null)
        {
            throw new ArgumentNullException(nameof(receiver));
        }
        receiver = new NamespaceReducer(receiver);
        receiver.Open();
        receiver.SystemId = SystemId;
        receiver.StartDocument(ReceiverOption.None);
        foreach (var node in _reversedChildren.Reverse())
        {
            node.Deliver(receiver, options);
        }
        receiver.EndDocument();
        receiver.Close();
    }

    /// <summary>
    /// Gives the document as a <see cref="Lib.Source"/>, which delivers this document when it is
    /// read. New in the port (see the class's remarks).
    /// </summary>
    /// <returns>A source whose system ID is the document's base URI.</returns>
    public Source AsSource() => new DocumentSource(this);

    /// <summary>
    /// Converts the document to a regular tree, returning its document node.
    /// </summary>
    /// <param name="config">The configuration.</param>
    /// <returns>The document node of the new tree, in the configuration's tree model.</returns>
    /// <exception cref="XPathException">A constraint was broken.</exception>
    public INodeInfo ToNodeInfo(Configuration config)
    {
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        var pipe = config.MakePipelineConfiguration();
        var treeModel = config.ParseOptions.Model;
        var builder = treeModel.MakeBuilder(pipe);
        builder.Open();
        Deliver(builder, config.ParseOptions);
        builder.Close();
        return builder.CurrentRoot!;
    }

    /// <summary>
    /// Converts the document to a regular tree, returning its document node as an
    /// <see cref="XdmNode"/>.
    /// </summary>
    /// <param name="processor">The processor that owns the new tree.</param>
    /// <returns>The document node of the new tree.</returns>
    /// <exception cref="SaxonApiException">A constraint was broken.</exception>
    public XdmNode ToXdmNode(Processor processor)
    {
        if (processor is null)
        {
            throw new ArgumentNullException(nameof(processor));
        }
        try
        {
            return (XdmNode)XdmValue.Wrap(ToNodeInfo(processor.Implementation));
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>Serializes the document.</summary>
    /// <param name="serializer">The serializer, which writes to its destination.</param>
    /// <exception cref="SaxonApiException">Serialization fails.</exception>
    public void Serialize(Serializer serializer)
    {
        if (serializer is null)
        {
            throw new ArgumentNullException(nameof(serializer));
        }
        var proc = serializer.Processor;
        Send(proc, serializer);
    }

    /// <summary>Sends the document to a destination.</summary>
    /// <param name="processor">The processor.</param>
    /// <param name="destination">The destination the document is copied to.</param>
    /// <exception cref="SaxonApiException">Sending fails.</exception>
    public void Send(Processor processor, IDestination destination)
    {
        if (processor is null)
        {
            throw new ArgumentNullException(nameof(processor));
        }
        if (destination is null)
        {
            throw new ArgumentNullException(nameof(destination));
        }
        try
        {
            var pipe = processor.Implementation.MakePipelineConfiguration();
            Deliver(destination.GetReceiver(pipe, new SerializationProperties()), null);
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    // New in the port: the document as a Source (the Java's SaplingDocument is one).
    private sealed class DocumentSource : Source, IActiveSource
    {
        private readonly SaplingDocument _document;

        public DocumentSource(SaplingDocument document)
        {
            _document = document;
            SystemId = document.SystemId;
        }

        public void Deliver(IReceiver receiver, ParseOptions? options) => _document.Deliver(receiver, options);
    }
}
