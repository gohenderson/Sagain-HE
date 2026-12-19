// Ported from net/sf/saxon/ma/trie/ImmutableHashTrieMap.java (Saxon-HE 13.1).
// Copyright (c) 2012 Michael Froh; released under MPL 2.0 by Saxonica Limited with permission
// from the author; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;

namespace Sagain.Ma.Trie;

/// <summary>
/// An immutable map held as a hash trie: each level of the trie takes five more bits of the
/// keys' hash codes. Putting or removing an entry copies only the path to it.
/// </summary>
/// <typeparam name="TKey">The key type (its <c>Equals</c> and <c>GetHashCode</c> decide which keys are the same).</typeparam>
/// <typeparam name="TValue">The value type.</typeparam>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1710:Identifiers should have correct suffix", Justification = "Keeps the Java's name.")]
internal abstract class ImmutableHashTrieMap<TKey, TValue> : IImmutableMap<TKey, TValue>
    where TKey : notnull
{
    // In the methods below, "shift" denotes how far (in bits) through the hash code we are
    // currently looking. At each level, we add Bits to shift.
    private const int Bits = 5;
    private const int Fanout = 1 << Bits;
    private const int Mask = Fanout - 1;

    private static readonly ImmutableHashTrieMap<TKey, TValue> EmptyNode = new EmptyHashNode();

    private protected ImmutableHashTrieMap()
    {
    }

    /// <summary>The empty map.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1000:Do not declare static members on generic types", Justification = "Keeps the Java's ImmutableHashTrieMap.empty().")]
    public static ImmutableHashTrieMap<TKey, TValue> Empty => EmptyNode;

    private static int Hash(TKey key) => EqualityComparer<TKey>.Default.GetHashCode(key);

    private static bool Same(TKey a, TKey b) => EqualityComparer<TKey>.Default.Equals(a, b);

    private static int GetBucket(int shift, TKey key) => Hash(key) >> shift & Mask;

    /// <summary>A map with an entry added or replaced.</summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    public ImmutableHashTrieMap<TKey, TValue> Put(TKey key, TValue value) => Put(0, key, value);

    /// <summary>A map without the entry for a key.</summary>
    /// <param name="key">The key.</param>
    public ImmutableHashTrieMap<TKey, TValue> Remove(TKey key) => Remove(0, key);

    IImmutableMap<TKey, TValue> IImmutableMap<TKey, TValue>.Put(TKey key, TValue value) => Put(key, value);

    IImmutableMap<TKey, TValue> IImmutableMap<TKey, TValue>.Remove(TKey key) => Remove(key);

    /// <inheritdoc/>
    /// <remarks>Java <c>get</c>, which returns null for a missing key.</remarks>
    public bool TryGetValue(TKey key, out TValue value) => TryGetValue(0, key, out value);

    private protected abstract ImmutableHashTrieMap<TKey, TValue> Put(int shift, TKey key, TValue value);

    private protected abstract ImmutableHashTrieMap<TKey, TValue> Remove(int shift, TKey key);

    private protected abstract bool TryGetValue(int shift, TKey key, out TValue value);

    private protected abstract bool IsArrayNode { get; }

    /// <inheritdoc/>
    public abstract IEnumerator<TrieKvp<TKey, TValue>> GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    // Creates a new node combining two existing nodes, whose hash codes differ.
    private static ImmutableHashTrieMap<TKey, TValue> NewArrayHashNode(int shift, int hash1,
        ImmutableHashTrieMap<TKey, TValue> subNode1, int hash2, ImmutableHashTrieMap<TKey, TValue> subNode2)
    {
        var curShift = shift;
        var h1 = hash1 >> shift & Mask;
        var h2 = hash2 >> shift & Mask;
        var buckets = new List<int>();
        while (h1 == h2)
        {
            buckets.Insert(0, h1);
            curShift += Bits;
            h1 = hash1 >> curShift & Mask;
            h2 = hash2 >> curShift & Mask;
        }
        ImmutableHashTrieMap<TKey, TValue> newNode = new BranchedArrayHashNode(h1, subNode1, h2, subNode2);
        foreach (var bucket in buckets)
        {
            newNode = new SingletonArrayHashNode(bucket, newNode);
        }
        return newNode;
    }

    // An empty map.
    private sealed class EmptyHashNode : ImmutableHashTrieMap<TKey, TValue>
    {
        private protected override ImmutableHashTrieMap<TKey, TValue> Put(int shift, TKey key, TValue value) =>
            new EntryHashNode(key, value);

        private protected override ImmutableHashTrieMap<TKey, TValue> Remove(int shift, TKey key) => this;

        private protected override bool IsArrayNode => false;

        private protected override bool TryGetValue(int shift, TKey key, out TValue value)
        {
            value = default!;
            return false;
        }

        public override IEnumerator<TrieKvp<TKey, TValue>> GetEnumerator()
        {
            yield break;
        }
    }

    // A single-entry map.
    private sealed class EntryHashNode : ImmutableHashTrieMap<TKey, TValue>
    {
        private readonly TKey _key;
        private readonly TValue _value;

        internal EntryHashNode(TKey key, TValue value)
        {
            _key = key;
            _value = value;
        }

        private protected override ImmutableHashTrieMap<TKey, TValue> Put(int shift, TKey key, TValue value)
        {
            if (Same(_key, key))
            {
                // Overwriting this entry
                return new EntryHashNode(key, value);
            }
            if (Hash(_key) == Hash(key))
            {
                // This is a collision. Return a new ListHashNode.
                return new ListHashNode(new TrieKvp<TKey, TValue>(_key, _value), new TrieKvp<TKey, TValue>(key, value));
            }
            // Split this node into an ArrayHashNode with this and the new value as entries.
            return NewArrayHashNode(shift, Hash(_key), this, Hash(key), new EntryHashNode(key, value));
        }

        private protected override ImmutableHashTrieMap<TKey, TValue> Remove(int shift, TKey key) =>
            Same(_key, key) ? EmptyNode : this;

        private protected override bool IsArrayNode => false;

        private protected override bool TryGetValue(int shift, TKey key, out TValue value)
        {
            if (Same(_key, key))
            {
                value = _value;
                return true;
            }
            value = default!;
            return false;
        }

        public override IEnumerator<TrieKvp<TKey, TValue>> GetEnumerator()
        {
            yield return new TrieKvp<TKey, TValue>(_key, _value);
        }
    }

    // A set of entries whose keys all share the same hash code.
    private sealed class ListHashNode : ImmutableHashTrieMap<TKey, TValue>
    {
        private readonly ImmutableList<TrieKvp<TKey, TValue>> _entries;

        internal ListHashNode(TrieKvp<TKey, TValue> entry1, TrieKvp<TKey, TValue> entry2)
        {
            // These entries must collide
            System.Diagnostics.Debug.Assert(Hash(entry1.Key) == Hash(entry2.Key));
            _entries = ImmutableList<TrieKvp<TKey, TValue>>.Empty.Prepend(entry1).Prepend(entry2);
        }

        private ListHashNode(ImmutableList<TrieKvp<TKey, TValue>> entries)
        {
            // Size should be at least 2
            System.Diagnostics.Debug.Assert(!entries.IsEmpty && !entries.Tail.IsEmpty);
            _entries = entries;
        }

        private protected override ImmutableHashTrieMap<TKey, TValue> Put(int shift, TKey key, TValue value)
        {
            if (Hash(_entries.Head.Key) != Hash(key))
            {
                return NewArrayHashNode(shift, Hash(_entries.Head.Key), this, Hash(key), new EntryHashNode(key, value));
            }
            var newList = ImmutableList<TrieKvp<TKey, TValue>>.Empty;
            var found = false;
            foreach (var entry in _entries)
            {
                if (Same(entry.Key, key))
                {
                    // Node replacement
                    newList = newList.Prepend(new TrieKvp<TKey, TValue>(key, value));
                    found = true;
                }
                else
                {
                    newList = newList.Prepend(entry);
                }
            }
            if (!found)
            {
                // Adding a new entry
                newList = newList.Prepend(new TrieKvp<TKey, TValue>(key, value));
            }
            return new ListHashNode(newList);
        }

        private protected override ImmutableHashTrieMap<TKey, TValue> Remove(int shift, TKey key)
        {
            var newList = ImmutableList<TrieKvp<TKey, TValue>>.Empty;
            var size = 0;
            foreach (var entry in _entries)
            {
                if (!Same(entry.Key, key))
                {
                    newList = newList.Prepend(entry);
                    size++;
                }
            }
            if (size == 1)
            {
                var entry = newList.Head;
                return new EntryHashNode(entry.Key, entry.Value);
            }
            return new ListHashNode(newList);
        }

        private protected override bool IsArrayNode => false;

        private protected override bool TryGetValue(int shift, TKey key, out TValue value)
        {
            foreach (var entry in _entries)
            {
                if (Same(entry.Key, key))
                {
                    value = entry.Value;
                    return true;
                }
            }
            value = default!;
            return false;
        }

        public override IEnumerator<TrieKvp<TKey, TValue>> GetEnumerator() => _entries.GetEnumerator();
    }

    // A node with up to Fanout subnodes, at least two of them not empty.
    private sealed class BranchedArrayHashNode : ImmutableHashTrieMap<TKey, TValue>
    {
        private readonly ImmutableHashTrieMap<TKey, TValue>[] _subnodes;
        private readonly int _size;

        internal BranchedArrayHashNode(int h1, ImmutableHashTrieMap<TKey, TValue> subNode1, int h2,
            ImmutableHashTrieMap<TKey, TValue> subNode2)
        {
            System.Diagnostics.Debug.Assert(h1 != h2);
            _size = 2;
            _subnodes = new ImmutableHashTrieMap<TKey, TValue>[Fanout];
            for (var i = 0; i < Fanout; i++)
            {
                _subnodes[i] = i == h1 ? subNode1 : i == h2 ? subNode2 : EmptyNode;
            }
        }

        private BranchedArrayHashNode(int size, ImmutableHashTrieMap<TKey, TValue>[] subnodes)
        {
            System.Diagnostics.Debug.Assert(subnodes.Length == Fanout);
            _size = size;
            _subnodes = subnodes;
        }

        private protected override bool IsArrayNode => true;

        private protected override ImmutableHashTrieMap<TKey, TValue> Put(int shift, TKey key, TValue value)
        {
            var bucket = GetBucket(shift, key);
            var newNodes = (ImmutableHashTrieMap<TKey, TValue>[])_subnodes.Clone();
            var newSize = ReferenceEquals(newNodes[bucket], EmptyNode) ? _size + 1 : _size;
            newNodes[bucket] = newNodes[bucket].Put(shift + Bits, key, value);
            return new BranchedArrayHashNode(newSize, newNodes);
        }

        private protected override ImmutableHashTrieMap<TKey, TValue> Remove(int shift, TKey key)
        {
            var bucket = GetBucket(shift, key);
            if (ReferenceEquals(_subnodes[bucket], EmptyNode))
            {
                return this;
            }
            var newNodes = (ImmutableHashTrieMap<TKey, TValue>[])_subnodes.Clone();
            newNodes[bucket] = newNodes[bucket].Remove(shift + Bits, key);
            var newSize = ReferenceEquals(newNodes[bucket], EmptyNode) ? _size - 1 : _size;
            if (newSize == 1)
            {
                var orphanedBucket = -1;
                for (var i = 0; i < Fanout; i++)
                {
                    if (!ReferenceEquals(newNodes[i], EmptyNode))
                    {
                        orphanedBucket = i;
                        break;
                    }
                }
                var orphanedEntry = _subnodes[orphanedBucket];
                if (orphanedEntry.IsArrayNode)
                {
                    return new SingletonArrayHashNode(orphanedBucket, orphanedEntry);
                }
                return orphanedEntry;
            }
            return new BranchedArrayHashNode(newSize, newNodes);
        }

        private protected override bool TryGetValue(int shift, TKey key, out TValue value) =>
            _subnodes[GetBucket(shift, key)].TryGetValue(shift + Bits, key, out value);

        public override IEnumerator<TrieKvp<TKey, TValue>> GetEnumerator()
        {
            foreach (var subnode in _subnodes)
            {
                foreach (var entry in subnode)
                {
                    yield return entry;
                }
            }
        }
    }

    // A node with a single subnode, itself an array node.
    private sealed class SingletonArrayHashNode : ImmutableHashTrieMap<TKey, TValue>
    {
        private readonly int _bucket;
        private readonly ImmutableHashTrieMap<TKey, TValue> _subnode;

        internal SingletonArrayHashNode(int bucket, ImmutableHashTrieMap<TKey, TValue> subnode)
        {
            System.Diagnostics.Debug.Assert(subnode.IsArrayNode);
            _bucket = bucket;
            _subnode = subnode;
        }

        private protected override bool IsArrayNode => true;

        private protected override ImmutableHashTrieMap<TKey, TValue> Put(int shift, TKey key, TValue value)
        {
            var bucket = GetBucket(shift, key);
            if (bucket == _bucket)
            {
                return new SingletonArrayHashNode(bucket, _subnode.Put(shift + Bits, key, value));
            }
            return new BranchedArrayHashNode(_bucket, _subnode, bucket, new EntryHashNode(key, value));
        }

        private protected override ImmutableHashTrieMap<TKey, TValue> Remove(int shift, TKey key)
        {
            var bucket = GetBucket(shift, key);
            if (bucket == _bucket)
            {
                var newNode = _subnode.Remove(shift + Bits, key);
                if (!newNode.IsArrayNode)
                {
                    return newNode;
                }
                return new SingletonArrayHashNode(bucket, newNode);
            }
            return this;
        }

        private protected override bool TryGetValue(int shift, TKey key, out TValue value)
        {
            if (GetBucket(shift, key) == _bucket)
            {
                return _subnode.TryGetValue(shift + Bits, key, out value);
            }
            value = default!;
            return false;
        }

        public override IEnumerator<TrieKvp<TKey, TValue>> GetEnumerator() => _subnode.GetEnumerator();
    }
}
