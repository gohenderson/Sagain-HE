// Ported from net/sf/saxon/pattern/AnchorPattern.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Type;
using Sagain.Type.GNode;

namespace Sagain.Pattern;

/// <summary>
/// The pattern <c>.</c> at the start of a relative path in a pattern, which matches only the
/// anchor node: used in <c>xsl:number</c> and streaming, never on its own.
/// </summary>
internal class AnchorPattern : MatchPattern
{
    /// <summary>The only instance. (Java <c>getInstance()</c>.)</summary>
    public static AnchorPattern Instance { get; } = new();

    /// <summary>Creates the pattern (use <see cref="Instance"/>).</summary>
    protected AnchorPattern()
    {
    }

    /// <inheritdoc/>
    public override UType UType => UType.ParentNodeKinds;

    /// <inheritdoc/>
    public override MatchPattern TypeCheckPattern(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo) => this;

    /// <inheritdoc/>
    public override bool MatchesBeneathAnchor(INodeInfo node, INodeInfo? anchor, IXPathContext context) =>
        anchor is null || ReferenceEquals(node, anchor) || node.Equals(anchor);

    /// <inheritdoc/>
    public override bool Matches(IItem item, IXPathContext context) =>
        throw new InvalidOperationException("An anchor pattern is matched only beneath an anchor");

    /// <inheritdoc/>
    public override IItemType ItemType => AnyXNodeType.Instance;

    /// <inheritdoc/>
    public override string Reconstruct() => ".";

    /// <inheritdoc/>
    public override MatchPattern CopyPattern(RebindingMap rebindings) => this;

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("p.anchor");
        output.EndElement();
    }
}
