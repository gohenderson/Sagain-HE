// Ported from net/sf/saxon/value/SequenceType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Om;
using Saxon.Type;
using Saxon.Type.GNode;

namespace Saxon.Value;

/// <summary>
/// A sequence type: an item type and a cardinality, as in <c>xs:integer*</c> or <c>node()?</c>.
/// </summary>
/// <remarks>
/// Not ported yet: the constants <c>NUMERIC_SEQUENCE</c>, <c>SINGLE_MAP</c>,
/// <c>OPTIONAL_MAP</c> and <c>MAP_SEQUENCE</c> (code here writes <c>MapType.AnyMapType.One()</c>
/// and the like), the <c>OccurrenceIndicator</c> conversions, and <c>toAlphaCode</c> (SEF
/// type codes). The Java's many static
/// constants for single atomic types (most of them commented out there) are left to
/// <c>BuiltInAtomicType.X.One()</c> and friends, as Saxon's own code does.
/// </remarks>
public sealed class SequenceType : IEquatable<SequenceType>
{
    /// <summary>A sequence type.</summary>
    /// <param name="primaryType">The item type.</param>
    /// <param name="cardinality">The cardinality (<see cref="StaticProperty"/> bits).</param>
    public SequenceType(IItemType primaryType, int cardinality)
    {
        PrimaryType = primaryType ?? throw new ArgumentNullException(nameof(primaryType));
        Cardinality = cardinality;
    }

    /// <summary><c>item()*</c>.</summary>
    public static SequenceType AnySequence => AnyItemType.Instance.ZeroOrMore();

    /// <summary><c>item()</c>.</summary>
    public static SequenceType SingleItem => AnyItemType.Instance.One();

    /// <summary><c>item()?</c>.</summary>
    public static SequenceType OptionalItem => AnyItemType.Instance.ZeroOrOne();

    /// <summary><c>xs:anyAtomicType</c>.</summary>
    public static SequenceType SingleAtomic => BuiltInAtomicType.AnyAtomic.One();

    /// <summary><c>xs:untypedAtomic</c>.</summary>
    public static SequenceType SingleUntypedAtomic => BuiltInAtomicType.UntypedAtomic.One();

    /// <summary><c>xs:anyAtomicType?</c>.</summary>
    public static SequenceType OptionalAtomic => BuiltInAtomicType.AnyAtomic.ZeroOrOne();

    /// <summary><c>xs:integer?</c>.</summary>
    public static SequenceType OptionalInteger => BuiltInAtomicType.Integer.ZeroOrOne();

    /// <summary><c>xs:numeric?</c> (with the stand-in for <c>xs:numeric</c>: see <see cref="NumericType"/>).</summary>
    public static SequenceType OptionalNumeric { get; } = MakeOptional(NumericType.Instance);

    /// <summary><c>xs:numeric</c> (with the stand-in for <c>xs:numeric</c>: see <see cref="NumericType"/>).</summary>
    public static SequenceType SingleNumeric { get; } = new(NumericType.Instance, StaticProperty.ExactlyOne);

    /// <summary><c>xs:anyAtomicType*</c>.</summary>
    public static SequenceType AtomicSequence => BuiltInAtomicType.AnyAtomic.ZeroOrMore();

    /// <summary><c>node()?</c>.</summary>
    public static SequenceType OptionalNode => AnyXNodeType.Instance.ZeroOrOne();

    /// <summary><c>node()</c>.</summary>
    public static SequenceType SingleNode => AnyXNodeType.Instance.One();

    /// <summary><c>node()*</c>.</summary>
    public static SequenceType NodeSequence => AnyXNodeType.Instance.ZeroOrMore();

    /// <summary><c>gnode()*</c>.</summary>
    public static SequenceType GNodeSequence => AnyGNodeType.Instance.ZeroOrMore();

