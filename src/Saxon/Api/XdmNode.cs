// Ported from net/sf/saxon/s9api/XdmNode.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Xml;
using System.Xml.Linq;
using Sagain.Api.Streams;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Type.GNode;

namespace Sagain.Api;

/// <summary>A node in the XDM data model.</summary>
/// <remarks>
/// The Java's <c>getBaseURI()</c> and <c>getDocumentURI()</c> return a <c>java.net.URI</c>; here
/// they're <see cref="System.Uri"/>. For <c>getExternalNode()</c>, SaxonCS's
/// <see cref="GetUnderlyingXmlNode"/> and <see cref="GetUnderlyingXNode"/> give the node of a
/// wrapped DOM or LINQ to XML document.
/// </remarks>
/// <seealso cref="Sagain.Sapling.SaplingDocument.ToXdmNode(Processor)"/>
/// <seealso cref="Sagain.Sapling.SaplingElement.ToXdmNode(Processor)"/>
#pragma warning disable CA1708 // SaxonCS has both GetUnderlyingXmlNode and its obsolete synonym getUnderlyingXmlNode
public class XdmNode : XdmItem
#pragma warning restore CA1708
{
    /// <summary>Wraps a node.</summary>
    /// <param name="node">The node.</param>
    internal XdmNode(INodeInfo node)
        : base(node)
    {
    }

    /// <summary>The kind of node.</summary>
    public XdmNodeKind NodeKind => UnderlyingNode.NodeKind switch
    {
        SaxonType.Document => XdmNodeKind.Document,
        SaxonType.Element => XdmNodeKind.Element,
        SaxonType.Attribute => XdmNodeKind.Attribute,
        SaxonType.Text => XdmNodeKind.Text,
        SaxonType.Comment => XdmNodeKind.Comment,
        SaxonType.ProcessingInstruction => XdmNodeKind.ProcessingInstruction,
        SaxonType.Namespace => XdmNodeKind.Namespace,
        _ => throw new InvalidOperationException("nodeKind"),
    };

    /// <summary>
    /// The processor that made the node's configuration, or a new processor over the
    /// configuration if there's none.
    /// </summary>
    public Processor Processor
    {
        get
        {
            var config = UnderlyingNode.Configuration;
            return config.Processor as Processor ?? new Processor(config);
        }
    }

    /// <summary>The underlying node.</summary>
    internal new INodeInfo UnderlyingValue => (INodeInfo)base.UnderlyingValue;

    /// <summary>The underlying node.</summary>
    internal INodeInfo UnderlyingNode => UnderlyingValue;

    /// <summary>
    /// The node's name, or null for a document, text or comment node, or a namespace node for
    /// the default namespace.
    /// </summary>
    public QName? NodeName
    {
        get
        {
            var n = UnderlyingNode;
            switch (n.NodeKind)
            {
                case SaxonType.ProcessingInstruction:
                case SaxonType.Namespace:
                    return n.LocalPart.Length == 0 ? null : new QName(n.QName);
                case SaxonType.Element:
                case SaxonType.Attribute:
                    return new QName(n.QName);
                default:
                    return null;
            }
        }
    }

    /// <summary>The node's typed value.</summary>
    /// <exception cref="SaxonApiException">The node has no typed value.</exception>
    public XdmValue TypedValue
    {
        get
        {
            try
            {
                return Wrap(UnderlyingNode.Atomize());
            }
            catch (XPathException e)
            {
                throw new SaxonApiException(e);
            }
        }
    }

    /// <summary>The name of the node's type annotation, or null.</summary>
    public QName? TypeAnnotationName =>
        UnderlyingNode.SchemaType?.StructuredQName is { } name ? new QName(name) : null;

    /// <summary>The line number of the node in its source, or -1 if it isn't known.</summary>
    public int LineNumber => UnderlyingNode.LineNumber;

    /// <summary>The column number of the node in its source, or -1 if it isn't known.</summary>
    public int ColumnNumber => UnderlyingNode.ColumnNumber;

    /// <summary>The node's children.</summary>
    public IEnumerable<XdmNode> Children() => Select(Streams.Steps.Child()).AsListOfNodes();

    /// <summary>The node's child elements with a local name, in any namespace (<c>*</c> for any name).</summary>
    /// <param name="localName">The local name.</param>
    public IEnumerable<XdmNode> Children(string localName) => Select(Streams.Steps.Child(localName)).AsListOfNodes();

    /// <summary>The node's child elements with a namespace URI and local name.</summary>
    /// <param name="uri">The namespace URI, or "" for none.</param>
    /// <param name="localName">The local name.</param>
    public IEnumerable<XdmNode> Children(string uri, string localName) =>
        Select(Streams.Steps.Child(uri, localName)).AsListOfNodes();

    /// <summary>The node's children that satisfy a condition.</summary>
    /// <param name="filter">The condition.</param>
    public IEnumerable<XdmNode> Children(Predicate<XdmNode> filter)
    {
        if (filter is null)
        {
            throw new ArgumentNullException(nameof(filter));
        }
        return Select(Streams.Steps.Child(n => filter(n))).AsListOfNodes();
    }

    /// <summary>The nodes a step gives from this node.</summary>
    /// <param name="step">The step.</param>
    public IEnumerable<XdmNode> Select(Step<XdmNode, XdmNode> step) =>
        (step ?? throw new ArgumentNullException(nameof(step))).Invoke(this);

    /// <summary>The nodes on an axis from this node.</summary>
    /// <param name="axis">The axis.</param>
    public IEnumerable<XdmNode> EnumerableOverAxis(XdmAxis axis)
    {
        using var iter = EnumerateAxis(axis);
        var nodes = new List<XdmNode>();
        while (iter.MoveNext())
        {
            nodes.Add(iter.Current);
        }
        return nodes;
    }

    /// <summary>The nodes on an axis from this node.</summary>
    /// <param name="axis">The axis.</param>
    public XdmSequenceIterator<XdmNode> EnumerateAxis(XdmAxis axis)
    {
        var @base = Navigator.IterateAxis(UnderlyingNode, axis.AxisNumber(), AnyXNodeType.Instance);
        return XdmSequenceIterator<XdmNode>.OfNodes(@base);
    }

    /// <summary>
    /// The nodes on an axis from this node with a name: attributes on the attribute axis,
    /// namespace nodes on the namespace axis, and elements on the others.
    /// </summary>
    /// <param name="axis">The axis.</param>
    /// <param name="name">The name.</param>
    public XdmSequenceIterator<XdmNode> EnumerateAxis(XdmAxis axis, QName name)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        var kind = axis switch
        {
            XdmAxis.Attribute => SaxonType.Attribute,
            XdmAxis.Namespace => SaxonType.Namespace,
            _ => SaxonType.Element,
        };
        var node = UnderlyingNode;
        var test = NamedXNodeType.Make(kind, name.NamespaceUri, name.LocalName, node.Configuration);
        var @base = Navigator.IterateAxis(node, axis.AxisNumber(), test);
        return XdmSequenceIterator<XdmNode>.OfNodes(@base);
    }

    /// <summary>The node as a source, which an API method given it uses as it is, without
    /// parsing or copying.</summary>
    /// <returns>The source.</returns>
    public Source AsSource() => new NodeSource(UnderlyingNode);

    /// <summary>The node's parent, or null.</summary>
    public XdmNode? Parent => UnderlyingNode.Parent is INodeInfo p ? (XdmNode)Wrap(p) : null;

    /// <summary>The root of the node's tree.</summary>
    public XdmNode? Root => UnderlyingNode.Root is { } p ? (XdmNode)Wrap(p) : null;

    /// <summary>
    /// The outermost element: for a document node, its first child element, otherwise the
    /// outermost element ancestor-or-self; null if there's none.
    /// </summary>
    public XdmNode? OutermostElement =>
        NodeKind == XdmNodeKind.Document
            ? Select(Streams.Steps.Child("*")).FirstItem()
            : Select(Streams.Steps.AncestorOrSelf("*")).LastItem();

    /// <summary>The value of an attribute of this node, or null if it hasn't one.</summary>
    /// <param name="name">The attribute's name.</param>
    public string? GetAttributeValue(QName name)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        var sq = name.StructuredQName;
        return UnderlyingNode.GetAttributeValue(sq.NamespaceUri, sq.LocalPart);
    }

    /// <summary>The value of an attribute in no namespace, or null if the node hasn't one (Java <c>attribute</c>).</summary>
    /// <param name="name">The attribute's local name.</param>
    public string? GetAttributeValue(string name) => UnderlyingNode.GetAttributeValue(NamespaceUri.Null, name);

    /// <summary>The node's kind as a System.Xml node type (<see cref="XmlNodeType.None"/> for a namespace node).</summary>
    public XmlNodeType NodeType => NodeKind.XmlNodeType;

    /// <summary>The node serialized as XML, as <see cref="XdmValue.ToString"/> gives it.</summary>
    public string OuterXml => ToString();

    /// <summary>The underlying node: <see cref="UnderlyingNode"/>.</summary>
    internal INodeInfo Implementation => UnderlyingNode;

    /// <summary>The node's base URI, or null.</summary>
    /// <exception cref="InvalidOperationException">The base URI isn't a valid URI.</exception>
    public Uri? BaseUri
    {
        get
        {
            var uri = UnderlyingNode.BaseUri;
            if (uri is null)
            {
                return null;
            }
            try
            {
                return new Uri(uri, UriKind.RelativeOrAbsolute);
            }
            catch (UriFormatException e)
            {
                throw new InvalidOperationException("baseURI", e);
            }
        }
    }

    /// <summary>The URI of the node's document (its system ID), or null.</summary>
    /// <exception cref="InvalidOperationException">The URI isn't valid.</exception>
    public Uri? DocumentUri
    {
        get
        {
            var systemId = UnderlyingNode.SystemId;
            if (string.IsNullOrEmpty(systemId))
            {
                return null;
            }
            try
            {
                return new Uri(systemId, UriKind.RelativeOrAbsolute);
            }
            catch (UriFormatException e)
            {
                throw new InvalidOperationException("documentURI", e);
            }
        }
    }

    /// <summary>The System.Xml DOM node this node wraps (<see cref="DocumentBuilder.Wrap(XmlDocument)"/>),
    /// or null if it doesn't wrap one. (New in the port, as SaxonCS has it.)</summary>
    /// <returns>The DOM node, or null.</returns>
    public XmlNode? GetUnderlyingXmlNode() => (UnderlyingNode as Sagain.Dom.DomNodeWrapper)?.UnderlyingXmlNode;

    /// <summary>The System.Xml DOM node this node wraps, or null: SaxonCS's older name for
    /// <see cref="GetUnderlyingXmlNode"/>.</summary>
    /// <returns>The DOM node, or null.</returns>
    [Obsolete("Use GetUnderlyingXmlNode().")]
