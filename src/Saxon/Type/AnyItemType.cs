// Ported from net/sf/saxon/type/AnyItemType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;
using Saxon.Value;

namespace Saxon.Type;

/// <summary>The item type <c>item()</c>, which matches every item. (Java <c>AnyItemType</c>, an enum with one instance.)</summary>
/// <remarks>Not yet ported: <c>asChoiceItemType</c> and <c>getCoercionPlan</c> (<c>type.coercion</c>).</remarks>
public sealed class AnyItemType : IItemTypeWithSequenceTypeCache
{
    private readonly SequenceTypeCache _cache;

    private AnyItemType()
    {
        _cache = new SequenceTypeCache(this);
    }

    /// <summary>The only instance.</summary>
    public static AnyItemType Instance { get; } = new();

    /// <inheritdoc/>
    public Genre Genre => Genre.Any;

    /// <inheritdoc/>
    public UType UType => UType.Any;

    /// <inheritdoc/>
    public bool IsAtomicType => false;

    /// <inheritdoc/>
    public bool IsPlainType => false;

    /// <inheritdoc/>
    public string BasicAlphaCode => "";

    /// <inheritdoc/>
    public string ToExportString() => ToString();

    /// <inheritdoc/>
    public IItemType NormalizeItemType() => this;

    /// <summary>Always true.</summary>
    public bool Matches(IItem item) => true;

    /// <inheritdoc/>
    public IItemType PrimitiveItemType => this;

    /// <inheritdoc/>
    public int PrimitiveType => SaxonType.Item;

    /// <inheritdoc/>
    public IPlainType AtomizedItemType => BuiltInAtomicType.AnyAtomic;

    /// <summary>Whether items of the type can be atomized: true.</summary>
    public bool IsAtomizable => true;

    /// <inheritdoc/>
    public double DefaultPriority => -1;

    /// <inheritdoc/>
    public double NormalizedDefaultPriority => 0;

    /// <summary>Always null: every item matches.</summary>
    /// <param name="item">The item.</param>
    public string? ExplainMismatch(IItem item) => null;

    /// <inheritdoc/>
    public Coercion.CoercionPlan? GetCoercionPlan(int version) => Coercion.ItemCheckingPlan.Instance;

    /// <summary><c>item()</c>.</summary>
    public override string ToString() => "item()";

    /// <inheritdoc/>
    public SequenceType One() => _cache.One;

    /// <inheritdoc/>
    public SequenceType ZeroOrOne() => _cache.ZeroOrOne;

    /// <inheritdoc/>
    public SequenceType OneOrMore() => _cache.OneOrMore;

    /// <inheritdoc/>
    public SequenceType ZeroOrMore() => _cache.ZeroOrMore;
}
