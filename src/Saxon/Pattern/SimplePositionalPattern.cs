// Ported from net/sf/saxon/pattern/SimplePositionalPattern.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Trace;
using Sagain.Tree.Util;
using Sagain.Type;

namespace Sagain.Pattern;

/// <summary>A pattern <c>T[N]</c>, a node test on the child axis with a constant integer position, such as <c>para[1]</c>.</summary>
internal sealed class SimplePositionalPattern : MatchPattern
{
    /// <summary>Creates the pattern.</summary>
    /// <param name="nodeTest">The node test.</param>
    /// <param name="position">The position.</param>
    public SimplePositionalPattern(INodeTest nodeTest, int position)
    {
        NodeTest = nodeTest;
        Position = position;
    }

    /// <summary>The position.</summary>
    public int Position { get; }

    /// <summary>The node test.</summary>
    public INodeTest NodeTest { get; }

    /// <inheritdoc/>
    public override bool Matches(IItem item, IXPathContext context) =>
        item is INodeInfo node && MatchesBeneathAnchor(node, null, context);

    /// <inheritdoc/>
    public override UType UType => NodeTest.UType;

    /// <inheritdoc/>
    public override int GetFingerprint(int nodeKind) =>
        NodeTest is INamedXNodePredicate p ? p.RequiredFingerprint : -1;

    /// <inheritdoc/>
    public override IItemType ItemType => NodeTest.ItemType;

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is SimplePositionalPattern spp && NodeTest.Equals(spp.NodeTest) && Position == spp.Position;

    /// <inheritdoc/>
    protected override int ComputeHashCode() => NodeTest.GetHashCode() ^ (Position << 3);

    /// <inheritdoc/>
    public override bool IsMotionless => false;

    /// <inheritdoc/>
    public override bool MatchesBeneathAnchor(INodeInfo node, INodeInfo? anchor, IXPathContext context)
    {
        if (!NodeTest.Test(node))
        {
            return false;
        }
        if (anchor is not null && !ReferenceEquals(node.Parent, anchor))
        {
            return false;
        }
        return Position == Navigator.GetSiblingPosition(node, NodeTest, Position);
    }

    /// <inheritdoc/>
    public override MatchPattern CopyPattern(RebindingMap rebindings)
    {
        var n = new SimplePositionalPattern(NodeTest, Position);
        ExpressionTool.CopyLocationInfo(this, n);
        n.OriginalText = OriginalText;
        return n;
    }

    /// <inheritdoc/>
    public override string Reconstruct() => NodeTest + "[" + Position + "]";

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("p.simPos");
        output.EmitAttribute("test", AlphaCode.FromItemType(ItemType));
        output.EmitAttribute("pos", Position);
        output.EndElement();
    }
}
