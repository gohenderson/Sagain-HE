// Ported from net/sf/saxon/pattern/nodetest/NodeTestStar.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Pattern.QName;
using Sagain.Type;
using Sagain.Type.GNode;

namespace Sagain.Pattern.NodeTest;

/// <summary>
/// The node test <c>*</c>: on an XML tree it matches nodes of the axis's principal node kind;
/// it matches any JNode.
/// </summary>
/// <remarks>
/// JNodes aren't ported, so <see cref="Test"/> treats any node that isn't an XML node
/// (<see cref="INodeInfo"/>) as a JNode, and <see cref="ItemType"/> is a choice of the node
/// kind alone, without <c>jnode()</c>.
/// </remarks>
internal sealed class NodeTestStar : INodeTest
{
    /// <summary>Creates the test for an axis whose principal node kind is given.</summary>
    /// <param name="defaultNodeKind">The principal node kind, such as <see cref="SaxonType.Element"/>.</param>
    public NodeTestStar(int defaultNodeKind)
    {
        DefaultNodeKind = defaultNodeKind;
    }

    /// <summary>The principal node kind of the axis.</summary>
    public int DefaultNodeKind { get; }

    /// <inheritdoc/>
    public double DefaultPriority => -0.5;

    /// <inheritdoc/>
    public IQNameTest QNameTest => AnyQNameTest.Instance;

    /// <inheritdoc/>
    public INodeTest AsXNodeTest(Configuration config) => NodeKindType.Of(DefaultNodeKind);

    /// <inheritdoc/>
    public bool Test(IGNode node)
    {
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        return node is not INodeInfo || node.NodeKind == DefaultNodeKind;
    }

    /// <inheritdoc/>
    public IItemType ItemType => ChoiceItemType.Of(NodeKindType.Of(DefaultNodeKind));

    /// <inheritdoc/>
    public override string ToString() => "*";

    /// <inheritdoc/>
    public UType UType => UType.GNode;

    /// <inheritdoc/>
    public bool IsNillable => true;

    /// <inheritdoc/>
    public string? ExplainMismatch(IItem item) => null;

    /// <inheritdoc/>
    public string ToShortString() => ToString();

    /// <inheritdoc/>
    public string Export() => AlphaCode.FromItemType(ItemType);
}
