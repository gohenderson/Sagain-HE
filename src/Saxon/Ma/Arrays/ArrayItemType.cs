// Ported from net/sf/saxon/ma/arrays/ArrayItemType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Ma.Arrays;

/// <summary>An array type: <c>array(*)</c>, or <c>array(T)</c> for a member type <c>T</c>.</summary>
/// <remarks>
/// Not ported: the XPath 4.0 coercion plan (<c>ArrayCoercionPlan</c>), which Saxon-HE's XPath
/// 3.1 never asks for, and <c>makeFunctionSequenceCoercer</c> (not used by XPath, as for
/// <c>MapType</c>).
/// </remarks>
internal class ArrayItemType : AnyFunctionType
{
    /// <summary>The type <c>array(*)</c>.</summary>
    public static readonly ArrayItemType AnyArrayType = new(SequenceType.AnySequence);

    /// <summary>The sequence type <c>array(*)</c>, exactly one.</summary>
    public static readonly SequenceType SingleArray = SequenceType.MakeSequenceType(AnyArrayType, StaticProperty.ExactlyOne);

    /// <summary>Creates an array type.</summary>
    /// <param name="memberType">The member type.</param>
    public ArrayItemType(SequenceType memberType) =>
        MemberType = memberType ?? throw new ArgumentNullException(nameof(memberType));

    /// <inheritdoc/>
    public override Genre Genre => Genre.Array;

    /// <summary>The member type.</summary>
    public SequenceType MemberType { get; }

    /// <inheritdoc/>
    public override bool IsMapType => false;

    /// <inheritdoc/>
    public override bool IsArrayType => true;

    /// <inheritdoc/>
    public override string BasicAlphaCode => "FA";

    /// <summary>Arrays can be atomized.</summary>
    public override bool IsAtomizable => true;

    /// <inheritdoc/>
    public override IPlainType AtomizedItemType => MemberType.PrimaryType.AtomizedItemType;

    /// <summary>The arity of the array as a function: one.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Java's getArity(), an instance method.")]
    public int Arity => 1;

    /// <summary>A call on the array takes an integer.</summary>
    public override SequenceType[]? ArgumentTypes => [BuiltInAtomicType.Integer.One()];

    /// <inheritdoc/>
    public override double DefaultPriority => ReferenceEquals(this, AnyArrayType) ? -0.25 : 0;

    /// <inheritdoc/>
    public override bool Matches(IItem item)
    {
        if (item is not ArrayItem array)
        {
            return false;
        }
        if (ReferenceEquals(this, AnyArrayType))
        {
            return true;
        }
        foreach (var s in array.Members())
        {
            if (!MemberType.Matches(s))
            {
                return false;
            }
        }
        return true;
    }

    /// <inheritdoc/>
    public override SequenceType ResultType => MemberType;

    /// <inheritdoc/>
    public override string ToString() => Equals(AnyArrayType) ? "array(*)" : "array(" + MemberType + ")";

    /// <inheritdoc/>
    public override string ToExportString() => Equals(AnyArrayType) ? "array(*)" : "array(" + MemberType.ToExportString() + ")";

    /// <inheritdoc/>
    public override bool Equals(object? obj) =>
        ReferenceEquals(this, obj) || (obj is ArrayItemType f2 && MemberType.Equals(f2.MemberType));

    /// <inheritdoc/>
    public override int GetHashCode() => MemberType.GetHashCode();

    /// <inheritdoc/>
    public override Affinity Relationship(IFunctionItemType other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (ReferenceEquals(other, Instance))
        {
            return Affinity.SubsumedBy;
        }
        if (Equals(other))
        {
            return Affinity.SameType;
        }
        if (ReferenceEquals(other, AnyArrayType))
        {
            return Affinity.SubsumedBy;
        }
        if (other.IsMapType)
        {
            return Affinity.Disjoint;
        }
        if (other is ArrayItemType a2)
        {
            // See bug 3720. Array types are never disjoint, because the empty array
            // is an instance of every array type
            var rel = Subsumption.SequenceTypeRelationship(MemberType, a2.MemberType);
            return rel == Affinity.Disjoint ? Affinity.Overlaps : rel;
        }
        var r = new SpecificFunctionType(ArgumentTypes!, ResultType).Relationship(other);
        return r switch
        {
            Affinity.Disjoint => Affinity.Disjoint,
            Affinity.Overlaps => Affinity.Overlaps,
            Affinity.SubsumedBy => Affinity.SubsumedBy,
            Affinity.SameType => Affinity.SubsumedBy,
            _ => Affinity.Overlaps, // Subsumes
        };
    }

    /// <inheritdoc/>
    public override string? ExplainMismatch(IItem item)
    {
        if (item is ArrayItem array)
        {
            for (var i = 0; i < array.ArrayLength; i++)
            {
                var member = array.Get(i);
                if (!MemberType.Matches(member))
                {
                    var s = "The " + RoleDiagnostic.Ordinal(i + 1) +
                            " member of the supplied array {" +
                            Err.DepictSequence(member) +
                            "} does not match the required member type " +
                            MemberType;
                    var more = MemberType.ExplainMismatch(member);
                    if (more is not null)
                    {
                        s = s + ". " + more;
                    }
                    return s;
                }
            }
        }
        return null;
    }
}