    /// <summary><c>gnode()?</c>: an optional node of any kind (Java <c>OPTIONAL_GNODE</c>).</summary>
    public static SequenceType OptionalGNode => AnyGNodeType.Instance.ZeroOrOne();

    /// <summary><c>xs:string*</c>.</summary>
    public static SequenceType StringSequence => BuiltInAtomicType.String.ZeroOrMore();

    /// <summary><c>xs:string</c>.</summary>
    public static SequenceType SingleString => BuiltInAtomicType.String.One();

    /// <summary><c>xs:string?</c>.</summary>
    public static SequenceType OptionalString => BuiltInAtomicType.String.ZeroOrOne();

    /// <summary><c>xs:boolean</c>.</summary>
    public static SequenceType SingleBoolean => BuiltInAtomicType.Boolean.One();

    /// <summary><c>xs:integer</c>.</summary>
    public static SequenceType SingleInteger => BuiltInAtomicType.Integer.One();

    /// <summary><c>function(*)</c>.</summary>
    public static SequenceType SingleFunction => AnyFunctionType.Instance.One();

    /// <summary><c>function(*)?</c>.</summary>
    public static SequenceType OptionalFunctionItem => AnyFunctionType.Instance.ZeroOrOne();

    /// <summary><c>function(*)*</c>.</summary>
    public static SequenceType FunctionItemSequence => AnyFunctionType.Instance.ZeroOrMore();

    /// <summary><c>empty-sequence()</c>.</summary>
    public static SequenceType EmptySequence { get; } = new(ErrorType.Instance, StaticProperty.Empty);

    /// <summary><c>item()+</c>.</summary>
    public static SequenceType NonEmptySequence => AnyItemType.Instance.OneOrMore();

    /// <summary>The type of an expression that never returns (Java <c>VOID</c>).</summary>
    public static SequenceType Void { get; } = new(ErrorType.Instance, StaticProperty.AllowsMany);

    /// <summary>
    /// A sequence type, reusing the cached one where the item type keeps them.
    /// </summary>
    /// <param name="primaryType">The item type.</param>
    /// <param name="cardinality">The cardinality.</param>
    public static SequenceType MakeSequenceType(IItemType primaryType, int cardinality)
    {
        if (primaryType is IItemTypeWithSequenceTypeCache bat)
        {
            switch (cardinality)
            {
                case StaticProperty.ExactlyOne:
                    return bat.One();
                case StaticProperty.AllowsZeroOrOne:
                    return bat.ZeroOrOne();
                case StaticProperty.AllowsZeroOrMore:
                    return bat.ZeroOrMore();
                case StaticProperty.AllowsOneOrMore:
                    return bat.OneOrMore();
            }
        }
        if (cardinality == StaticProperty.AllowsZero)
        {
            return EmptySequence;
        }
        return new SequenceType(primaryType, cardinality);
    }

    /// <summary>Exactly one item of a type (Java <c>one</c>).</summary>
    /// <param name="itemType">The item type.</param>
    public static SequenceType MakeOne(IItemType itemType) => new(itemType, StaticProperty.ExactlyOne);

    /// <summary>Zero or one item of a type (Java <c>optional</c>).</summary>
    /// <param name="itemType">The item type.</param>
    public static SequenceType MakeOptional(IItemType itemType) => new(itemType, StaticProperty.AllowsZeroOrOne);

    /// <summary>Zero or more items of a type (Java <c>zeroOrMore</c>).</summary>
    /// <param name="itemType">The item type.</param>
    public static SequenceType MakeZeroOrMore(IItemType itemType) => new(itemType, StaticProperty.AllowsZeroOrMore);

    /// <summary>One or more items of a type (Java <c>oneOrMore</c>).</summary>
    /// <param name="itemType">The item type.</param>
    public static SequenceType MakeOneOrMore(IItemType itemType) => new(itemType, StaticProperty.AllowsOneOrMore);

    /// <summary>The item type.</summary>
    public IItemType PrimaryType { get; }

