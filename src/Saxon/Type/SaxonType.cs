// Ported from net/sf/saxon/type/Type.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;
using Saxon.Trans;
using Saxon.Value;

namespace Saxon.Type;

/// <summary>
/// Codes for the kinds of node and other item types, and helpers about types. Java
/// <c>Type</c>, renamed so it doesn't clash with <c>System.Type</c> or the
/// <c>Saxon.Type</c> namespace.
/// </summary>
/// <remarks>
/// Node kind codes are DOM's; the codes for built-in atomic types are fingerprints from
/// <see cref="StandardNames"/>. Not yet ported: <c>XNODE_TYPE</c>, <c>ITEM_TYPE</c>,
/// <c>getItemType</c>, <c>getCommonSuperType</c>, <c>isNodeType</c> and <c>unlabelItem</c>, which
/// need node, function and sequence types; <see cref="DisplayTypeName"/> handles atomic
/// values only so far.
/// </remarks>
public static class SaxonType
{
    /// <summary>An element node: <c>element()</c>.</summary>
    public const short Element = 1;

    /// <summary>An attribute node: <c>attribute()</c>.</summary>
    public const short Attribute = 2;

    /// <summary>A text node: <c>text()</c>.</summary>
    public const short Text = 3;

    /// <summary>A text node stored in the tiny tree as compressed whitespace.</summary>
    public const short WhitespaceText = 4;

    /// <summary>A processing-instruction node.</summary>
    public const short ProcessingInstruction = 7;

    /// <summary>A comment node.</summary>
    public const short Comment = 8;

    /// <summary>A document node.</summary>
    public const short Document = 9;

    /// <summary>A namespace node.</summary>
    public const short Namespace = 13;

    /// <summary>Dummy node kind used in the tiny tree to mark the end of the tree.</summary>
    public const short Stopper = 11;

    /// <summary>Dummy node kind used in the tiny tree to contain a parent pointer.</summary>
    public const short ParentPointer = 12;

    /// <summary>Node kind used in the tiny tree for an element with only text content (<c>kind &amp; 0x0f</c> is <see cref="Element"/>).</summary>
    public const short TextualElement = 17;

    /// <summary>Any XML node.</summary>
    public const short XNode = 0;

    /// <summary>Any node: an XML node or a JNode.</summary>
    public const int GNode = 22;

    /// <summary>Any JNode.</summary>
    public const int JNode = 23;

    /// <summary>Any item.</summary>
    public const short Item = 88;

    /// <summary>Any function item.</summary>
    public const short Function = 99;

    /// <summary>The type of an item, for error messages.</summary>
    /// <remarks>Only atomic values are ported yet; any other item gives its .NET type name.</remarks>
    public static string DisplayTypeName(IItem item)
    {
        if (item is null)
        {
            throw new ArgumentNullException(nameof(item));
        }
        if (item is AtomicValue av)
        {
            return av.ItemType.ToString()!;
        }
        return item.GetType().ToString();
    }

    /// <summary>The built-in item type with a name, or null if there's none.</summary>
    public static IItemType? GetBuiltInItemType(NamespaceUri ns, string localName) =>
        BuiltInType.GetSchemaType(StandardNames.GetFingerprint(ns, localName)) as IItemType;

    /// <summary>The built-in simple type with a name, or null if there's none.</summary>
    public static ISimpleType? GetBuiltInSimpleType(NamespaceUri ns, string localName) =>
        BuiltInType.GetSchemaType(StandardNames.GetFingerprint(ns, localName)) is ISimpleType { IsBuiltInType: true } t ? t : null;

    /// <summary>Whether one atomic type is the same as another or derived from it.</summary>
    /// <exception cref="XPathException">Two different types have the same name (XTSE0220): the schema was loaded twice.</exception>
    public static bool IsSubType(IAtomicType one, IAtomicType two)
    {
        if (one is null)
        {
            throw new ArgumentNullException(nameof(one));
        }
        if (two is null)
        {
            throw new ArgumentNullException(nameof(two));
        }
        while (true)
        {
            if (one.Fingerprint == two.Fingerprint)
            {
                if (!ReferenceEquals(one, two) && !one.IsBuiltInType && !two.IsBuiltInType)
                {
                    throw new XPathException("There are two different types with the same name " + one.EQName
                        + "; this probably means the schema has been loaded twice, once to validate a source document, "
                        + "and once as a static schema import.", "XTSE0220");
                }
                return true;
            }
            if (one.BaseType is IAtomicType s)
            {
                one = s;
            }
            else
            {
                return false;
            }
        }
    }

    /// <summary>
    /// Whether a fingerprint is a primitive atomic type, counting xs:integer, the two duration
    /// subtypes, xs:untypedAtomic, xs:anyAtomicType, xs:numeric and xs:anySimpleType as primitive.
    /// </summary>
    public static bool IsPrimitiveAtomicType(int fingerprint) =>
        fingerprint >= 0 && (fingerprint <= StandardNames.XsInteger
                             || fingerprint == StandardNames.XsNumeric
                             || fingerprint == StandardNames.XsUntypedAtomic
                             || fingerprint == StandardNames.XsAnyAtomicType
                             || fingerprint == StandardNames.XsDayTimeDuration
                             || fingerprint == StandardNames.XsYearMonthDuration
                             || fingerprint == StandardNames.XsAnySimpleType);

    /// <summary>Whether a fingerprint is a primitive atomic type in the sense of UTypes.</summary>
    public static bool IsPrimitiveAtomicUType(int fingerprint) =>
        fingerprint >= 0 && fingerprint <= StandardNames.XsInteger;

