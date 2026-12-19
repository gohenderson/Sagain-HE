// Ported from net/sf/saxon/ma/map/AbstractFixedMap.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Expr;
using Sagain.Expr.Sort;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Ma.Map;

/// <summary>
/// A map whose entries are held in arrays, in order, with an index from keys to positions
/// (built when first needed). Changing one gives a <see cref="DeltaMap"/>.
/// </summary>
internal abstract class AbstractFixedMap : MapWithTypeCache
{
    private readonly object _lock = new();

    /// <summary>The values, in order.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "Shared with the subclasses, as the Java's protected field.")]
    protected IGroundedValue[] Values { get; set; } = [];

    /// <summary>The index from keys (as map keys) to positions, or null until it is built.</summary>
    protected Dictionary<IAtomicMatchKey, int>? Index { get; set; }

    private sealed class FixedMapBuilder : GeneralMapBuilder
    {
        public FixedMapBuilder(int specVersion)
            : base(specVersion)
        {
        }

        public override MapItem GetCompletedMap()
        {
            if (KeyList.Count == 0)
            {
                return EmptyMap.GetInstance(SpecVersion);
            }
            if (KeyList.Count == 1)
            {
                return new SingleEntryMap(KeyList[0], ValueList[0], SpecVersion);
            }
            var keyArray = KeyList.ToArray();
            var valueArray = ValueList.ToArray();
            var index = new Dictionary<IAtomicMatchKey, int>(keyArray.Length);
            for (var i = 0; i < keyArray.Length; i++)
            {
                var isNew = PutOffsetIfAbsent(index, keyArray[i].AsMapKey(SpecVersion)!, i);
                if (!isNew)
                {
                    throw new XPathException("Duplicate key " + Err.Depict(keyArray[i]) + " in map", "FOJS0003");
                }
            }
            return new FixedMap(keyArray, valueArray, index, SpecVersion);
        }

        public override MapItem GetCompletedMap(IXPathContext? context)
        {
            if (KeyList.Count == 0)
            {
                return EmptyMap.GetInstance(SpecVersion);
            }
            if (KeyList.Count == 1)
            {
                return new SingleEntryMap(KeyList[0], ValueList[0], SpecVersion);
            }
            if (!HasPossibleDuplicates(KeyList, SpecVersion))
            {
                return GetCompletedMapConfidently();
            }
            var keyList = new List<AtomicValue>(KeyList.Count);
            var valueList = new List<IGroundedValue>(KeyList.Count);
            var index = new Dictionary<IAtomicMatchKey, int>(KeyList.Count);
            var serial = 0;
            for (var i = 0; i < KeyList.Count; i++)
            {
                var key = KeyList[i].AsMapKey(SpecVersion)!;
                var isNew = PutOffsetIfAbsent(index, key, i);
                if (isNew)
                {
                    index[key] = serial++;
                    keyList.Add(KeyList[i]);
                    valueList.Add(ValueList[i]);
                }
                else if (Combiner is null)
                {
                    throw new XPathException("Duplicate key " + Err.Depict(KeyList[i]) + " in map");
                }
                else
                {
                    IGroundedValue newVal;
                    var offset = -1;
                    try
                    {
                        offset = GetOffset(index, key);
                        newVal = Combiner(valueList[offset], ValueList[i], context);
                    }
                    catch (XPathException e)
                    {
                        throw new XPathException("Duplicate key " + Err.Depict(KeyList[i])
                                                 + " in map. First value: "
                                                 + Err.DepictSequence(valueList[offset]) + "; second value: "
                                                 + Err.DepictSequence(ValueList[i]), e).WithErrorCode(e.ErrorCodeQName);
                    }
                    keyList[offset] = KeyList[i];
                    valueList[offset] = newVal;
                }
            }
            return new FixedMap(keyList.ToArray(), valueList.ToArray(), index, SpecVersion);
        }

        public override MapItem GetCompletedMapConfidently()
        {
            var keyArray = KeyList.ToArray();
            var valueArray = ValueList.ToArray();
            var index = new Dictionary<IAtomicMatchKey, int>(keyArray.Length);
            for (var i = 0; i < keyArray.Length; i++)
            {
                index[keyArray[i].AsMapKey(SpecVersion)!] = i;
            }
            return new FixedMap(keyArray, valueArray, index, SpecVersion);
        }
    }

