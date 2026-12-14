// Ported from net/sf/saxon/type/ChoiceItemType.java (in part) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Saxon.Om;
using Saxon.Pattern;
using Saxon.Type.GNode;

namespace Saxon.Type;

/// <summary>
/// A choice of item types, written <c>(A|B|C)</c> in XPath 4.0. Saxon also uses it inside the
/// processor for node tests that match several kinds of node, such as <c>node()</c> on the
/// child axis.
/// </summary>
/// <remarks>
/// Not ported: <c>makeChoiceItemType</c>, which only XPath 4.0's parser calls (XPath 4.0 needs
/// Saxon-PE). .NET Framework has no default interface methods, so
/// the Java's <c>ItemType.asChoiceItemType()</c> is the static <see cref="AsChoice"/> here.
/// </remarks>
internal class ChoiceItemType : IItemType
{
    private readonly object _lock = new();
    private ChoiceItemType? _expanded;
    private UType? _uType;

    /// <summary>Creates a choice of the given member types.</summary>
    /// <param name="memberTypes">The members.</param>
    public ChoiceItemType(IReadOnlyList<IItemType> memberTypes)
    {
        MemberTypes = memberTypes ?? throw new ArgumentNullException(nameof(memberTypes));
    }

    /// <summary>A choice of the given member types.</summary>
    /// <param name="memberTypes">The members.</param>
    public static ChoiceItemType Of(params IItemType[] memberTypes) => new(memberTypes);

    /// <summary>A choice of the item types of each primitive type in a UType.</summary>
    /// <param name="uType">The UType.</param>
    public static ChoiceItemType Of(UType uType)
    {
        if (uType is null)
        {
            throw new ArgumentNullException(nameof(uType));
        }
        var members = new List<IItemType>();
        foreach (var primitive in uType.Decompose())
        {
            members.Add(UType.ToItemType(primitive));
        }
        return new ChoiceItemType(members);
    }

    /// <summary>
    /// A type as a choice: the type itself if it's a choice, otherwise a choice of the types it
    /// stands for (Java <c>ItemType.asChoiceItemType()</c> and its overrides).
    /// </summary>
    /// <param name="type">The type.</param>
    public static ChoiceItemType AsChoice(IItemType type) => type switch
    {
        null => throw new ArgumentNullException(nameof(type)),
        ChoiceItemType c => c,
        AnyItemType => ChoiceOfAny,
        AnyGNodeType => ChoiceOfGNode,
        AnyXNodeType => ChoiceOfXNode,
        BuiltInAtomicType b when ReferenceEquals(b, BuiltInAtomicType.AnyAtomic) => ChoiceOfAtomic,
        _ => Of(type),
    };

    /// <summary>The member types.</summary>
    public IReadOnlyList<IItemType> MemberTypes { get; }

    /// <summary>The member types (Java <c>getAlternatives</c>, from <c>ChoiceType</c>).</summary>
    public IEnumerable<IItemType> Alternatives => MemberTypes;

    /// <inheritdoc/>
    public virtual Genre Genre
    {
        get
        {
            var u = UType;
            if (UType.AnyAtomic.Subsumes(u))
            {
                return Genre.Atomic;
            }
            if (UType.XNode.Subsumes(u))
            {
                return Genre.XNode;
            }
            if (UType.Function.Subsumes(u))
            {
                return Genre.Function;
            }
            return UType.Extension.Subsumes(u) ? Genre.External : Genre.Any;
        }
    }

    /// <summary>A description of the type, for messages.</summary>
    public virtual string Description => ToString();

    /// <inheritdoc/>
    public virtual bool IsAtomicType => false;

    /// <inheritdoc/>
    public virtual bool IsPlainType => false;

    /// <summary>Whether this is a built-in type: false.</summary>
    public virtual bool IsBuiltInType => false;

    /// <summary>Whether this is a list type: false.</summary>
    public virtual bool IsListType => false;

    /// <summary>Whether this is a union type (its variety is union): true.</summary>
    public virtual bool IsUnionType => true;

