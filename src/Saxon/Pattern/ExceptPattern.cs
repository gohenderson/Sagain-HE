// Ported from net/sf/saxon/pattern/ExceptPattern.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Type;

namespace Sagain.Pattern;

/// <summary>The pattern <c>P1 except P2</c>, which matches what the first operand matches and the second doesn't.</summary>
internal class ExceptPattern : VennPattern
{
    /// <summary>Creates the pattern.</summary>
    /// <param name="p1">The first operand.</param>
    /// <param name="p2">The second operand.</param>
    public ExceptPattern(MatchPattern p1, MatchPattern p2)
        : base(p1, p2)
    {
    }

    /// <inheritdoc/>
    public override IItemType ItemType => P1.ItemType;

    /// <inheritdoc/>
    public override UType UType => P1.UType;

    /// <inheritdoc/>
    public override double DefaultPriority => P1.DefaultPriority;

    /// <inheritdoc/>
    public override bool Matches(IItem item, IXPathContext context) =>
        P1.Matches(item, context) && !P2.Matches(item, context);

    /// <inheritdoc/>
    public override bool MatchesBeneathAnchor(INodeInfo node, INodeInfo? anchor, IXPathContext context) =>
        P1.MatchesBeneathAnchor(node, anchor, context) && !P2.MatchesBeneathAnchor(node, anchor, context);

    /// <inheritdoc/>
    public override MatchPattern ConvertToTypedPattern(string val)
    {
        var np1 = P1.ConvertToTypedPattern(val);
        var np2 = P2.ConvertToTypedPattern(val);
        return ReferenceEquals(P1, np1) && ReferenceEquals(P2, np2) ? this : new ExceptPattern(np1, np2);
    }

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) => other is ExceptPattern p && HasSameComponents(p);

    /// <inheritdoc/>
    protected override int ComputeHashCode() => 0x7bd7dfa6 ^ P1.GetHashCode() ^ P2.GetHashCode();

    /// <inheritdoc/>
    protected override string OperatorName => "except";

    /// <inheritdoc/>
    public override MatchPattern CopyPattern(RebindingMap rebindings)
    {
        var n = new ExceptPattern(P1.CopyPattern(rebindings), P2.CopyPattern(rebindings));
        ExpressionTool.CopyLocationInfo(this, n);
        n.OriginalText = OriginalText;
        return n;
    }
}
