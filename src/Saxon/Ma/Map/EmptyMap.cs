// Ported from net/sf/saxon/ma/map/EmptyMap.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Ma.Map;

/// <summary>A map with no entries.</summary>
internal sealed class EmptyMap : MapItem
{
    /// <summary>The empty map with XPath 3.1's rules for keys.</summary>
    public static readonly EmptyMap Instance31 = new(31);

    /// <summary>The empty map with XPath 4.0's rules for keys.</summary>
    public static readonly EmptyMap Instance40 = new(40);

    private EmptyMap(int specVersion) => SpecVersion = specVersion;

    /// <summary>The empty map for an XPath version.</summary>
    /// <param name="version">The version, such as 31.</param>
    public static EmptyMap GetInstance(int version) => version >= 40 ? Instance40 : Instance31;

    /// <inheritdoc/>
    public override IGroundedValue? Get(AtomicValue key) => null;

    /// <inheritdoc/>
    public override int Size => 0;

    /// <inheritdoc/>
    public override bool IsEmpty => true;

    /// <inheritdoc/>
    public override IAtomicIterator Keys() => EmptyAtomicIterator.Instance;

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair> KeyValuePairs() => [];

    /// <inheritdoc/>
    public override MapItem Put(AtomicValue key, IGroundedValue value) => new SingleEntryMap(key, value, SpecVersion);

    /// <inheritdoc/>
    public override MapItem Remove(AtomicValue key) => this;

    /// <inheritdoc/>
    public override bool Conforms(IPlainType keyType, SequenceType valueType) => true;

    /// <inheritdoc/>
    public override IItemType GetItemType(TypeHierarchy th) => MapType.EmptyMapType;

    /// <inheritdoc/>
    public override string ToString() => "map{}";
}
