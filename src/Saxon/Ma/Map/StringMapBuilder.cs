// Ported from net/sf/saxon/ma/map/StringMapBuilder.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Expr.Sort;
using Saxon.Om;
using Saxon.Str;
using Saxon.Trans;
using Saxon.Value;

namespace Saxon.Ma.Map;

/// <summary>Builds a map whose keys are all strings.</summary>
internal class StringMapBuilder
{
    private readonly List<UnicodeString> _keys;
    private readonly List<IGroundedValue> _values;
    private readonly int _specVersion;
    private MapFunctionSet.OnDuplicatesAction? _combiner;
    private IXPathContext? _context;

    /// <summary>Creates a builder.</summary>
    /// <param name="specVersion">The XPath version whose rules decide whether keys are the same.</param>
    public StringMapBuilder(int specVersion)
    {
        _keys = [];
        _values = [];
        _specVersion = specVersion;
    }

    /// <summary>Creates a builder for a number of entries.</summary>
    /// <param name="size">The expected number of entries.</param>
    /// <param name="specVersion">The XPath version whose rules decide whether keys are the same.</param>
    public StringMapBuilder(int size, int specVersion)
    {
        _keys = new List<UnicodeString>(size);
        _values = new List<IGroundedValue>(size);
        _specVersion = specVersion;
    }

    /// <summary>Sets what to do with duplicate keys.</summary>
    /// <param name="combiner">The action, or null to make them an error.</param>
    public void SetCombiner(MapFunctionSet.OnDuplicatesAction? combiner) => _combiner = combiner;

    /// <summary>Sets the dynamic context for the duplicates action.</summary>
    /// <param name="context">The context.</param>
    public void SetContext(IXPathContext? context) => _context = context;

    /// <summary>Adds an entry.</summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    public void Put(UnicodeString key, IGroundedValue value)
    {
        _keys.Add(key);
        _values.Add(value);
    }

    /// <summary>The map.</summary>
    /// <exception cref="XPathException">Duplicate keys (FOJS0003), or the duplicates action failed.</exception>
    public MapItem GetCompletedMap()
    {
        if (_keys.Count == 0)
        {
            return EmptyMap.GetInstance(_specVersion);
        }
        if (_keys.Count == 1)
        {
            return new SingleEntryMap(new StringValue(_keys[0]), _values[0], _specVersion);
        }
        if (!GeneralMapBuilder.HasPossibleDuplicates(KeyHashes(_keys), _keys.Count))
        {
            return new FixedMapWithStringKeys(_keys.ToArray(), _values.ToArray(), _specVersion, null);
        }
        var index = new Dictionary<IAtomicMatchKey, int>(_keys.Count);
        if (_combiner is null)
        {
            var keyArray = _keys.ToArray();
            var valueArray = _values.ToArray();
            var ix = 0;
            foreach (var key in keyArray)
            {
                var isNew = AbstractFixedMap.PutOffsetIfAbsent(index, key, ix);
                if (!isNew)
                {
                    throw new XPathException("Duplicate key " + Err.Wrap(key) + " in map", "FOJS0003");
                }
                ix++;
            }
            return new FixedMapWithStringKeys(keyArray, valueArray, _specVersion, index);
        }
        var keys2 = new List<UnicodeString>();
        var values2 = new List<IGroundedValue>();
        var offset = 0;
        for (var i = 0; i < _keys.Count; i++)
        {
            var key = _keys[i];
            var isNew = AbstractFixedMap.PutOffsetIfAbsent(index, key, offset);
            if (isNew)
            {
                offset++;
                keys2.Add(key);
                values2.Add(_values[i]);
            }
            else
            {
                var existing = AbstractFixedMap.GetOffset(index, key);
                values2[existing] = _combiner(values2[existing], _values[i], _context);
            }
        }
        return new FixedMapWithStringKeys(keys2.ToArray(), values2.ToArray(), _specVersion, index);
    }

    /// <summary>The map, when the keys are known to have no duplicates.</summary>
    public MapItem GetCompletedMapConfidently()
    {
        if (_keys.Count == 0)
        {
            return EmptyMap.GetInstance(_specVersion);
        }
        if (_keys.Count == 1)
        {
            return new SingleEntryMap(new StringValue(_keys[0]), _values[0], _specVersion);
        }
        return new FixedMapWithStringKeys(_keys.ToArray(), _values.ToArray(), _specVersion, null);
    }

    // The keys' 64-bit hash codes, computed as the filter reaches them.
    private static IEnumerable<long> KeyHashes(List<UnicodeString> keys)
    {
        foreach (var k in keys)
        {
            yield return k.LongHashCode();
        }
    }
}
