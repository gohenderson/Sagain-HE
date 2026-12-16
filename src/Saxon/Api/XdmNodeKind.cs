// Ported from net/sf/saxon/s9api/XdmNodeKind.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Xml;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Type;
using Sagain.Type.GNode;

namespace Sagain.Api;

/// <summary>A kind of node, which is also the item type that matches nodes of that kind.</summary>
/// <remarks>
/// The Java's <c>XdmNodeKind</c> is an enum, and its node-kind item types are <c>ItemType</c>
/// constants (<c>ELEMENT_NODE</c> and so on); as in SaxonCS's published API, here they are one
/// class, an <see cref="XdmItemType"/> with an instance for each kind. Compare kinds with
/// <c>==</c> (there is one instance of each).
/// </remarks>
public sealed class XdmNodeKind : XdmItemType
{
    private readonly UType _uType;

    private XdmNodeKind(NodeKindType type, int kind, UType uType)
        : base(type)
    {
        Kind = kind;
        _uType = uType;
    }

    /// <summary>A document node.</summary>
    public static readonly XdmNodeKind Document = new(NodeKindType.Document, SaxonType.Document, UType.Document);

    /// <summary>An element node.</summary>
    public static readonly XdmNodeKind Element = new(NodeKindType.Element, SaxonType.Element, UType.Element);

    /// <summary>An attribute node.</summary>
    public static readonly XdmNodeKind Attribute = new(NodeKindType.Attribute, SaxonType.Attribute, UType.Attribute);

    /// <summary>A text node.</summary>
    public static readonly XdmNodeKind Text = new(NodeKindType.Text, SaxonType.Text, UType.Text);

    /// <summary>A comment node.</summary>
    public static readonly XdmNodeKind Comment = new(NodeKindType.Comment, SaxonType.Comment, UType.Comment);

    /// <summary>A processing instruction node.</summary>
    public static readonly XdmNodeKind ProcessingInstruction =
        new(NodeKindType.ProcessingInstruction, SaxonType.ProcessingInstruction, UType.Pi);

    /// <summary>A namespace node.</summary>
    public static readonly XdmNodeKind Namespace = new(NodeKindType.Namespace, SaxonType.Namespace, UType.Namespace);

    /// <summary>The node kind's number in <see cref="SaxonType"/>.</summary>
    internal int Kind { get; }

    /// <summary>The kind of a node.</summary>
    /// <param name="node">The node.</param>
    public static XdmNodeKind ForNode(XdmNode node) =>
        ForKind((node ?? throw new ArgumentNullException(nameof(node))).UnderlyingNode.NodeKind);

    /// <summary>The node kind for a <see cref="SaxonType"/> number.</summary>
    internal static XdmNodeKind ForKind(int kind) => kind switch
    {
        SaxonType.Document => Document,
        SaxonType.Element => Element,
        SaxonType.Attribute => Attribute,
        SaxonType.Text => Text,
        SaxonType.Comment => Comment,
        SaxonType.ProcessingInstruction => ProcessingInstruction,
        SaxonType.Namespace => Namespace,
        _ => throw new ArgumentException("Unknown node kind " + kind, nameof(kind)),
    };

    /// <summary>The node kind for a System.Xml node type.</summary>
    /// <param name="type">
    /// The node type: a document, element, attribute, text (CDATA and whitespace too), comment or
    /// processing instruction.
    /// </param>
    /// <exception cref="ArgumentException">Another node type, which XDM hasn't got.</exception>
    public static XdmNodeKind ForNodeType(XmlNodeType type) => type switch
    {
        XmlNodeType.Document => Document,
        XmlNodeType.Element => Element,
        XmlNodeType.Attribute => Attribute,
        XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace => Text,
        XmlNodeType.Comment => Comment,
        XmlNodeType.ProcessingInstruction => ProcessingInstruction,
        _ => throw new ArgumentException("XDM has no node kind for " + type, nameof(type)),
    };

    /// <summary>The System.Xml node type for this kind (<see cref="XmlNodeType.None"/> for a namespace node).</summary>
    internal XmlNodeType XmlNodeType => Kind switch
    {
        SaxonType.Document => XmlNodeType.Document,
        SaxonType.Element => XmlNodeType.Element,
        SaxonType.Attribute => XmlNodeType.Attribute,
        SaxonType.Text => XmlNodeType.Text,
        SaxonType.Comment => XmlNodeType.Comment,
        SaxonType.ProcessingInstruction => XmlNodeType.ProcessingInstruction,
        _ => XmlNodeType.None,
    };

    /// <inheritdoc/>
    public override bool Matches(XdmItem item) => item?.UnderlyingValue is INodeInfo node && node.NodeKind == Kind;

    /// <inheritdoc/>
    public override bool Subsumes(XdmItemType other) =>
        (other ?? throw new ArgumentNullException(nameof(other))).UnderlyingItemType.UType.Equals(_uType);
}
