// Ported from net/sf/saxon/expr/sort/GenericAtomicComparer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>
/// Compares atomic values of any types, deciding at run time how to compare them; and makes the
/// right comparer or comparison function for given static types.
/// </summary>
/// <remarks>
/// The Java synchronizes the run-time choice of
/// comparison function on an array; the port uses a lock on a small state object.
/// </remarks>
internal class GenericAtomicComparer : IAtomicComparer, IEquatable<GenericAtomicComparer>
{
    private readonly IStringCollator _collator;
    private readonly IXPathContext? _context;

    /// <summary>Creates the comparer.</summary>
    /// <param name="collator">The collation for strings, or null for code points.</param>
    /// <param name="specVersion">The XPath version, such as 31 or 40.</param>
    /// <param name="conversionContext">The dynamic context, used for the implicit timezone.</param>
    public GenericAtomicComparer(IStringCollator? collator, int specVersion, IXPathContext? conversionContext)
    {
        _collator = collator ?? CodepointCollator.Instance;
        _context = conversionContext;
        SpecVersion = specVersion;
    }

    /// <summary>The XPath version, such as 31 or 40.</summary>
    protected int SpecVersion { get; }

    /// <summary>Makes the best comparer for two primitive types.</summary>
    /// <param name="type0">The first type.</param>
    /// <param name="type1">The second type.</param>
    /// <param name="collator">The collation for strings.</param>
    /// <param name="specVersion">The XPath version, such as 31 or 40.</param>
    /// <param name="context">The dynamic context, used for the implicit timezone.</param>
    public static IAtomicComparer MakeAtomicComparer(BuiltInAtomicType type0, BuiltInAtomicType type1,
                                                     IStringCollator? collator, int specVersion, IXPathContext? context)
    {
        if (type0 is null)
        {
            throw new ArgumentNullException(nameof(type0));
        }
        if (type1 is null)
        {
            throw new ArgumentNullException(nameof(type1));
        }
        var fp0 = type0.Fingerprint;
        var fp1 = type1.Fingerprint;
        if (fp0 == fp1)
        {
            switch (fp0)
            {
                case StandardNames.XsDateTime:
                case StandardNames.XsDate:
                case StandardNames.XsTime:
                case StandardNames.XsGDay:
                case StandardNames.XsGMonth:
                case StandardNames.XsGYear:
                case StandardNames.XsGMonthDay:
                case StandardNames.XsGYearMonth:
                    return new CalendarValueComparer(context);
                case StandardNames.XsBoolean:
                case StandardNames.XsInteger:
                case StandardNames.XsDecimal:
                case StandardNames.XsDouble:
                case StandardNames.XsFloat:
                case StandardNames.XsDayTimeDuration:
                case StandardNames.XsYearMonthDuration:
                case StandardNames.XsBase64Binary:
                case StandardNames.XsHexBinary:
                    return ContextFreeAtomicComparer.Instance;
                case StandardNames.XsQName:
                case StandardNames.XsNotation:
                    return specVersion < 40 ? EqualityComparer.Instance : ContextFreeAtomicComparer.Instance;
            }
        }
        if (type0.IsPrimitiveNumeric && type1.IsPrimitiveNumeric)
        {
            return specVersion >= 40 ? ContextFreeAtomicComparer40.Instance : ContextFreeAtomicComparer.Instance;
        }
        if (IsStringLike(fp0) && IsStringLike(fp1))
        {
            return collator is CodepointCollator
                ? CodepointCollatingComparer.Instance
                : new CollatingAtomicComparer(collator);
        }
        return new GenericAtomicComparer(collator, specVersion, context);
    }

    private static bool IsStringLike(int fp) =>
        fp is StandardNames.XsString or StandardNames.XsUntypedAtomic or StandardNames.XsAnyUri;

    /// <summary>Compares two atomic values with a particular operator (Java's functional interface, a delegate here).</summary>
    /// <param name="v0">The first value.</param>
    /// <param name="v1">The second value.</param>
    /// <param name="context">The dynamic context.</param>
    public delegate bool AtomicComparisonFunction(AtomicValue v0, AtomicValue v1, IXPathContext context);

    private static AtomicComparisonFunction GetContextFreeComparisonFunction(OperatorSymbol op) =>
        (a, b, _) => CompareToConstant.InterpretComparisonResult(op, ((IXPathComparable)a).CompareTo((IXPathComparable)b));

    private static AtomicComparisonFunction GetFloatingPointComparisonFunction(OperatorSymbol op) =>
        (a, b, _) =>
        {
            if (a.IsNaN || b.IsNaN)
            {
                return op == OperatorSymbol.FNE;
            }
            return CompareToConstant.InterpretComparisonResult(op, ((IXPathComparable)a).CompareTo((IXPathComparable)b));
        };

