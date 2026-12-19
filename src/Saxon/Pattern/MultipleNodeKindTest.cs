// Ported from net/sf/saxon/pattern/MultipleNodeKindTest.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Pattern.QName;
using Sagain.Type;

namespace Sagain.Pattern;

/// <summary>
/// A node test that matches nodes of any of several kinds, such as the nodes that can be
/// children (element, text, comment and processing instruction).
/// </summary>
internal sealed class MultipleNodeKindTest : INodeTest
{
    /// <summary>Nodes that can be parents: documents, elements and JNodes.</summary>
    public static readonly MultipleNodeKindTest ParentNode =
        new(UType.Document.Union(UType.Element).Union(UType.JNode));

    /// <summary>XML nodes that can be parents: documents and elements.</summary>
    public static readonly MultipleNodeKindTest ParentXNode = new(UType.Document.Union(UType.Element));

    /// <summary>Documents, elements and attributes.</summary>
    public static readonly MultipleNodeKindTest DocElemAttr =
        new(UType.Document.Union(UType.Element).Union(UType.Attribute));

    /// <summary>Nodes that can't have children.</summary>
    public static readonly MultipleNodeKindTest Leaf =
        new(UType.Text.Union(UType.Comment).Union(UType.Pi).Union(UType.Namespace).Union(UType.Attribute));

    /// <summary>Nodes that can be children: elements, text, comments and processing instructions.</summary>
    public static readonly MultipleNodeKindTest ChildNode =
        new(UType.Element.Union(UType.Text).Union(UType.Comment).Union(UType.Pi));

    private readonly UType _uType;
    private readonly int _nodeKindMask;

    /// <summary>Creates a test for the node kinds in a UType.</summary>
    /// <param name="u">The node kinds.</param>
    public MultipleNodeKindTest(UType u)
    {
        _uType = u ?? throw new ArgumentNullException(nameof(u));
        _nodeKindMask = KindBit(u, UType.Document, SaxonType.Document)
            | KindBit(u, UType.Element, SaxonType.Element)
            | KindBit(u, UType.Attribute, SaxonType.Attribute)
            | KindBit(u, UType.Text, SaxonType.Text)
            | KindBit(u, UType.Comment, SaxonType.Comment)
            | KindBit(u, UType.Pi, SaxonType.ProcessingInstruction)
            | KindBit(u, UType.Namespace, SaxonType.Namespace)
            | KindBit(u, UType.JNode, SaxonType.JNode);
    }

    private static int KindBit(UType u, UType kindUType, int kind) => kindUType.Overlaps(u) ? 1 << kind : 0;

    /// <inheritdoc/>
    public IItemType ItemType => ChoiceItemType.Of(_uType);

    /// <inheritdoc/>
    public INodeTest AsXNodeTest(Configuration config) => this;

    /// <inheritdoc/>
    public UType UType => _uType;

    /// <inheritdoc/>
    public IQNameTest QNameTest => AnyQNameTest.Instance;

    /// <inheritdoc/>
    public bool IsNillable => false;

    /// <inheritdoc/>
    public string? ExplainMismatch(IItem item) => null;

    /// <inheritdoc/>
    public bool Test(IGNode node)
    {
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        return (_nodeKindMask & (1 << node.NodeKind)) != 0;
    }

    /// <inheritdoc/>
    public double DefaultPriority => -0.5;

    /// <summary>The test as a choice of node kinds, such as <c>(element()|text())</c>.</summary>
    public override string ToString() => Format(t => t.ToString()!);

    /// <inheritdoc/>
    public string ToShortString() => _nodeKindMask == ChildNode._nodeKindMask ? "node()" : Format(t => t.ToString()!);

    private string Format(Func<IItemType, string> show)
    {
        var list = new List<PrimitiveUType>(_uType.Decompose());
        var fsb = new StringBuilder(64);
        if (list.Count == 1)
        {
            fsb.Append(show(UType.ToItemType(list[0])));
        }
        else
        {
            var first = true;
            foreach (var pu in list)
            {
                fsb.Append(first ? '(' : '|');
                first = false;
                fsb.Append(show(UType.ToItemType(pu)));
            }
            fsb.Append(')');
        }
        return fsb.ToString();
    }

    /// <inheritdoc/>
    public override int GetHashCode() => _uType.GetHashCode();

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is MultipleNodeKindTest other && _uType.Equals(other._uType);

    /// <inheritdoc/>
    public string Export() => AlphaCode.FromItemType(ItemType);
}
