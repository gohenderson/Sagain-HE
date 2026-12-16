// Ported from net/sf/saxon/pattern/UnionPattern.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Type;

namespace Sagain.Pattern;

/// <summary>The pattern <c>P1 | P2</c>, which matches what either operand matches.</summary>
internal class UnionPattern : VennPattern
{
    /// <summary>Creates the pattern.</summary>
    /// <param name="p1">The first operand.</param>
    /// <param name="p2">The second operand.</param>
    public UnionPattern(MatchPattern p1, MatchPattern p2)
        : base(p1, p2) =>
        SetPriority(Math.Max(p1.DefaultPriority, p2.DefaultPriority));

    /// <inheritdoc/>
    public override IItemType ItemType => SaxonType.GetCommonSuperType(P1.ItemType, P2.ItemType);

    /// <inheritdoc/>
    public override UType UType => P1.UType.Union(P2.UType);

    /// <inheritdoc/>
    public override bool Matches(IItem item, IXPathContext context) =>
        P1.Matches(item, context) || P2.Matches(item, context);

    /// <inheritdoc/>
    public override bool MatchesBeneathAnchor(INodeInfo node, INodeInfo? anchor, IXPathContext context) =>
        P1.MatchesBeneathAnchor(node, anchor, context) || P2.MatchesBeneathAnchor(node, anchor, context);

    /// <inheritdoc/>
    public override MatchPattern ConvertToTypedPattern(string val)
    {
        var np1 = P1.ConvertToTypedPattern(val);
        var np2 = P2.ConvertToTypedPattern(val);
        if (ReferenceEquals(P1, np1) && ReferenceEquals(P2, np2))
        {
            return this;
        }
        np1.SetRetainedStaticContext(P1.RetainedStaticContext);
        np2.SetRetainedStaticContext(P2.RetainedStaticContext);
        return new UnionPattern(np1, np2);
    }

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) => other is UnionPattern u && HasSameComponents(u);

    /// <inheritdoc/>
    protected override int ComputeHashCode() => 0x3bd723a6 ^ P1.GetHashCode() ^ P2.GetHashCode();

    /// <inheritdoc/>
    protected override string OperatorName => "union";

    /// <inheritdoc/>
    public override MatchPattern CopyPattern(RebindingMap rebindings)
    {
        var n = new UnionPattern(P1.CopyPattern(rebindings), P2.CopyPattern(rebindings));
        n.SetPriority(DefaultPriority);
        ExpressionTool.CopyLocationInfo(this, n);
        n.OriginalText = OriginalText;
        return n;
    }
}
