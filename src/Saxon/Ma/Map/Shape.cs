// Ported from net/sf/saxon/ma/map/Shape.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Str;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Ma.Map;

/// <summary>
/// The keys of a <see cref="ShapedMap"/>: a fixed list of strings, each with its slot, shared by
/// every map of the same shape.
/// </summary>
internal class Shape
{
    private readonly UnicodeString[] _keys;
    private readonly Dictionary<UnicodeString, int> _slotMap;

    /// <summary>The key <c>key</c>.</summary>
    public static readonly UnicodeString Key = new Twine8("key");

    /// <summary>The key <c>value</c>.</summary>
    public static readonly UnicodeString ValueKey = new Twine8("value");

    /// <summary>The shape of a key-value pair: <c>key</c> and <c>value</c>.</summary>
    public static readonly Shape KeyValuePair = new(Key, ValueKey);

    /// <summary>A shape with these keys, in this order.</summary>
    /// <param name="keys">The keys.</param>
    public Shape(params UnicodeString[] keys)
    {
        _keys = keys ?? throw new ArgumentNullException(nameof(keys));
        _slotMap = new Dictionary<UnicodeString, int>(keys.Length);
        for (var i = 0; i < keys.Length; i++)
        {
            _slotMap[keys[i]] = i;
        }
    }

    /// <summary>A shape with the fields of a record type, in order.</summary>
    /// <param name="recordTypeDefinition">The record type.</param>
    public Shape(RecordType recordTypeDefinition)
        : this(UnicodeStringArrayFromStringList((recordTypeDefinition ?? throw new ArgumentNullException(nameof(recordTypeDefinition))).FieldNames))
    {
    }

    // Converts a list of .NET strings to an array of Saxon Unicode strings, order preserved.
    private static UnicodeString[] UnicodeStringArrayFromStringList(IReadOnlyList<string> stringList)
    {
        var unicodeStringArray = new UnicodeString[stringList.Count];
        for (var i = 0; i < unicodeStringArray.Length; i++)
        {
            unicodeStringArray[i] = new Twine8(stringList[i]);
        }
        return unicodeStringArray;
    }

    /// <summary>The number of keys.</summary>
    public int Size => _keys.Length;

    /// <summary>The slot of a key, or -1 if it isn't one of the keys.</summary>
    /// <param name="key">The key.</param>
    public int GetSlot(UnicodeString key) => _slotMap.TryGetValue(key, out var slot) ? slot : -1;

    /// <summary>The key in a slot.</summary>
    /// <param name="slot">The slot.</param>
    public UnicodeString GetKey(int slot) => _keys[slot];

    /// <summary>The keys, as strings, in order.</summary>
    public IAtomicIterator IterateKeys() => new KeyIterator(_keys);

    /// <summary>A map of this shape.</summary>
    /// <param name="values">The values, one for each slot.</param>
    public ShapedMap Make(params IGroundedValue[] values) => new(this, values);

    private sealed class KeyIterator(UnicodeString[] keys) : IAtomicIterator
    {
        private int _position;

        public AtomicValue? Next() => _position >= keys.Length ? null : new StringValue(keys[_position++]);

        IItem? ISequenceIterator.Next() => Next();

        public void Dispose()
        {
        }
    }
}
