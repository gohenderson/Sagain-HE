// Ported from net/sf/saxon/s9api/SequenceType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Value;

namespace Sagain.Api;

/// <summary>A sequence type: an item type and an occurrence indicator.</summary>
/// <remarks>
/// The Java's <c>s9api.SequenceType</c>, named and shaped as in SaxonCS's published API: the
/// occurrence indicator is a <see cref="char"/> (<see cref="ONE"/>, <see cref="ZERO_OR_ONE"/>,
/// <see cref="ZERO_OR_MORE"/>, <see cref="ONE_OR_MORE"/> or <see cref="ZERO"/>), and
/// <see cref="MakeSequenceType"/> also takes the Java's <see cref="Api.OccurrenceIndicator"/>.
/// </remarks>
public sealed class XdmSequenceType : IEquatable<XdmSequenceType>
{
#pragma warning disable CA1707, IDE1006 // Named as in SaxonCS
    /// <summary>The occurrence indicator for exactly one item (a space).</summary>
    public const char ONE = ' ';

    /// <summary>The occurrence indicator for zero or one item.</summary>
    public const char ZERO_OR_ONE = '?';

    /// <summary>The occurrence indicator for any number of items.</summary>
    public const char ZERO_OR_MORE = '*';

    /// <summary>The occurrence indicator for one or more items.</summary>
    public const char ONE_OR_MORE = '+';

    /// <summary>The occurrence indicator for the empty sequence.</summary>
    public const char ZERO = '0';
#pragma warning restore CA1707, IDE1006

    /// <summary><c>item()*</c>.</summary>
    public static readonly XdmSequenceType AnySequenceType = new(XdmAnyItemType.Instance, Api.OccurrenceIndicator.ZeroOrMore);

    /// <summary><c>item()*</c>: <see cref="AnySequenceType"/>.</summary>
    public static readonly XdmSequenceType Any = AnySequenceType;

    /// <summary><c>empty-sequence()</c>.</summary>
    public static readonly XdmSequenceType Empty = new(XdmItemType.Error, Api.OccurrenceIndicator.Zero);

    private XdmSequenceType(XdmItemType itemType, OccurrenceIndicator occurrenceIndicator)
    {
        ItemType = itemType;
        Occurrence = occurrenceIndicator;
    }

    /// <summary>A sequence type.</summary>
    /// <param name="itemType">The item type.</param>
    /// <param name="indicator">
    /// The occurrence indicator: <see cref="ONE"/>, <see cref="ZERO_OR_ONE"/>,
    /// <see cref="ZERO_OR_MORE"/>, <see cref="ONE_OR_MORE"/> or <see cref="ZERO"/>.
    /// </param>
    /// <exception cref="ArgumentException">The indicator isn't one of those.</exception>
    public XdmSequenceType(XdmItemType itemType, char indicator)
        : this(itemType ?? throw new ArgumentNullException(nameof(itemType)), FromChar(indicator))
    {
    }

    private static OccurrenceIndicator FromChar(char indicator) => indicator switch
    {
        ONE => Api.OccurrenceIndicator.One,
        ZERO_OR_ONE => Api.OccurrenceIndicator.ZeroOrOne,
        ZERO_OR_MORE => Api.OccurrenceIndicator.ZeroOrMore,
        ONE_OR_MORE => Api.OccurrenceIndicator.OneOrMore,
        ZERO or '\u00B0' => Api.OccurrenceIndicator.Zero,
        _ => throw new ArgumentException("Unknown occurrence indicator '" + indicator + "'", nameof(indicator)),
    };

    private static char ToChar(OccurrenceIndicator indicator) => indicator switch
    {
        Api.OccurrenceIndicator.One => ONE,
        Api.OccurrenceIndicator.ZeroOrOne => ZERO_OR_ONE,
        Api.OccurrenceIndicator.ZeroOrMore => ZERO_OR_MORE,
        Api.OccurrenceIndicator.OneOrMore => ONE_OR_MORE,
        _ => ZERO,
    };

    /// <summary>A sequence type.</summary>
    /// <param name="itemType">The item type.</param>
    /// <param name="occurrenceIndicator">The occurrence indicator.</param>
    public static XdmSequenceType MakeSequenceType(XdmItemType itemType, OccurrenceIndicator occurrenceIndicator) =>
        new(itemType ?? throw new ArgumentNullException(nameof(itemType)), occurrenceIndicator);

    /// <summary>The item type.</summary>
    public XdmItemType ItemType { get; }

    /// <summary>
    /// The occurrence indicator: <see cref="ONE"/>, <see cref="ZERO_OR_ONE"/>,
    /// <see cref="ZERO_OR_MORE"/>, <see cref="ONE_OR_MORE"/> or <see cref="ZERO"/>.
    /// </summary>
    public char OccurrenceIndicator => ToChar(Occurrence);

    /// <summary>The occurrence indicator, as the Java's enum.</summary>
    public OccurrenceIndicator Occurrence { get; }

    /// <summary>Whether a value matches this type.</summary>
    /// <param name="value">The value.</param>
    public bool Matches(XdmValue value) => (value ?? throw new ArgumentNullException(nameof(value))).Matches(this);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as XdmSequenceType);

    /// <summary>Whether two sequence types have the same item type and occurrence indicator.</summary>
    public bool Equals(XdmSequenceType? other) =>
        other is not null && other.Occurrence == Occurrence && other.ItemType.Equals(ItemType);

    /// <inheritdoc/>
    public override int GetHashCode() => ItemType.GetHashCode() ^ ((int)Occurrence << 17);

    /// <summary>The sequence type as in XPath, such as <c>xs:integer?</c>.</summary>
    public override string ToString() =>
        Occurrence == Api.OccurrenceIndicator.Zero ? "empty-sequence()" : ItemType + Occurrence.ToDisplayString();

    /// <summary>The underlying sequence type.</summary>
    internal SequenceType UnderlyingSequenceType =>
        SequenceType.MakeSequenceType(ItemType.UnderlyingItemType,
            Cardinality.StaticPropertyFromOccurrenceIndicator(Occurrence));

    /// <summary>A sequence type from an underlying one.</summary>
    /// <param name="processor">The processor.</param>
    /// <param name="st">The underlying sequence type.</param>
    internal static XdmSequenceType FromUnderlyingSequenceType(Processor processor, SequenceType st)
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