    /// <summary>A builder of fixed maps.</summary>
    /// <param name="specVersion">The XPath version whose rules decide whether keys are the same.</param>
    public static GeneralMapBuilder GetBuilder(int specVersion) => new FixedMapBuilder(specVersion);

    /// <inheritdoc/>
    public override IGroundedValue? Get(AtomicValue key)
    {
        if (key is null)
        {
            throw new ArgumentNullException(nameof(key));
        }
        EnsureIndexed();
        var offset = GetOffset(Index!, key.AsMapKey(SpecVersion)!);
        return offset < 0 ? null : Values[offset];
    }

    /// <summary>The position for a key in an index, or -1.</summary>
    /// <param name="index">The index.</param>
    /// <param name="key">The key.</param>
    public static int GetOffset(Dictionary<IAtomicMatchKey, int> index, IAtomicMatchKey key) =>
        (index ?? throw new ArgumentNullException(nameof(index))).TryGetValue(key, out var result) ? result : -1;

    /// <summary>Adds a position for a key to an index, unless the key is already there.</summary>
    /// <param name="index">The index.</param>
    /// <param name="key">The key.</param>
    /// <param name="value">The position.</param>
    /// <returns>Whether the key was added.</returns>
    public static bool PutOffsetIfAbsent(Dictionary<IAtomicMatchKey, int> index, IAtomicMatchKey key, int value)
    {
        if (index is null)
        {
            throw new ArgumentNullException(nameof(index));
        }
        if (!index.ContainsKey(key))
        {
            index[key] = value;
            return true;
        }
        return false;
    }

    /// <summary>The position of a key, or -1.</summary>
    /// <param name="key">The key.</param>
    public int GetPosition(AtomicValue key)
    {
        if (key is null)
        {
            throw new ArgumentNullException(nameof(key));
        }
        EnsureIndexed();
        return GetOffset(Index!, key.AsMapKey(SpecVersion)!);
    }

    /// <summary>Builds the index, if it isn't built yet.</summary>
    protected void EnsureIndexed()
    {
        lock (_lock)
        {
            if (Index is null)
            {
                var index = new Dictionary<IAtomicMatchKey, int>(Size);
                for (var i = 0; i < Size; i++)
                {
                    index[GetKey(i).AsMapKey(SpecVersion)!] = i;
                }
                Index = index;
            }
        }
    }

    /// <inheritdoc/>
    public override int Size => Values.Length;

    /// <summary>The key at a position.</summary>
    /// <param name="position">The position (from 0).</param>
    protected internal abstract AtomicValue GetKey(int position);

    /// <summary>The value at a position.</summary>
    /// <param name="position">The position (from 0).</param>
    protected internal IGroundedValue GetValue(int position) => Values[position];

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair> KeyValuePairs()
    {
        for (var offset = 0; offset < Values.Length; offset++)
        {
            yield return new KeyValuePair(GetKey(offset), Values[offset]);
        }
    }

    /// <inheritdoc/>
    public override MapItem Put(AtomicValue key, IGroundedValue value)
    {
        var newMap = new DeltaMap(this);
        newMap.SetKnownType(KnownKeyType, KnownValueType);
        return newMap.Put(key, value);
    }

    /// <inheritdoc/>
    public override MapItem Remove(AtomicValue key)
    {
        if (Get(key) is null)
        {
            return this;
        }
        var newMap = new DeltaMap(this);
        newMap.SetKnownType(KnownKeyType, KnownValueType);
        return newMap.Remove(key);
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        var sb = new StringBuilder("{");
        var i = 0;
        foreach (var kvp in KeyValuePairs())
        {
            if (i++ != 0)
            {
                sb.Append(", ");
            }
            sb.Append(Err.Depict(kvp.Key)).Append(": ").Append(Err.DepictSequence(kvp.Value));
            if (i > 7)
            {
                sb.Append(" ...");
                break;
            }
        }
        sb.Append('}');
        return sb.ToString();
    }
}
