// Ported from net/sf/saxon/ma/map/MapWithTypeCache.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Type;
using Sagain.Value;

namespace Sagain.Ma.Map;

/// <summary>A map that remembers a type its entries are known to conform to, to answer <see cref="Conforms"/> quickly.</summary>
internal abstract class MapWithTypeCache : MapItem
{
    /// <summary>A key type the keys are known to conform to, or null.</summary>
    protected IPlainType? KnownKeyType { get; private set; }

    /// <summary>A value type the values are known to conform to, or null.</summary>
    protected SequenceType? KnownValueType { get; private set; }

    /// <summary>Records the types the entries are known to conform to.</summary>
    /// <param name="keyType">The key type, or null.</param>
    /// <param name="valueType">The value type, or null.</param>
    protected internal void SetKnownType(IPlainType? keyType, SequenceType? valueType)
    {
        KnownKeyType = keyType;
        KnownValueType = valueType;
    }

    /// <inheritdoc/>
    public override bool Conforms(IPlainType keyType, SequenceType valueType)
    {
        if (keyType is null)
        {
            throw new ArgumentNullException(nameof(keyType));
        }
        if (valueType is null)
        {
            throw new ArgumentNullException(nameof(valueType));
        }
        if (KnownKeyType is not null)
        {
            var affinityKeyRelationship = Subsumption.ComputeRelationship(keyType, KnownKeyType);
            var ok = affinityKeyRelationship is Affinity.SameType or Affinity.Subsumes;
            if (ok)
            {
                var valueTypeRelationship = Subsumption.SequenceTypeRelationship(valueType, KnownValueType!);
                ok = valueTypeRelationship is Affinity.SameType or Affinity.Subsumes;
            }
            if (ok)
            {
                return true;
            }
        }
        foreach (var pair in KeyValuePairs())
        {
            if (!keyType.Matches(pair.Key) || !valueType.Matches(pair.Value))
            {
                return false;
            }
        }
        KnownKeyType = keyType;
        KnownValueType = valueType;
        return true;
    }
}
