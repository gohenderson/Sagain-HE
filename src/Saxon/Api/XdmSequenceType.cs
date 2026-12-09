// Ported from net/sf/saxon/s9api/SequenceType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Value;

namespace Saxon.Api;

/// <summary>A sequence type: an item type and an occurrence indicator.</summary>
/// <remarks>The Java's <c>s9api.SequenceType</c>, named as in Saxonica's .NET API.</remarks>
public sealed class XdmSequenceType : IEquatable<XdmSequenceType>
{
    /// <summary><c>item()*</c>.</summary>
    public static readonly XdmSequenceType Any = new(XdmItemType.AnyItem, OccurrenceIndicator.ZeroOrMore);

    /// <summary><c>empty-sequence()</c>.</summary>
    public static readonly XdmSequenceType Empty = new(XdmItemType.Error, OccurrenceIndicator.Zero);

    private XdmSequenceType(XdmItemType itemType, OccurrenceIndicator occurrenceIndicator)
    {
        ItemType = itemType;
        OccurrenceIndicator = occurrenceIndicator;
    }

    /// <summary>A sequence type.</summary>
    /// <param name="itemType">The item type.</param>
    /// <param name="occurrenceIndicator">The occurrence indicator.</param>
    public static XdmSequenceType MakeSequenceType(XdmItemType itemType, OccurrenceIndicator occurrenceIndicator) =>
        new(itemType ?? throw new ArgumentNullException(nameof(itemType)), occurrenceIndicator);

    /// <summary>The item type.</summary>
    public XdmItemType ItemType { get; }

    /// <summary>The occurrence indicator.</summary>
    public OccurrenceIndicator OccurrenceIndicator { get; }

    /// <summary>Whether a value matches this type.</summary>
    /// <param name="value">The value.</param>
    public bool Matches(XdmValue value) => (value ?? throw new ArgumentNullException(nameof(value))).Matches(this);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as XdmSequenceType);

    /// <summary>Whether two sequence types have the same item type and occurrence indicator.</summary>
    public bool Equals(XdmSequenceType? other) =>
        other is not null && other.OccurrenceIndicator == OccurrenceIndicator && other.ItemType.Equals(ItemType);

    /// <inheritdoc/>
    public override int GetHashCode() => ItemType.GetHashCode() ^ ((int)OccurrenceIndicator << 17);

    /// <summary>The underlying sequence type.</summary>
    public SequenceType UnderlyingSequenceType =>
        SequenceType.MakeSequenceType(ItemType.UnderlyingItemType,
            Cardinality.StaticPropertyFromOccurrenceIndicator(OccurrenceIndicator));

    /// <summary>A sequence type from an underlying one.</summary>
    /// <param name="processor">The processor.</param>
    /// <param name="st">The underlying sequence type.</param>
    public static XdmSequenceType FromUnderlyingSequenceType(Processor processor, SequenceType st)
    {
        if (st is null)
        {
            throw new ArgumentNullException(nameof(st));
        }
        var factory = new ItemTypeFactory(processor);
        var it = factory.ExposeItemType(st.PrimaryType);
        var oc = Cardinality.GetOccurrenceIndicatorForCardinality(st.Cardinality);
        return MakeSequenceType(it, oc);
    }
}
