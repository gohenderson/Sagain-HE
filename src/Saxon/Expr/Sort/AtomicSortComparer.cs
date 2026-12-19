// Ported from net/sf/saxon/expr/sort/AtomicSortComparer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>
/// Compares atomic values for sorting or grouping, where NaN is equal to NaN and comes before
/// every other value; values of types that can't be compared raise XPTY0004.
/// </summary>
internal class AtomicSortComparer : IAtomicComparer
{
    private readonly IStringCollator _collator;
    private readonly IXPathContext? _context;
    private readonly int _itemType;
    private readonly int _specVersion;

    /// <summary>
    /// A comparer for sorting or grouping (where NaN equals NaN), chosen by the primitive type of
    /// the values to compare.
    /// </summary>
    /// <param name="collator">The collation for strings; may be null if the values can't be strings.</param>
    /// <param name="itemType">The values' primitive type, as a <see cref="StandardNames"/> fingerprint.</param>
    /// <param name="specVersion">The XPath version (31 or 40).</param>
    /// <param name="context">The dynamic context (perhaps an <see cref="EarlyEvaluationContext"/>).</param>
    public static IAtomicComparer MakeSortComparer(IStringCollator? collator, int itemType, int specVersion, IXPathContext? context)
    {
        switch (itemType)
        {
            case StandardNames.XsString:
            case StandardNames.XsUntypedAtomic:
            case StandardNames.XsAnyUri:
                return collator is CodepointCollator
                    ? CodepointCollatingComparer.Instance
                    : new CollatingAtomicComparer(collator);
            case StandardNames.XsInteger:
            case StandardNames.XsDecimal:
                return DecimalSortComparer.Instance;
            case StandardNames.XsDouble:
            case StandardNames.XsFloat:
            case StandardNames.XsNumeric:
                return DoubleSortComparer.Instance;
            case StandardNames.XsDateTime:
            case StandardNames.XsDate:
            case StandardNames.XsTime:
                return new CalendarValueComparer(context);
            default:
                // use the general-purpose comparer that handles all types
                return new AtomicSortComparer(collator, itemType, specVersion, context);
        }
    }

    /// <summary>A general-purpose comparer.</summary>
    /// <param name="collator">The collation for strings; null for the code point collation.</param>
    /// <param name="itemType">The values' primitive type, as a <see cref="StandardNames"/> fingerprint.</param>
    /// <param name="specVersion">The XPath version (31 or 40).</param>
    /// <param name="context">The dynamic context.</param>
    protected AtomicSortComparer(IStringCollator? collator, int itemType, int specVersion, IXPathContext? context)
    {
        _collator = collator ?? CodepointCollator.Instance;
        _context = context;
        _itemType = itemType;
        _specVersion = specVersion;
    }

    /// <inheritdoc/>
    public IStringCollator? Collator => _collator;

    /// <inheritdoc/>
    public IAtomicComparer ProvideContext(IXPathContext context) =>
        new AtomicSortComparer(_collator, _itemType, _specVersion, context);

    /// <summary>The collation for strings.</summary>
    public IStringCollator StringCollator => _collator;

    /// <summary>The values' primitive type, as a <see cref="StandardNames"/> fingerprint.</summary>
    public int ItemType => _itemType;

    /// <summary>
    /// Compares two values: an empty value first, then NaN, then the rest by their
    /// <see cref="AtomicValue.GetXPathComparable"/> keys (strings by the collation).
    /// </summary>
    /// <param name="a">The first value, or null.</param>
    /// <param name="b">The second value, or null.</param>
    /// <exception cref="InvalidCastException">The values can't be compared (a <see cref="ComparisonException"/> carries XPTY0004).</exception>
    /// <exception cref="NoDynamicContextException">The comparison needs the implicit timezone, and the context can't give it.</exception>
    public int CompareAtomicValues(AtomicValue? a, AtomicValue? b)
    {
        if (a is null)
        {
            return b is null ? 0 : -1;
        }
        if (b is null)
        {
            return +1;
        }
        if (a.IsNaN)
        {
            return b.IsNaN ? 0 : -1;
        }
        if (b.IsNaN)
        {
            return +1;
        }
        if (a is StringValue && b is StringValue)
        {
            return _collator.CompareStrings(a.UnicodeStringValue, b.UnicodeStringValue);
        }
        var implicitTimezone = _context!.ImplicitTimezone;
        var ac = a.GetXPathComparable(_collator, implicitTimezone, _specVersion);
        var bc = b.GetXPathComparable(_collator, implicitTimezone, _specVersion);
        if (ac is null || bc is null)
        {
            return CompareNonComparables(a, b);
        }
        try
        {
            return ac.CompareTo(bc);
        }
        catch (InvalidCastException e) when (e is not ComparisonException)
        {
            var message = e.Message.StartsWith("Cannot compare", StringComparison.Ordinal)
                ? e.Message
                : "Cannot compare " + a.PrimitiveType.DisplayName + " with " + b.PrimitiveType.DisplayName;
            // Direct users to bug 3450 which explains a 2017 bug fix that may cause previously
            // working applications to fail
            if (a.IsUntypedAtomic || b.IsUntypedAtomic)
            {
                message += ". Further information: see http://saxonica.plan.io/issues/3450";
            }
            throw new InvalidCastException(message);
        }
    }

    /// <summary>Throws: the values can't be compared.</summary>
    /// <param name="a">The first value.</param>
    /// <param name="b">The second value.</param>
    /// <exception cref="ComparisonException">Always, carrying XPTY0004.</exception>
    protected virtual int CompareNonComparables(AtomicValue a, AtomicValue b)
    {
        var err = new XPathException("Values are not comparable (" +
                                     SaxonType.DisplayTypeName(a) + ", " + SaxonType.DisplayTypeName(b) + ')',
                                     "XPTY0004");
        throw new ComparisonException(err);
    }

    /// <summary>Whether two values compare equal.</summary>
    /// <param name="a">The first value.</param>
    /// <param name="b">The second value.</param>
    public bool ComparesEqual(AtomicValue? a, AtomicValue? b) => CompareAtomicValues(a, b) == 0;

    /// <summary>The match key for NaN, which is equal only to itself.</summary>
    public static IAtomicMatchKey CollationKeyNaN { get; } = new MatchKeyForNaN();

    private sealed class MatchKeyForNaN : IAtomicMatchKey
    {
        // The logic here is to choose a value that compares equal to itself but not equal to any other
        // value. We use StructuredQName because it has a simple equals() method.
        public AtomicValue AsAtomic() =>
            new QNameValue("saxon", NamespaceUri.Of("http://saxon.sf.net/collation-key"), "NaN");
    }

    /// <inheritdoc/>
    public string Save() => "AtSC|" + _itemType.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + _collator.CollationUri;
}