#pragma warning disable CA1707, IDE1006 // SaxonCS's name
    public XmlNode? getUnderlyingXmlNode() => GetUnderlyingXmlNode();
#pragma warning restore CA1707, IDE1006

    /// <summary>The LINQ to XML node this node wraps (<see cref="DocumentBuilder.Wrap(XDocument)"/>),
    /// or null if it doesn't wrap one, or wraps an attribute, which isn't an
    /// <see cref="XNode"/>. (New in the port, as SaxonCS has it.)</summary>
    /// <returns>The LINQ to XML node, or null.</returns>
    public XNode? GetUnderlyingXNode() => (UnderlyingNode as Sagain.Linq.XObjectWrapper)?.UnderlyingXObject as XNode;

    /// <summary>
    /// Writes the node to a System.Xml <see cref="XmlWriter"/>, as events: a document node as its
    /// children, an element with its attributes, namespaces and descendants. The writer is flushed
    /// but not closed. (New in the port, as SaxonCS has it.)
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <exception cref="SaxonApiException">The writer rejects what it is given.</exception>
    public void WriteTo(XmlWriter writer)
    {
        if (writer is null)
        {
            throw new ArgumentNullException(nameof(writer));
        }
        var node = UnderlyingNode;
        var receiver = new XmlWriterReceiver(node.Configuration.MakePipelineConfiguration(), writer, false);
        try
        {
            receiver.Open();
            node.Copy(receiver, CopyOptions.AllNamespaces, Loc.None);
            receiver.Close();
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <inheritdoc/>
    public override int GetHashCode() => UnderlyingNode.GetHashCode();

    /// <summary>Whether two values are the same node.</summary>
    public override bool Equals(object? obj) => obj is XdmNode other && UnderlyingNode.Equals(other.UnderlyingNode);
}