    /// <summary>The cardinality (<see cref="StaticProperty"/> bits).</summary>
    public int Cardinality { get; }

    /// <summary>Whether a value matches the sequence type.</summary>
    /// <param name="value">The value.</param>
    public bool Matches(IGroundedValue value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        if (ReferenceEquals(this, AnySequence))
        {
            return true;
        }
        if (value is IItem it)
        {
            return PrimaryType.Matches(it);
        }
        var count = 0;
        var iter = value.Iterate();
        for (var item = iter.Next(); item is not null; item = iter.Next())
        {
            count++;
            if (!PrimaryType.Matches(item))
            {
                return false;
            }
        }
        return !((count == 0 && !Value.Cardinality.AllowsZero(Cardinality))
                 || (count > 1 && !Value.Cardinality.AllowsMany(Cardinality)));
    }

    /// <summary>Why a value doesn't match, for an error message, or null if there's nothing to add.</summary>
    /// <param name="value">The value.</param>
    public string? ExplainMismatch(IGroundedValue value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        var count = 0;
        var iter = value.Iterate();
        for (var item = iter.Next(); item is not null; item = iter.Next())
        {
            count++;
            if (!PrimaryType.Matches(item))
            {
                var s = "The " + Expr.Parser.RoleDiagnostic.Ordinal(count) + " item is not an instance of the required type";
                var more = PrimaryType.ExplainMismatch(item);
                if (more is not null)
                {
                    s = count == 1 ? more : s + ". " + more;
                }
                else if (count == 1)
                {
                    return null; // nothing new to say
                }
                return s;
            }
        }
        if (count == 0 && !Value.Cardinality.AllowsZero(Cardinality))
        {
            return "The type does not allow an empty sequence";
        }
        if (count > 1 && !Value.Cardinality.AllowsMany(Cardinality))
        {
            return "The type does not allow a sequence of more than one item";
        }
        return null;
    }

    /// <summary>The sequence type in XPath syntax, such as <c>xs:integer*</c>.</summary>
    public override string ToString() =>
        Cardinality == StaticProperty.AllowsZero
            ? "empty-sequence()"
            : PrimaryType + Value.Cardinality.GetOccurrenceIndicator(Cardinality);

    /// <summary>The sequence type as written in an export file.</summary>
    public string ToExportString() =>
        Cardinality == StaticProperty.AllowsZero
            ? "empty-sequence()"
            : PrimaryType.ToExportString() + Value.Cardinality.GetOccurrenceIndicator(Cardinality);

    /// <summary>The sequence type's alphacode (see <see cref="AlphaCode"/>).</summary>
    public string ToAlphaCode() => AlphaCode.FromSequenceType(this);

    /// <inheritdoc/>
    public override int GetHashCode() => PrimaryType.GetHashCode() ^ Cardinality;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as SequenceType);

    /// <summary>Whether two sequence types have the same normalized item type and cardinality.</summary>
    /// <param name="other">The other sequence type.</param>
    public bool Equals(SequenceType? other) =>
        other is not null
        && PrimaryType.NormalizeItemType().Equals(other.PrimaryType.NormalizeItemType())
        && Cardinality == other.Cardinality;

    /// <summary>This sequence type with its item type normalized.</summary>
    public SequenceType NormalizeSequenceType()
    {
        var it2 = PrimaryType.NormalizeItemType();
        return ReferenceEquals(it2, PrimaryType) ? this : new SequenceType(it2, Cardinality);
    }

    /// <summary>Whether two sequence types are the same type.</summary>
    /// <param name="other">The other sequence type.</param>
    /// <param name="th">The type hierarchy.</param>
    public bool IsSameType(SequenceType other, TypeHierarchy th)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (th is null)
        {
            throw new ArgumentNullException(nameof(th));
        }
        return Cardinality == other.Cardinality && th.Relationship(PrimaryType, other.PrimaryType) == Affinity.SameType;
    }
}
