// Ported from net/sf/saxon/expr/sort/SimpleTypeComparison.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Diagnostics.CodeAnalysis;
using Saxon.Om;
using Saxon.Value;

namespace Saxon.Expr.Sort;

/// <summary>
/// Compares atomic values by XML Schema's rules (rather than XPath's): values of different
/// primitive types are never equal, and untypedAtomic counts as string. Used for identity and
/// for schema facets such as enumerations.
/// </summary>
/// <remarks>
/// Not yet ported: the <c>EqualityMatcher</c> interface it implements, which nothing else
/// needs yet.
/// </remarks>
[SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Instance methods, as in the Java, for the EqualityMatcher interface it will implement.")]
public sealed class SimpleTypeComparison
{
    private SimpleTypeComparison()
    {
    }

    /// <summary>The instance.</summary>
    public static SimpleTypeComparison Instance { get; } = new();

    /// <summary>
    /// Compares two sequences item by item; a shorter sequence that matches the start of a longer
    /// one comes first.
    /// </summary>
    /// <returns>-1, 0, +1, or <see cref="SequenceTool.IndeterminateOrdering"/>.</returns>
    public int CompareSequences(IAtomicSequence a1, IAtomicSequence a2)
    {
        if (a1 is null)
        {
            throw new ArgumentNullException(nameof(a1));
        }
        if (a2 is null)
        {
            throw new ArgumentNullException(nameof(a2));
        }
        if (a1.Length == 1 && a2.Length == 1)
        {
            return CompareItems(a1.ItemAt(0)!, a2.ItemAt(0)!);
        }
        using var iter1 = a1.GetEnumerator();
        using var iter2 = a2.GetEnumerator();
        while (true)
        {
            var has1 = iter1.MoveNext();
            var has2 = iter2.MoveNext();
            if (!has1 && !has2)
            {
                return 0;
            }
            if (!has1)
            {
                return -1;
            }
            if (!has2)
            {
                return +1;
            }
            var c = CompareItems(iter1.Current, iter2.Current);
            if (c != 0)
            {
                return c;
            }
        }
    }

    /// <summary>
    /// Compares two atomic values by XML Schema's rules: -1, 0 or +1, or
    /// <see cref="SequenceTool.IndeterminateOrdering"/> if they have no order (as for values of
    /// different primitive types).
    /// </summary>
    public int CompareItems(AtomicValue a1, AtomicValue a2)
    {
        if (a1 is null)
        {
            throw new ArgumentNullException(nameof(a1));
        }
        if (a2 is null)
        {
            throw new ArgumentNullException(nameof(a2));
        }
        var c1 = KindOf(a1);
        var c2 = KindOf(a2);
        if (c1 != c2)
        {
            return SequenceTool.IndeterminateOrdering;
        }
        switch (c1)
        {
            case 'S':
                return CodepointCollator.Instance.CompareStrings(a1.UnicodeStringValue, a2.UnicodeStringValue);
            case 'B':
            case 'U':
            case 'Q':
            case 'N':
                return a1.Equals(a2) ? 0 : SequenceTool.IndeterminateOrdering;
            case 'R':
                return ((DurationValue)a1).GetSchemaComparable().CompareTo(((DurationValue)a2).GetSchemaComparable());
            case 'M':
                return ((DateTimeValue)a1).GetSchemaComparable().CompareTo(((DateTimeValue)a2).GetSchemaComparable());
            case 'A':
            case 'G':
            case 'H':
            case 'I':
            case 'J':
            case 'K':
                return ((GDateValue)a1).GetSchemaComparable().CompareTo(((GDateValue)a2).GetSchemaComparable());
            case 'T':
                return ((TimeValue)a1).GetSchemaComparable().CompareTo(((TimeValue)a2).GetSchemaComparable());
            case 'X':
            case '2':
                return ((BinaryValue)a1).Bytes.SequenceEqual(((BinaryValue)a2).Bytes) ? 0 : SequenceTool.IndeterminateOrdering;
            case 'D':
                if (a1 is Int64Value i1 && a2 is Int64Value i2)
                {
                    return i1.ToLong().CompareTo(i2.ToLong());
                }
                return ((DecimalValue)a1).ToBigDecimal().CompareTo(((DecimalValue)a2).ToBigDecimal());
            case 'F':
                var f1 = ((FloatValue)a1).ToFloat();
                var f2 = ((FloatValue)a2).ToFloat();
                return f1 == f2 ? 0 : f1 < f2 ? -1 : 1;
            case 'O':
                var d1 = ((DoubleValue)a1).ToDouble();
                var d2 = ((DoubleValue)a2).ToDouble();
                return d1 == d2 ? 0 : d1 < d2 ? -1 : 1;
            default:
                throw new InvalidOperationException("Alphacode " + c1);
        }
    }

    /// <summary>Whether two sequences are equal by XML Schema's rules.</summary>
    public bool Equal(IAtomicSequence a, IAtomicSequence b) => CompareSequences(a, b) == 0;

    /// <summary>A hash code consistent with <see cref="Equal"/>.</summary>
    public int Hash(IAtomicSequence a)
    {
        if (a is null)
        {
            throw new ArgumentNullException(nameof(a));
        }
        var h = 0x56825682;
        foreach (var val in a)
        {
            var type = val.ItemType.BasicAlphaCode[1];
            switch (type)
            {
                case 'S':
                case 'Z':
                case 'U':
                    h ^= val.UnicodeStringValue.GetHashCode();
                    break;
                case 'B':
                case 'D':
                case 'F':
                case 'O':
                    h ^= val.GetHashCode();
                    break;
                case 'R':
                    h ^= ((DurationValue)val).GetSchemaComparable().GetHashCode();
                    break;
                case 'M':
                    h ^= ((DateTimeValue)val).GetSchemaComparable().GetHashCode();
                    break;
                case 'A':
                case 'G':
                case 'H':
                case 'I':
                case 'J':
                case 'K':
                    h ^= ((GDateValue)val).GetSchemaComparable().GetHashCode();
                    break;
                case 'T':
                    h ^= ((TimeValue)val).GetSchemaComparable().GetHashCode();
                    break;
                case 'X':
                case '2':
                    h ^= ArraysHashCode(((BinaryValue)val).Bytes);
                    break;
                case 'Q':
                case 'N':
                    h ^= ((QualifiedNameValue)val).StructuredQName.GetHashCode();
                    break;
                default:
                    throw new InvalidOperationException("Alphacode " + type);
            }
            h <<= 1;
        }
        return h;
    }

    /// <summary>Like <see cref="Equal"/>, but NaN matches NaN.</summary>
    public bool EqualOrIdentical(IAtomicSequence a1, IAtomicSequence a2)
    {
        if (a1 is null)
        {
            throw new ArgumentNullException(nameof(a1));
        }
        if (a2 is null)
        {
            throw new ArgumentNullException(nameof(a2));
        }
        if (a1.Length == 1 && a2.Length == 1)
        {
            var v1 = a1.Head()!;
            var v2 = a2.Head()!;
            return CompareItems(v1, v2) == 0 || (v1.IsNaN && v2.IsNaN);
        }
        using var iter1 = a1.GetEnumerator();
        using var iter2 = a2.GetEnumerator();
        while (true)
        {
            var has1 = iter1.MoveNext();
            var has2 = iter2.MoveNext();
            if (!has1 && !has2)
            {
                return true;
            }
            if (!has1 || !has2)
            {
                return false;
            }
            if (CompareItems(iter1.Current, iter2.Current) == 0 || (iter1.Current.IsNaN && iter2.Current.IsNaN))
            {
                continue;
            }
            return false;
        }
    }

    // The second letter of the basic alpha code, with untypedAtomic ('Z') counted as string.
    private static char KindOf(AtomicValue a)
    {
        var c = a.ItemType.BasicAlphaCode[1];
        return c == 'Z' ? 'S' : c;
    }

    // Java's Arrays.hashCode(byte[]).
    private static int ArraysHashCode(ReadOnlySpan<byte> bytes)
    {
        var h = 1;
        foreach (var b in bytes)
        {
            h = unchecked((31 * h) + (sbyte)b);
        }
        return h;
    }
}