    private static AtomicComparisonFunction GetTransitiveNumericComparisonFunction(OperatorSymbol op) =>
        (a, b, _) =>
        {
            if (a.IsNaN || b.IsNaN)
            {
                return op == OperatorSymbol.FNE;
            }
            if (((NumericValue)a).IsNegativeZero)
            {
                a = DoubleValue.Zero;
            }
            if (((NumericValue)b).IsNegativeZero)
            {
                b = DoubleValue.Zero;
            }
            var xa = new TransitiveNumericComparable((NumericValue)a);
            var xb = new TransitiveNumericComparable((NumericValue)b);
            return CompareToConstant.InterpretComparisonResult(op, xa.CompareTo(xb));
        };

    private static int ApplyPromotion(BuiltInAtomicType type, int version)
    {
        if (type.IsPrimitiveNumeric)
        {
            return version >= 40 ? StandardNames.XsDecimal : StandardNames.XsDouble;
        }
        var fp = type.Fingerprint;
        if (fp is StandardNames.XsUntypedAtomic or StandardNames.XsAnyUri)
        {
            return StandardNames.XsString;
        }
        if (version >= 40 && fp == StandardNames.XsHexBinary)
        {
            return StandardNames.XsBase64Binary;
        }
        return fp;
    }

    /// <summary>Makes a function that compares values of two primitive types with an operator.</summary>
    /// <param name="type0">The first type.</param>
    /// <param name="type1">The second type.</param>
    /// <param name="collator">The collation for strings.</param>
    /// <param name="op">The value-comparison operator, such as <see cref="OperatorSymbol.FEQ"/>.</param>
    /// <param name="allowRecursion">Whether, if the static types don't decide it, to choose at run time.</param>
    /// <param name="specVersion">The XPath version, such as 31 or 40.</param>
    public static AtomicComparisonFunction MakeAtomicComparisonFunction(
        BuiltInAtomicType type0, BuiltInAtomicType type1, IStringCollator collator, OperatorSymbol op,
        bool allowRecursion, int specVersion)
    {
        if (type0 is null)
        {
            throw new ArgumentNullException(nameof(type0));
        }
        if (type1 is null)
        {
            throw new ArgumentNullException(nameof(type1));
        }
        var fp0 = ApplyPromotion(type0, specVersion);
        var fp1 = ApplyPromotion(type1, specVersion);
        if (fp0 == fp1)
        {
            switch (fp0)
            {
                case StandardNames.XsDateTime:
                case StandardNames.XsDate:
                case StandardNames.XsTime:
                case StandardNames.XsGDay:
                case StandardNames.XsGMonth:
                case StandardNames.XsGYear:
                case StandardNames.XsGMonthDay:
                case StandardNames.XsGYearMonth:
                    return (a, b, context) => CompareToConstant.InterpretComparisonResult(
                        op, ((CalendarValue)a).CompareTo((CalendarValue)b, context.ImplicitTimezone));
                case StandardNames.XsBoolean:
                case StandardNames.XsDayTimeDuration:
                case StandardNames.XsYearMonthDuration:
                case StandardNames.XsBase64Binary:
                case StandardNames.XsHexBinary:
                    return GetContextFreeComparisonFunction(op);
                case StandardNames.XsInteger:
                case StandardNames.XsDecimal:
                    return specVersion < 40
                        ? GetContextFreeComparisonFunction(op)
                        : GetTransitiveNumericComparisonFunction(op);
                case StandardNames.XsDouble:
                case StandardNames.XsFloat:
                    return specVersion < 40
                        ? GetFloatingPointComparisonFunction(op)
                        : GetTransitiveNumericComparisonFunction(op);
                case StandardNames.XsQName:
                case StandardNames.XsNotation:
                    switch (op)
                    {
                        case OperatorSymbol.FEQ:
                            return (a, b, _) => a.Equals(b);
                        case OperatorSymbol.FNE:
                            return (a, b, _) => !a.Equals(b);
                        default:
                            if (specVersion < 40)
                            {
                                return (_, _, _) =>
                                    throw new XPathException(type0 + " values cannot be compared for ordering", "XPTY0004");
                            }
                            return (a, b, _) => CompareToConstant.InterpretComparisonResult(
                                op, ((QualifiedNameValue)a).CompareTo((QualifiedNameValue)b));
                    }
                case StandardNames.XsString:
                    if (collator is CodepointCollator && op == OperatorSymbol.FEQ)
                    {
                        return (a, b, _) => a.Equals(b);
                    }
                    if (collator is CodepointCollator && op == OperatorSymbol.FNE)
                    {
                        return (a, b, _) => !a.Equals(b);
                    }
                    return (a, b, _) => CompareToConstant.InterpretComparisonResult(
                        op, collator.CompareStrings(a.UnicodeStringValue, b.UnicodeStringValue));
            }
        }
        if (type0.IsDurationType && type1.IsDurationType)
        {
            // potentially different subtypes of xs:duration - only equality comparison allowed
            switch (op)
            {
                case OperatorSymbol.FEQ:
                    return (a, b, _) => a.Equals(b);
                case OperatorSymbol.FNE:
                    return (a, b, _) => !a.Equals(b);
                default:
                    if (specVersion >= 40)
                    {
                        return (a, b, _) => CompareToConstant.InterpretComparisonResult(
                            op, ((DurationValue)a).CompareTo((DurationValue)b));
                    }
                    // otherwise fall through and try again using the run-time types
                    break;
            }
        }
        if (allowRecursion)
        {
            // Get a comparison function using the run-time types rather than the static types.
            // Remember the function used the first time through, and reuse it if the types are the same.
            var state = new FirstTimeState();
            return (a, b, context) =>
            {
                var at = a.PrimitiveType;
                var bt = b.PrimitiveType;
                lock (state)
                {
                    if (state.Function is null)
                    {
                        var comparisonFunction = MakeAtomicComparisonFunction(at, bt, collator, op, false, specVersion);
                        state.Function = comparisonFunction;
                        state.Type0 = at;
                        state.Type1 = bt;
                        return comparisonFunction(a, b, context);
                    }
                    if (ReferenceEquals(state.Type0, at) && ReferenceEquals(state.Type1, bt))
                    {
                        return state.Function(a, b, context);
                    }
                    return MakeAtomicComparisonFunction(at, bt, collator, op, false, specVersion)(a, b, context);
                }
            };
        }
        return (a, b, context) => throw new XPathException(
            "Values are not comparable (" + SaxonType.DisplayTypeName(a) + ", " + SaxonType.DisplayTypeName(b) + ')',
            "XPTY0004", context);
    }

