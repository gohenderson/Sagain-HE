// Ported from net/sf/saxon/type/LocalUnionType.java (Saxon-HE 13.1).
// Copyright (c) 2004-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type.Coercion;
using Sagain.Value;

namespace Sagain.Type;

/// <summary>
/// A union of atomic types declared locally, for example with XPath 4.0's choice item type
/// syntax <c>(a|b|c)</c>, or made internally; <see cref="NumericType"/> is one.
/// </summary>
/// <remarks>
/// The Java's member types may include XPath 4.0's enumeration types
/// (<see cref="EnumerationUnionType"/>), which need Saxon-PE; here they are atomic types.
/// </remarks>
internal class LocalUnionType : ChoiceItemType, IPlainType, IUnionType
{
    /// <summary>Creates a union type.</summary>
    /// <param name="memberTypes">The member types: atomic types.</param>
    public LocalUnionType(IReadOnlyList<IItemType> memberTypes)
        : base(memberTypes)
    {
    }

    /// <summary>The union of some atomic types.</summary>
    /// <param name="memberTypes">The member types.</param>
    public static LocalUnionType Of(params IAtomicType[] memberTypes)
    {
        var members = new List<IItemType>((memberTypes ?? throw new ArgumentNullException(nameof(memberTypes))).Length);
        members.AddRange(memberTypes);
        return new LocalUnionType(members);
    }

    /// <summary>Atomic.</summary>
    public override Genre Genre => Genre.Atomic;

    /// <summary>An invented name in the anonymous namespace, <c>U</c> followed by the hash code.</summary>
    public virtual StructuredQName TypeName =>
        new("", NamespaceUri.Anonymous, "U" + GetHashCode().ToString(CultureInfo.InvariantCulture));

    /// <summary>False: this isn't an atomic type.</summary>
    public override bool IsAtomicType => false;

    /// <summary>False: no member is a list type.</summary>
    public virtual bool ContainsListType => false;

    /// <summary>True: the members are atomic types.</summary>
    public override bool IsPlainType => true;

    /// <summary>The result of casting to this type: <c>this?</c>.</summary>
    public virtual SequenceType ResultTypeOfCast => SequenceType.MakeOptional(this);

    /// <summary>Whether a value of this type may be an <c>xs:ID</c>.</summary>
    public virtual bool IsIdType => SomeMemberTypeSatisfies(t => t is IAtomicType { IsIdType: true });

    /// <summary>Whether a value of this type may be an <c>xs:IDREF</c>.</summary>
    public virtual bool IsIdRefType => SomeMemberTypeSatisfies(t => t is IAtomicType { IsIdRefType: true });

    /// <summary>False.</summary>
    public override bool IsBuiltInType => false;

    /// <summary>False.</summary>
    public override bool IsListType => false;

    /// <summary>True.</summary>
    public override bool IsUnionType => true;

    /// <summary>Whether a member type is namespace-sensitive (QName or NOTATION).</summary>
    public virtual bool IsNamespaceSensitive => SomeMemberTypeSatisfies(t => t is IAtomicType { IsNamespaceSensitive: true });

    /// <summary>Checks a string is valid for some member type.</summary>
    /// <param name="value">The string.</param>
    /// <param name="nsResolver">Resolves namespace prefixes; or null.</param>
    /// <param name="rules">The conversion rules.</param>
    /// <returns>Null if it is, otherwise the failure.</returns>
    public virtual ValidationFailure? ValidateContent(UnicodeString value, INamespaceResolver? nsResolver, ConversionRules rules)
    {
        foreach (var at in MemberTypes)
        {
            if (((IAtomicType)at).ValidateContent(value, nsResolver, rules) is null)
            {
                return null;
            }
        }
        return new ValidationFailure(
            "Value " + Err.Wrap(value, Err.Value) + " does not match any member of union type " + this);
    }

    /// <summary>Null: a local union has no facets of its own.</summary>
    /// <param name="value">The value.</param>
    /// <param name="rules">The conversion rules.</param>
    public virtual ValidationFailure? CheckAgainstFacets(AtomicValue value, ConversionRules rules) => null;

    /// <summary>The string converted to the first member type that accepts it.</summary>
    /// <param name="value">The string.</param>
    /// <param name="resolver">Resolves namespace prefixes; or null.</param>
    /// <param name="rules">The conversion rules.</param>
    /// <exception cref="ValidationException">No member type accepts the string.</exception>
    public virtual IAtomicSequence GetTypedValue(UnicodeString value, INamespaceResolver? resolver, ConversionRules rules)
    {
        if (rules is null)
        {
            throw new ArgumentNullException(nameof(rules));
        }
        foreach (var type in MemberTypes)
        {
            Converter converter = rules.MakeStringConverter((IAtomicType)type);
            if (resolver is not null)
            {
                converter = converter.SetNamespaceResolver(resolver);
            }
            if (((StringConverter)converter).ConvertString(value) is AtomicValue outcome)
            {
                return outcome;
            }
        }
        var ve = new ValidationFailure(
            "Value " + Err.Wrap(value, Err.Value) + " does not match any member of union type " + this);
        throw ve.MakeException();
    }

    /// <summary>Whether an item is an atomic value of some member type.</summary>
    /// <param name="item">The item.</param>
    public override bool Matches(IItem item) =>
        item is AtomicValue && SomeMemberTypeSatisfies(at => at.Matches(item));

    /// <summary><c>xs:anyAtomicType</c>.</summary>
    public override IItemType PrimitiveItemType => BuiltInAtomicType.AnyAtomic;

    IAtomicType IPlainType.PrimitiveItemType => BuiltInAtomicType.AnyAtomic;

    /// <summary>The fingerprint of <c>xs:anyAtomicType</c>.</summary>
    public override int PrimitiveType => StandardNames.XsAnyAtomicType;

    /// <summary>The type itself.</summary>
    public override IPlainType AtomizedItemType => this;

    /// <summary>True.</summary>
    public override bool IsAtomizable => true;

    /// <summary>The member types, in order.</summary>
    public virtual IReadOnlyList<IPlainType> PlainMemberTypes
    {
        get
        {
            var members = new List<IPlainType>(MemberTypes.Count);
            foreach (var it in MemberTypes)
            {
                members.Add((IPlainType)it);
            }
            return members;
        }
    }

    /// <summary>The plan for a union type.</summary>
    /// <param name="version">The XPath version, such as 31.</param>
    public override CoercionPlan? GetCoercionPlan(int version) => UnionCoercionPlan.GetInstance(version);
}