    /// <summary>Whether some member type satisfies a condition.</summary>
    /// <param name="condition">The condition.</param>
    public bool SomeMemberTypeSatisfies(Func<IItemType, bool> condition)
    {
        foreach (var member in MemberTypes)
        {
            if (condition(member))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>The choice without the members that satisfy a condition (or the one member left).</summary>
    /// <param name="condition">The condition.</param>
    public IItemType Eliminating(Func<IItemType, bool> condition)
    {
        var newList = new List<IItemType>(MemberTypes.Count);
        foreach (var member in MemberTypes)
        {
            if (!condition(member))
            {
                newList.Add(member);
            }
        }
        return newList.Count == 1 ? newList[0] : new ChoiceItemType(newList);
    }

    /// <inheritdoc/>
    public virtual UType UType
    {
        get
        {
            lock (_lock)
            {
                if (_uType is null)
                {
                    var u = UType.Void;
                    foreach (var member in MemberTypes)
                    {
                        u = u.Union(member.UType);
                    }
                    _uType = u;
                }
                return _uType;
            }
        }
    }

    /// <inheritdoc/>
    public virtual string BasicAlphaCode => "U";

    /// <inheritdoc/>
    public virtual bool Matches(IItem item)
    {
        foreach (var member in MemberTypes)
        {
            if (member.Matches(item))
            {
                return true;
            }
        }
        return false;
    }

    /// <inheritdoc/>
    public virtual IItemType PrimitiveItemType
    {
        get
        {
            var primitives = new HashSet<IItemType>();
            IItemType? lastPrimitive = null;
            var allXNodes = true;
            var allAtomic = true;
            foreach (var member in MemberTypes)
            {
                var prim = member.PrimitiveItemType;
                primitives.Add(prim);
                lastPrimitive = prim;
                if (prim is not IAtomicType)
                {
                    allAtomic = false;
                }
                if (prim is not XNodeType)
                {
                    allXNodes = false;
                }
            }
            if (primitives.Count == 1)
            {
                return lastPrimitive!;
            }
            if (allAtomic)
            {
                return BuiltInAtomicType.AnyAtomic;
            }
            return allXNodes ? AnyXNodeType.Instance : AnyItemType.Instance;
        }
    }

    /// <summary>
    /// The choice as a <see cref="MultipleNodeKindTest"/>, or null if a member isn't a node
    /// kind test.
    /// </summary>
    public MultipleNodeKindTest? ToMultipleNodeKindTest()
    {
        var combined = UType.Void;
        foreach (var member in MemberTypes)
        {
            if (member is NodeKindType kind)
            {
                combined = combined.Union(kind.UType);
            }
            else if (member is Ma.JNode.AnyJNodeType)
            {
                combined = combined.Union(UType.JNode);
            }
            else
            {
                return null;
            }
        }
        return new MultipleNodeKindTest(combined);
    }

    /// <inheritdoc/>
    public virtual int PrimitiveType => PrimitiveItemType.PrimitiveType;

    /// <inheritdoc/>
    public virtual IPlainType AtomizedItemType => BuiltInAtomicType.AnyAtomic;

    /// <inheritdoc/>
    public virtual bool IsAtomizable
    {
        get
        {
            foreach (var member in MemberTypes)
            {
                if (member.IsAtomizable)
                {
                    return true;
                }
            }
            return false;
        }
    }

    /// <inheritdoc/>
    public virtual double DefaultPriority
    {
        get
        {
            var result = double.NegativeInfinity;
            foreach (var t in MemberTypes)
            {
                result = Math.Max(result, t.DefaultPriority);
            }
            return result;
        }
    }

    /// <inheritdoc/>
    public double NormalizedDefaultPriority => (DefaultPriority + 1) / 2;

    /// <inheritdoc/>
    public IItemType NormalizeItemType() => this;

    /// <inheritdoc/>
    public override bool Equals(object? obj)
    {
        if (obj is ChoiceItemType other
            && other.MemberTypes.Count == MemberTypes.Count
            && other.UType.Equals(UType)
            && other.GetHashCode() == GetHashCode())
        {
            foreach (var member in MemberTypes)
            {
                var foundMatch = false;
                foreach (var otherMember in other.MemberTypes)
                {
                    if (member.Equals(otherMember))
                    {
                        foundMatch = true;
                        break;
                    }
                }
                if (!foundMatch)
                {
                    return false;
                }
            }
            return true;
        }
        return false;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var h = 0x0123abcd;
        foreach (var member in MemberTypes)
        {
            h ^= member.GetHashCode();
        }
        return h;
    }

    /// <summary>The choice with any members that are themselves choices replaced by their members.</summary>
    public ChoiceItemType Expand()
    {
        lock (_lock)
        {
            if (_expanded is null)
            {
                var expanded = false;
                var members = new List<IItemType>(MemberTypes.Count);
                foreach (var member in MemberTypes)
                {
                    var asChoice = AsChoice(member);
                    if (asChoice.MemberTypes.Count > 1)
                    {
                        members.AddRange(asChoice.MemberTypes);
                        expanded = true;
                    }
                    else
                    {
                        members.Add(member);
                    }
                }
                _expanded = expanded ? new ChoiceItemType(members) : this;
            }
            return _expanded;
        }
    }

    /// <summary>The type as XPath 4.0 writes it: <c>(A|B)</c>.</summary>
    public override string ToString()
    {
        var builder = new StringBuilder("(");
        foreach (var at in MemberTypes)
        {
            builder.Append(at).Append('|');
        }
        builder.Length -= 1;
        builder.Append(')');
        return builder.ToString();
    }

    /// <inheritdoc/>
    public virtual string ToExportString() => ToString();

    /// <inheritdoc/>
    public virtual string? ExplainMismatch(IItem item) => null;

    /// <inheritdoc/>
    /// <remarks>As in the Java, the 4.0 plan whatever the version.</remarks>
    public virtual Coercion.CoercionPlan? GetCoercionPlan(int version) => Coercion.ChoiceCoercionPlan.Instance40;

    /// <summary>A choice of every kind of item: JNodes, each kind of XNode, functions and each primitive atomic type.</summary>
    public static readonly ChoiceItemType ChoiceOfAny = Of(
        Ma.JNode.AnyJNodeType.Instance,
        NodeKindType.Element,
        NodeKindType.Attribute,
        NodeKindType.Namespace,
        NodeKindType.Document,
        NodeKindType.Text,
        NodeKindType.Comment,
        NodeKindType.ProcessingInstruction,
        AnyFunctionType.Instance,
        BuiltInAtomicType.String,
        BuiltInAtomicType.AnyUri,
        BuiltInAtomicType.Decimal,
        BuiltInAtomicType.Duration,
        BuiltInAtomicType.GYear,
        BuiltInAtomicType.GYearMonth,
        BuiltInAtomicType.GMonth,
        BuiltInAtomicType.GMonthDay,
        BuiltInAtomicType.GDay,
        BuiltInAtomicType.Time,
        BuiltInAtomicType.Date,
        BuiltInAtomicType.DateTime,
        BuiltInAtomicType.DateTimeStamp,
        BuiltInAtomicType.Boolean,
        BuiltInAtomicType.Double,
        BuiltInAtomicType.Float,
        BuiltInAtomicType.HexBinary,
        BuiltInAtomicType.Base64Binary,
        BuiltInAtomicType.QName,
        BuiltInAtomicType.Notation,
        BuiltInAtomicType.UntypedAtomic);

    /// <summary>A choice of every kind of GNode: JNodes and each kind of XNode.</summary>
    public static readonly ChoiceItemType ChoiceOfGNode = Of(
        Ma.JNode.AnyJNodeType.Instance,
        NodeKindType.Element,
        NodeKindType.Attribute,
        NodeKindType.Namespace,
        NodeKindType.Document,
        NodeKindType.Text,
        NodeKindType.Comment,
        NodeKindType.ProcessingInstruction);

    /// <summary>A choice of every kind of XNode.</summary>
    public static readonly ChoiceItemType ChoiceOfXNode = Of(
        NodeKindType.Element,
        NodeKindType.Attribute,
        NodeKindType.Namespace,
        NodeKindType.Document,
        NodeKindType.Text,
        NodeKindType.Comment,
        NodeKindType.ProcessingInstruction);

    /// <summary>A choice of every primitive atomic type.</summary>
    public static readonly ChoiceItemType ChoiceOfAtomic = Of(
        BuiltInAtomicType.String,
        BuiltInAtomicType.AnyUri,
        BuiltInAtomicType.Decimal,
        BuiltInAtomicType.Duration,
        BuiltInAtomicType.GYear,
        BuiltInAtomicType.GYearMonth,
        BuiltInAtomicType.GMonth,
        BuiltInAtomicType.GMonthDay,
        BuiltInAtomicType.GDay,
        BuiltInAtomicType.Time,
        BuiltInAtomicType.Date,
        BuiltInAtomicType.DateTime,
        BuiltInAtomicType.DateTimeStamp,
        BuiltInAtomicType.Boolean,
        BuiltInAtomicType.Double,
        BuiltInAtomicType.Float,
        BuiltInAtomicType.HexBinary,
        BuiltInAtomicType.Base64Binary,
        BuiltInAtomicType.QName,
        BuiltInAtomicType.Notation,
        BuiltInAtomicType.UntypedAtomic);
}
