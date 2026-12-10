// Ported from net/sf/saxon/s9api/ItemType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Type;

namespace Saxon.Api;

/// <summary>The item type <c>item()</c>.</summary>
/// <remarks>The Java's <c>ItemType.ANY_ITEM</c>, as a class of its own as in SaxonCS's published API.</remarks>
public sealed class XdmAnyItemType : XdmItemType
{
    /// <summary>The item type <c>item()</c>.</summary>
    public static readonly XdmAnyItemType Instance = new();

    private XdmAnyItemType()
        : base(AnyItemType.Instance)
    {
    }

    /// <inheritdoc/>
    public override bool Matches(XdmItem item) => item is not null;

    /// <inheritdoc/>
    public override bool Subsumes(XdmItemType other) => other is not null;
}