    /// <summary>Whether values of two primitive types can always be compared (<c>eq</c>, or <c>lt</c> if <paramref name="ordered"/>).</summary>
    public static bool IsGuaranteedComparable(BuiltInAtomicType t1, BuiltInAtomicType t2, bool ordered)
    {
        if (t1 is null)
        {
            throw new ArgumentNullException(nameof(t1));
        }
        if (t2 is null)
        {
            throw new ArgumentNullException(nameof(t2));
        }
        if (ReferenceEquals(t1, t2))
        {
            return true; // short cut
        }
        if (t1.IsPrimitiveNumeric)
        {
            return t2.IsPrimitiveNumeric;
        }
        if (t1.Equals(BuiltInAtomicType.UntypedAtomic) || t1.Equals(BuiltInAtomicType.AnyUri))
        {
            t1 = BuiltInAtomicType.String;
        }
        if (t2.Equals(BuiltInAtomicType.UntypedAtomic) || t2.Equals(BuiltInAtomicType.AnyUri))
        {
            t2 = BuiltInAtomicType.String;
        }
        if (!ordered)
        {
            if (t1.Equals(BuiltInAtomicType.DayTimeDuration))
            {
                t1 = BuiltInAtomicType.Duration;
            }
            if (t2.Equals(BuiltInAtomicType.DayTimeDuration))
            {
                t2 = BuiltInAtomicType.Duration;
            }
            if (t1.Equals(BuiltInAtomicType.YearMonthDuration))
            {
                t1 = BuiltInAtomicType.Duration;
            }
            if (t2.Equals(BuiltInAtomicType.YearMonthDuration))
            {
                t2 = BuiltInAtomicType.Duration;
            }
        }
        return ReferenceEquals(t1, t2);
    }

    /// <summary>Whether values of two primitive types might be comparable (<c>eq</c>, or <c>lt</c> if <paramref name="ordered"/>).</summary>
    public static bool IsPossiblyComparable(BuiltInAtomicType t1, BuiltInAtomicType t2, bool ordered, bool allow40)
    {
        if (t1 is null)
        {
            throw new ArgumentNullException(nameof(t1));
        }
        if (t2 is null)
        {
            throw new ArgumentNullException(nameof(t2));
        }
        if (ReferenceEquals(t1, t2))
        {
            return true; // shortcut
        }
        if (t1.Equals(BuiltInAtomicType.AnyAtomic) || t2.Equals(BuiltInAtomicType.AnyAtomic))
        {
            return true; // meaning we don't actually know at this stage
        }
        if (t1.IsPrimitiveNumeric)
        {
            return t2.IsPrimitiveNumeric;
        }
        if (t1.Equals(BuiltInAtomicType.UntypedAtomic) || t1.Equals(BuiltInAtomicType.AnyUri))
        {
            t1 = BuiltInAtomicType.String;
        }
        if (t2.Equals(BuiltInAtomicType.UntypedAtomic) || t2.Equals(BuiltInAtomicType.AnyUri))
        {
            t2 = BuiltInAtomicType.String;
        }
        if (t1.Equals(BuiltInAtomicType.DayTimeDuration))
        {
            t1 = BuiltInAtomicType.Duration;
        }
        if (t2.Equals(BuiltInAtomicType.DayTimeDuration))
        {
            t2 = BuiltInAtomicType.Duration;
        }
        if (t1.Equals(BuiltInAtomicType.YearMonthDuration))
        {
            t1 = BuiltInAtomicType.Duration;
        }
        if (t2.Equals(BuiltInAtomicType.YearMonthDuration))
        {
            t2 = BuiltInAtomicType.Duration;
        }
        if (allow40)
        {
            if (t1.Equals(BuiltInAtomicType.Base64Binary))
            {
                t1 = BuiltInAtomicType.HexBinary;
            }
            if (t2.Equals(BuiltInAtomicType.Base64Binary))
            {
                t2 = BuiltInAtomicType.HexBinary;
            }
        }
        return ReferenceEquals(t1, t2);
    }

    /// <summary>Whether values of two primitive types can be compared with general comparisons (<c>=</c> and friends).</summary>
    public static bool IsGenerallyComparable(BuiltInAtomicType t1, BuiltInAtomicType t2, bool ordered)
    {
        if (t1 is null)
        {
            throw new ArgumentNullException(nameof(t1));
        }
        if (t2 is null)
        {
            throw new ArgumentNullException(nameof(t2));
        }
        return t1.Equals(BuiltInAtomicType.AnyAtomic)
               || t2.Equals(BuiltInAtomicType.AnyAtomic)
               || t1.Equals(BuiltInAtomicType.UntypedAtomic)
               || t2.Equals(BuiltInAtomicType.UntypedAtomic)
               || IsGuaranteedComparable(t1, t2, ordered);
    }

    /// <summary>Whether values of two known primitive types can always be compared with general comparisons.</summary>
    public static bool IsGuaranteedGenerallyComparable(BuiltInAtomicType t1, BuiltInAtomicType t2, bool ordered)
    {
        if (t1 is null)
        {
            throw new ArgumentNullException(nameof(t1));
        }
        if (t2 is null)
        {
            throw new ArgumentNullException(nameof(t2));
        }
        return !(t1.Equals(BuiltInAtomicType.AnyAtomic) || t2.Equals(BuiltInAtomicType.AnyAtomic))
               && IsGenerallyComparable(t1, t2, ordered);
    }
}
