// Ported from net/sf/saxon/s9api/ConstructedItemType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon;
using Saxon.Lib;
using Saxon.Type;

namespace Sagain.Api;

/// <summary>An item type made by an <see cref="ItemTypeFactory"/>, over any underlying item type.</summary>
internal sealed class ConstructedItemType : XdmItemType
{
    public ConstructedItemType(IItemType underlyingType, Configuration config)
        : base(underlyingType ?? throw new ArgumentNullException(nameof(underlyingType)))
    {
        Configuration = config ?? throw new ArgumentNullException(nameof(config));
    }

    internal override ConversionRules ConversionRules => Configuration.ConversionRules;

    public override bool Matches(XdmItem item) => underlyingType.Matches(item.UnderlyingValue);

    public override bool Subsumes(XdmItemType other) =>
        Configuration.TypeHierarchy.IsSubType(other.UnderlyingItemType, underlyingType);

    internal override IItemType UnderlyingItemType => underlyingType;

    public Configuration Configuration { get; }
}
