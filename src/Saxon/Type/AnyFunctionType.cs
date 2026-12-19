// Ported from net/sf/saxon/type/AnyFunctionType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Type.Coercion;
using Sagain.Value;

namespace Sagain.Type;

/// <summary>The item type <c>function(*)</c>, which every function item (maps and arrays too) matches.</summary>
internal class AnyFunctionType : IFunctionItemType, IItemTypeWithSequenceTypeCache
{
    private readonly SequenceTypeCache _cache;

    /// <summary>Creates the type (for subclasses).</summary>
    protected AnyFunctionType()
    {
        _cache = new SequenceTypeCache(this);
    }

    /// <summary>The type <c>function(*)</c>.</summary>
    public static AnyFunctionType Instance { get; } = new();

    /// <inheritdoc/>
    public virtual Genre Genre => Genre.Function;

    /// <inheritdoc/>
    public virtual UType UType => UType.Function;

    /// <inheritdoc/>
    public bool IsAtomicType => false;

    /// <inheritdoc/>
    public bool IsPlainType => false;

    /// <inheritdoc/>
    public virtual bool IsMapType => false;

    /// <inheritdoc/>
    public virtual bool IsArrayType => false;

    /// <inheritdoc/>
    public virtual double DefaultPriority => -0.5;

    /// <inheritdoc/>
    public double NormalizedDefaultPriority => (DefaultPriority + 1) / 2;

    /// <inheritdoc/>
    public virtual string BasicAlphaCode => "F";

    /// <inheritdoc/>
    public virtual CoercionPlan? GetCoercionPlan(int version) => ItemCheckingPlan.Instance;

    /// <inheritdoc/>
    public virtual SequenceType[]? ArgumentTypes => null;

    /// <inheritdoc/>
    public virtual bool Matches(IItem item) => item is IFunctionItem;

    /// <inheritdoc/>
    public IItemType PrimitiveItemType => this;

    /// <inheritdoc/>
    public int PrimitiveType => SaxonType.Function;

    /// <inheritdoc/>
    public override string ToString() => "function(*)";

    /// <inheritdoc/>
    public virtual string ToExportString() => ToString();

    /// <inheritdoc/>
    public virtual IItemType NormalizeItemType() => this;

    /// <inheritdoc/>
    public virtual IPlainType AtomizedItemType => BuiltInAtomicType.AnyAtomic;

    /// <inheritdoc/>
    public virtual bool IsAtomizable => true; // arrays can be atomized

    /// <inheritdoc/>
    public virtual Affinity Relationship(IFunctionItemType other) =>
        ReferenceEquals(other, this) ? Affinity.SameType : Affinity.Subsumes;

    /// <inheritdoc/>
    public virtual SequenceType ResultType => SequenceType.AnySequence;

    /// <inheritdoc/>
    public virtual string? ExplainMismatch(IItem item) => null;

    /// <inheritdoc/>
    public SequenceType One() => _cache.One;

    /// <inheritdoc/>
    public SequenceType ZeroOrOne() => _cache.ZeroOrOne;

    /// <inheritdoc/>
    public SequenceType OneOrMore() => _cache.OneOrMore;

    /// <inheritdoc/>
    public SequenceType ZeroOrMore() => _cache.ZeroOrMore;
}
