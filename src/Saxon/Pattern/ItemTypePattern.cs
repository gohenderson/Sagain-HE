// Ported from net/sf/saxon/pattern/ItemTypePattern.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Type;

namespace Sagain.Pattern;

/// <summary>A pattern that matches the items of an item type (XSLT 3.0's <c>~type</c>, and patterns that can match nothing).</summary>
internal class ItemTypePattern : MatchPattern
{
    /// <summary>Creates the pattern.</summary>
    /// <param name="test">The item type.</param>
    public ItemTypePattern(IItemType test)
    {
        ItemType = test;
        SetPriority(test.DefaultPriority);
    }

    /// <inheritdoc/>
    public override bool Matches(IItem item, IXPathContext context) => ItemType.Matches(item);

    /// <inheritdoc/>
    public override IItemType ItemType { get; }

    /// <inheritdoc/>
    public override UType UType => ItemType.UType;

    /// <inheritdoc/>
    public override string Reconstruct() => ItemType.ToString()!;

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is ItemTypePattern itp && itp.ItemType.Equals(ItemType);

    /// <inheritdoc/>
    protected override int ComputeHashCode() => 0x7a83d1a8 ^ ItemType.GetHashCode();

    /// <inheritdoc/>
    public override MatchPattern CopyPattern(RebindingMap rebindings)
    {
        var n = new ItemTypePattern(ItemType);
        ExpressionTool.CopyLocationInfo(this, n);
        n.OriginalText = OriginalText;
        return n;
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("p.nodeTest");
        output.EmitAttribute("test", AlphaCode.FromItemType(ItemType));
        output.EmitAttribute("flags", "t");
        output.EndElement();
    }
}
