// Ported from net/sf/saxon/type/gnode/NodeKindType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Pattern.QName;
using Sagain.Trans;
using Sagain.Tree.Tiny;

namespace Sagain.Type.GNode;

/// <summary>
/// A node test that matches every node of one kind: <c>element()</c>, <c>text()</c>,
/// <c>document-node()</c> and so on. (Java <c>NodeKindType</c>.)
/// </summary>
/// <remarks>
/// Instances made by <see cref="Of"/> equal the shared ones of the same kind.
/// </remarks>
internal class NodeKindType : XNodeType, IEquatable<NodeKindType>, INodeVectorMatchMaker
{
    /// <summary><c>document-node()</c>.</summary>
    public static readonly NodeKindType Document = new(SaxonType.Document);

    /// <summary><c>element()</c>.</summary>
    public static readonly NodeKindType Element = new(SaxonType.Element);

    /// <summary><c>attribute()</c>.</summary>
    public static readonly NodeKindType Attribute = new(SaxonType.Attribute);

    /// <summary><c>text()</c>.</summary>
    public static readonly NodeKindType Text = new(SaxonType.Text);

    /// <summary><c>comment()</c>.</summary>
    public static readonly NodeKindType Comment = new(SaxonType.Comment);

    /// <summary><c>processing-instruction()</c>.</summary>
    public static readonly NodeKindType ProcessingInstruction = new(SaxonType.ProcessingInstruction);

    /// <summary><c>namespace-node()</c>.</summary>
    public static readonly NodeKindType Namespace = new(SaxonType.Namespace);

    private readonly int _kind;
    private readonly UType _uType;

    private NodeKindType(int nodeKind)
    {
        _kind = nodeKind;
        _uType = UType.FromTypeCode(nodeKind);
    }

    /// <summary>Tests a node of a tiny tree by its number: whether it's of this kind.</summary>
    /// <param name="tree">The tree.</param>
    public Predicate<int> GetMatcher(INodeVectorTree tree)
    {
        if (tree is null)
        {
            throw new ArgumentNullException(nameof(tree));
        }
        return nodeNr => (tree.GetNodeKind(nodeNr) & 0x0f) == _kind;
    }

    /// <summary><see cref="Om.Genre.XNode"/>.</summary>
    public override Genre Genre => Genre.XNode;

    /// <summary>A new test for nodes of a kind.</summary>
    /// <param name="nodeKind">The node kind, such as <see cref="SaxonType.Element"/>.</param>
    /// <exception cref="ArgumentException">It isn't a node kind.</exception>
    public static NodeKindType Of(int nodeKind) => new(nodeKind);

    /// <summary>The kind of node matched.</summary>
    public int NodeKind => _kind;

    /// <summary>Any name.</summary>
    public override IQNameTest AllowedNodeNames => AnyQNameTest.Instance;

    /// <summary>The UType of the node kind.</summary>
    public override UType UType => _uType;

    /// <summary>
    /// The shared test for a node kind; <see cref="AnyXNodeType"/> for
    /// <see cref="SaxonType.XNode"/>.
    /// </summary>
    /// <param name="kind">The node kind.</param>
    /// <exception cref="ArgumentException">It isn't a node kind.</exception>
    public static GNodeType MakeNodeKindTest(int kind) => kind switch
    {
        SaxonType.Document => Document,
        SaxonType.Element => Element,
        SaxonType.Attribute => Attribute,
        SaxonType.Comment => Comment,
        SaxonType.Text => Text,
        SaxonType.ProcessingInstruction => ProcessingInstruction,
        SaxonType.Namespace => Namespace,
        SaxonType.XNode => AnyXNodeType.Instance,
        _ => throw new ArgumentException("Unknown node kind " + kind + " in NodeKindTest", nameof(kind)),
    };

    /// <summary>True.</summary>
    public override bool IsAtomizable => true;

    /// <summary>Whether the item is an XML node of this kind.</summary>
    /// <param name="item">The item.</param>
    public override bool Matches(IItem item) => item is INodeInfo node && _kind == node.NodeKind;

    /// <summary>-0.5.</summary>
    public override double DefaultPriority => -0.5;

