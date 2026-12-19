// Ported from net/sf/saxon/ma/map/DeltaMap.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Value;

namespace Sagain.Ma.Map;

/// <summary>
/// A map made by changing a fixed map: the fixed map, with the positions removed and the values
/// replaced, and a map of the entries added.
/// </summary>
internal class DeltaMap : MapWithTypeCache
{
    private readonly AbstractFixedMap _fixedMap;
    private readonly MapItem _additionalEntries;
    private readonly ReplacementsList _replacements;
    private readonly RemovalsList _removals;

    /// <summary>Creates a map with the same entries as a fixed map.</summary>
    /// <param name="fixedMap">The fixed map.</param>
    public DeltaMap(AbstractFixedMap fixedMap)
        : this(fixedMap ?? throw new ArgumentNullException(nameof(fixedMap)), RemovalsList.Empty, ReplacementsList.Empty,
            EmptyMap.GetInstance(fixedMap.SpecVersion))
    {
    }

    private DeltaMap(AbstractFixedMap fixedMap, RemovalsList removals, ReplacementsList replacements, MapItem additionalEntries)
    {
        SpecVersion = fixedMap.SpecVersion;
        _fixedMap = fixedMap;
        _additionalEntries = additionalEntries;
        _removals = removals;
        _replacements = replacements;
    }

    /// <inheritdoc/>
    public override IGroundedValue? Get(AtomicValue key)
    {
        var value = _additionalEntries.Get(key);
        if (value is not null)
        {
            return value;
        }
        var offset = _fixedMap.GetPosition(key);
        if (offset >= 0)
        {
            var replacement = _replacements.Get(offset);
            if (replacement is not null)
            {
                return replacement;
            }
            if (_removals.Contains(offset))
            {
                return null;
            }
            return _fixedMap.GetValue(offset);
        }
        return null;
    }

    /// <inheritdoc/>
    public override int Size => _fixedMap.Size - _removals.Size + _additionalEntries.Size;

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair> KeyValuePairs()
    {
        // The fixed map's entries (as the Java's FixedMapIterator), then the added ones.
        for (var p = 0; p < _fixedMap.Size; p++)
        {
            var key = _fixedMap.GetKey(p);
            var replacement = _replacements.Get(p);
            if (replacement is not null)
            {
                yield return new KeyValuePair(key, replacement);
            }
            else if (!_removals.Contains(p))
            {
                yield return new KeyValuePair(key, _fixedMap.GetValue(p));
            }
        }
        foreach (var kvp in _additionalEntries.KeyValuePairs())
        {
            yield return kvp;
        }
    }

    /// <inheritdoc/>
    public override MapItem Put(AtomicValue key, IGroundedValue value)
    {
        var offset = _fixedMap.GetPosition(key);
        if (offset >= 0)
        {
            var replacements2 = _replacements.Put(offset, value);
            var removals2 = _removals.Remove(offset);
            return new DeltaMap(_fixedMap, removals2, replacements2, _additionalEntries);
        }
        var additional2 = _additionalEntries.Put(key, value);
        return new DeltaMap(_fixedMap, _removals, _replacements, additional2);
    }

    /// <inheritdoc/>
    public override MapItem Remove(AtomicValue key)
    {
        if (_additionalEntries.Get(key) is not null)
        {
            var additional2 = _additionalEntries.Remove(key);
            return new DeltaMap(_fixedMap, _removals, _replacements, additional2);
        }
        var offset = _fixedMap.GetPosition(key);
        if (offset >= 0)
        {
            var replacements2 = _replacements.Remove(offset);
            var removals2 = _removals.Add(offset);
            return new DeltaMap(_fixedMap, removals2, replacements2, _additionalEntries);
        }
        return this;
    }
}