    private sealed class FirstTimeState
    {
        public BuiltInAtomicType? Type0 { get; set; }

        public BuiltInAtomicType? Type1 { get; set; }

        public AtomicComparisonFunction? Function { get; set; }
    }

    /// <summary>A matcher that compares values by their XPath 4.0 match keys.</summary>
    /// <param name="collator">The collation for strings.</param>
    /// <param name="implicitTimezone">The implicit timezone.</param>
    public static AtomicMatcher GetTransitiveAtomicMatcher(IStringCollator collator, int implicitTimezone) =>
        (a, b) => Equals(a.GetXPathMatchKey(collator, implicitTimezone, 40), b.GetXPathMatchKey(collator, implicitTimezone, 40));

    /// <inheritdoc/>
    public IStringCollator? Collator => _collator;

    /// <inheritdoc/>
    public virtual IAtomicComparer ProvideContext(IXPathContext context) => new GenericAtomicComparer(_collator, SpecVersion, context);

    /// <summary>The collation for strings.</summary>
    public IStringCollator StringCollator => _collator;

    /// <inheritdoc/>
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
        if (a is StringValue && b is StringValue)
        {
            return _collator.CompareStrings(a.UnicodeStringValue, b.UnicodeStringValue);
        }
        var implicitTimezone = _context!.ImplicitTimezone;
        var ac = a.GetXPathComparable(_collator, implicitTimezone, SpecVersion);
        var bc = b.GetXPathComparable(_collator, implicitTimezone, SpecVersion);
        if (ac is null || bc is null)
        {
            throw new ComparisonException(new XPathException(
                "Objects are not comparable (" + SaxonType.DisplayTypeName(a) + ", " + SaxonType.DisplayTypeName(b) + ')',
                "XPTY0004"));
        }
        if (!MutuallyComparable(ac, bc))
        {
            throw new ComparisonException(new XPathException(
                "Objects are not mutually comparable (" + SaxonType.DisplayTypeName(a) + ", " + SaxonType.DisplayTypeName(b) + ')',
                "XPTY0004"));
        }
        return ac.CompareTo(bc);
    }

    private bool MutuallyComparable(IXPathComparable a, IXPathComparable b)
    {
        if (a is DurationValue && b is DurationValue && SpecVersion < 40)
        {
            if (a is DayTimeDurationValue && b is not DayTimeDurationValue)
            {
                return false;
            }
            if (a is YearMonthDurationValue && b is not YearMonthDurationValue)
            {
                return false;
            }
        }
        return true;
    }

    /// <inheritdoc/>
    public virtual bool ComparesEqual(AtomicValue? a, AtomicValue? b)
    {
        if (a is StringValue && b is StringValue)
        {
            return _collator.ComparesEqual(a.UnicodeStringValue, b.UnicodeStringValue);
        }
        if (a is CalendarValue ca && b is CalendarValue cb)
        {
            return ca.CompareTo(cb, _context!.ImplicitTimezone) == 0;
        }
        var implicitTimezone = _context!.ImplicitTimezone;
        var ak = a!.GetXPathMatchKey(_collator, implicitTimezone, SpecVersion);
        var bk = b!.GetXPathMatchKey(_collator, implicitTimezone, SpecVersion);
        return ak!.Equals(bk);
    }

    /// <summary>The dynamic context, if any.</summary>
    public IXPathContext? Context => _context;

    /// <inheritdoc/>
    /// <remarks>The dynamic context is ignored, as in the Java: it's used only for the implicit timezone.</remarks>
    public bool Equals(GenericAtomicComparer? other) => other is not null && _collator.Equals(other._collator);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as GenericAtomicComparer);

    /// <inheritdoc/>
    public override int GetHashCode() => _collator.GetHashCode();

    /// <inheritdoc/>
    public virtual string Save() => "GAC|" + _collator.CollationUri;
}
