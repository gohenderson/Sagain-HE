// Ported from net/sf/saxon/pattern/NodeTestPattern.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Trace;
using Sagain.Type;

namespace Sagain.Pattern;

/// <summary>A pattern that is a node test alone, such as <c>para</c> or <c>text()</c>.</summary>
/// <remarks>Saxon-HE has no schemas, so <see cref="MatchPattern.ConvertToTypedPattern"/> is the base
/// class's; the Java's version for a schema-aware mode is left out.</remarks>
internal class NodeTestPattern : MatchPattern
{
    /// <summary>Creates the pattern.</summary>
    /// <param name="test">The node test.</param>
    public NodeTestPattern(INodeTest test)
    {
        NodeTest = test;
        SetPriority(test.DefaultPriority);
    }

    /// <summary>The node test.</summary>
    public INodeTest NodeTest { get; }

    /// <inheritdoc/>
    public override bool Matches(IItem item, IXPathContext context) => item is INodeInfo node && NodeTest.Test(node);

    /// <inheritdoc/>
    public override IItemType ItemType => NodeTest.ItemType;

    /// <inheritdoc/>
    public override UType UType => NodeTest.UType;

    /// <inheritdoc/>
    public override int GetFingerprint(int nodeKind) =>
        NodeTest is INamedXNodePredicate fpTest ? fpTest.RequiredFingerprint : -1;

    /// <inheritdoc/>
    public override string Reconstruct() => NodeTest.ToString()!;

    /// <inheritdoc/>
    public override string ToShortString() => NodeTest.ToShortString();

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is NodeTestPattern ntp && ntp.NodeTest.Equals(NodeTest);

    /// <inheritdoc/>
    protected override int ComputeHashCode() => 0x7aeffea8 ^ NodeTest.GetHashCode();

    /// <inheritdoc/>
    public override MatchPattern CopyPattern(RebindingMap rebindings)
    {
        var n = new NodeTestPattern(NodeTest);
        n.SetPriority(DefaultPriority);
        ExpressionTool.CopyLocationInfo(this, n);
        n.OriginalText = OriginalText;
        return n;
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("p.nodeTest");
        output.EmitAttribute("test", AlphaCode.FromItemType(NodeTest.ItemType));
        output.EndElement();
    }
}