    /// <summary>The node kind.</summary>
    public override int PrimitiveType => _kind;

    /// <summary>
    /// The type of a matching node's typed value: xs:untypedAtomic for documents and text
    /// nodes, xs:string for comments, processing instructions and namespaces, and
    /// xs:anyAtomicType for elements and attributes.
    /// </summary>
    public override IPlainType AtomizedItemType => _kind switch
    {
        SaxonType.Document => BuiltInAtomicType.UntypedAtomic,
        SaxonType.Element => BuiltInAtomicType.AnyAtomic,
        SaxonType.Attribute => BuiltInAtomicType.AnyAtomic,
        SaxonType.Comment => BuiltInAtomicType.String,
        SaxonType.Text => BuiltInAtomicType.UntypedAtomic,
        SaxonType.ProcessingInstruction => BuiltInAtomicType.String,
        SaxonType.Namespace => BuiltInAtomicType.String,
        _ => throw new InvalidOperationException("Unknown node kind"),
    };

    /// <summary>The test as XPath writes it, such as <c>element()</c>.</summary>
    public override string ToString() => Describe(_kind);

    /// <summary>The node test for a kind as XPath writes it, such as <c>element()</c>; "** error **" for other numbers.</summary>
    /// <param name="kind">The node kind.</param>
    public static string Describe(int kind) => kind switch
    {
        SaxonType.Document => "document-node()",
        SaxonType.Element => "element()",
        SaxonType.Attribute => "attribute()",
        SaxonType.Comment => "comment()",
        SaxonType.Text => "text()",
        SaxonType.ProcessingInstruction => "processing-instruction()",
        SaxonType.Namespace => "namespace-node()",
        _ => "** error **",
    };

    /// <summary>The name of a node kind, such as "element"; "** error **" for other numbers.</summary>
    /// <param name="kind">The node kind.</param>
    public static string NodeKindName(int kind) => kind switch
    {
        SaxonType.Document => "document",
        SaxonType.Element => "element",
        SaxonType.Attribute => "attribute",
        SaxonType.Comment => "comment",
        SaxonType.Text => "text",
        SaxonType.ProcessingInstruction => "processing-instruction",
        SaxonType.Namespace => "namespace",
        _ => "** error **",
    };

    /// <summary>The node kind.</summary>
    public override int GetHashCode() => _kind;

    /// <summary>
    /// Whether <paramref name="obj"/> is a test for the same node kind. (The Java also asks a
    /// <see cref="NamedXNodeType"/>, which never says yes.)
    /// </summary>
    public override bool Equals(object? obj) => obj switch
    {
        NodeKindType k => Equals(k),
        NamedXNodeType t => t.Equals(this),
        _ => false,
    };

    /// <summary>Whether <paramref name="other"/> is a test for the same node kind.</summary>
    public bool Equals(NodeKindType? other) => other is not null && other._kind == _kind;

    /// <summary>
    /// Why the item doesn't match: it's a node of another kind, or not a node; null if it
    /// does match.
    /// </summary>
    /// <param name="item">The item.</param>
    public override string? ExplainMismatch(IItem item)
    {
        var explanation = base.ExplainMismatch(item);
        if (explanation is not null)
        {
            return explanation;
        }
        if (item is INodeInfo)
        {
            var actualKind = UType.GetUType(item);
            return UType.Overlaps(actualKind) ? null : "The supplied value is " + actualKind.ToStringWithIndefiniteArticle();
        }
        return "The supplied value is " + Err.DescribeGenre((item ?? throw new ArgumentNullException(nameof(item))).Genre);
    }

    /// <summary>The alphacode of the node kind: "NE", "NA", "NT", "NC", "NP", "ND" or "NN".</summary>
    public override string BasicAlphaCode => _kind switch
    {
        SaxonType.Element => "NE",
        SaxonType.Attribute => "NA",
        SaxonType.Text => "NT",
        SaxonType.Comment => "NC",
        SaxonType.ProcessingInstruction => "NP",
        SaxonType.Document => "ND",
        SaxonType.Namespace => "NN",
        _ => "*",
    };
}
