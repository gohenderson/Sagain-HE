// Ported from net/sf/saxon/z/IntArraySet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;

namespace Saxon.Z;

/// <summary>
/// A set of ints held in a sorted array: compact for small sets, but slow to add to.
/// </summary>
/// <remarks>
/// The Java's <c>add</c> and <c>remove</c> copy one int too many when the value isn't at the
/// end, so they throw <c>ArrayIndexOutOfBoundsException</c>; the port copies the right number
/// (SAXON-BUGS.md). Not yet ported: <c>equals(Object)</c>.
/// </remarks>
public sealed class IntArraySet : IntSet
{
    /// <summary>A shared empty array of ints.</summary>
    public static readonly int[] EmptyIntArray = [];

    private int[] _contents;
    private int _hashCode = -1;

    /// <summary>An empty set.</summary>
    public IntArraySet()
    {
        _contents = EmptyIntArray;
    }

    /// <summary>A set of the members of a hash set.</summary>
    public IntArraySet(IntHashSet input)
    {
        _contents = (input ?? throw new ArgumentNullException(nameof(input))).GetValues();
        Array.Sort(_contents);
    }

    /// <summary>A copy of another array set.</summary>
    public IntArraySet(IntArraySet input)
    {
        _contents = (int[])(input ?? throw new ArgumentNullException(nameof(input)))._contents.Clone();
    }

    private IntArraySet(int[] content)
    {
        _contents = content;
    }

    /// <summary>A set of the first <paramref name="size"/> ints of a sorted array without duplicates (the array may be kept).</summary>
    public static IntArraySet Make(int[] input, int size)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        int[] output;
        if (input.Length == size)
        {
            output = input;
        }
        else
        {
            output = new int[size];
            Array.Copy(input, output, size);
        }
        return new IntArraySet(output);
    }

    /// <inheritdoc/>
    public override IntSet Copy() => new IntArraySet((int[])_contents.Clone());

    /// <inheritdoc/>
    public override IntSet MutableCopy() => Copy();

    /// <inheritdoc/>
    public override void Clear()
    {
        _contents = EmptyIntArray;
        _hashCode = -1;
    }

    /// <inheritdoc/>
    public override int Size => _contents.Length;

    /// <inheritdoc/>
    public override bool IsEmpty => _contents.Length == 0;

    /// <summary>The members, sorted (the set's own array).</summary>
    public int[] GetValues() => _contents;

    /// <inheritdoc/>
    public override bool Contains(int value) => Array.BinarySearch(_contents, value) >= 0;

    /// <inheritdoc/>
    public override bool Remove(int value)
    {
        _hashCode = -1;
        var pos = Array.BinarySearch(_contents, value);
        if (pos < 0)
        {
            return false;
        }
        var newArray = new int[_contents.Length - 1];
        if (pos > 0)
        {
            Array.Copy(_contents, newArray, pos);
        }
        if (pos < newArray.Length)
        {
            Array.Copy(_contents, pos + 1, newArray, pos, newArray.Length - pos);
        }
        _contents = newArray;
        return true;
    }

    /// <inheritdoc/>
    public override bool Add(int value)
    {
        _hashCode = -1;
        if (_contents.Length == 0)
        {
            _contents = [value];
            return true;
        }
        var pos = Array.BinarySearch(_contents, value);
        if (pos >= 0)
        {
            return false;
        }
        pos = -pos - 1;
        var newArray = new int[_contents.Length + 1];
        if (pos > 0)
        {
            Array.Copy(_contents, newArray, pos);
        }
        newArray[pos] = value;
        if (pos < _contents.Length)
        {
            Array.Copy(_contents, pos, newArray, pos + 1, _contents.Length - pos);
        }
        _contents = newArray;
        return true;
    }

    /// <summary>The smallest member.</summary>
    public int First => _contents[0];

    /// <inheritdoc/>
    public override IEnumerable<int> Members()
    {
        var contents = _contents;
        for (var i = 0; i < contents.Length; i++)
        {
            yield return contents[i];
        }
    }

    /// <inheritdoc/>
    public override IntSet Union(IntSet other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (Size == 0)
        {
            return other.Copy();
        }
        if (other.IsEmpty)
        {
            return Copy();
        }
        if (other == IntUniversalSet.Instance)
        {
            return other;
        }
        if (other is IntComplementSet)
        {
            return other.Union(this);
        }
        if (SameMembers(other))
        {
            return Copy();
        }
        if (other is IntArraySet otherArray)
        {
            var merged = new int[Size + other.Size];
            var a = _contents;
            var b = otherArray._contents;
            int m = a.Length, n = b.Length;
            int o = 0, i = 0, j = 0;
            while (true)
            {
                if (a[i] < b[j])
                {
                    merged[o++] = a[i++];
                }
                else if (b[j] < a[i])
                {
                    merged[o++] = b[j++];
                }
                else
                {
                    merged[o++] = a[i++];
                    j++;
                }
                if (i == m)
                {
                    Array.Copy(b, j, merged, o, n - j);
                    o += n - j;
                    return Make(merged, o);
                }
                if (j == n)
                {
                    Array.Copy(a, i, merged, o, m - i);
                    o += m - i;
                    return Make(merged, o);
                }
            }
        }
        return base.Union(other);
    }

    // The Java's union() asks equals(other), which for another IntArraySet compares the arrays
    // and otherwise the sizes and members.
    private bool SameMembers(IntSet other) =>
        other is IntArraySet s
            ? GetHashCode() == s.GetHashCode() && _contents.AsSpan().SequenceEqual(s._contents)
            : _contents.Length == other.Size && ContainsAll(other);

    /// <summary>The members, with runs written as "a-b", separated by commas.</summary>
    public override string ToString()
    {
        var sb = new StringBuilder(_contents.Length * 4);
        for (var i = 0; i < _contents.Length; i++)
        {
            if (i == _contents.Length - 1)
            {
                sb.Append(_contents[i].ToString(CultureInfo.InvariantCulture));
            }
            else if (_contents[i] + 1 != _contents[i + 1])
            {
                sb.Append(_contents[i].ToString(CultureInfo.InvariantCulture)).Append(',');
            }
            else
            {
                var j = i + 1;
                while (_contents[j] == _contents[j - 1] + 1)
                {
                    j++;
                    if (j == _contents.Length)
                    {
                        break;
                    }
                }
                sb.Append(_contents[i].ToString(CultureInfo.InvariantCulture)).Append('-')
                  .Append(_contents[j - 1].ToString(CultureInfo.InvariantCulture)).Append(',');
                i = j - 1;
            }
        }
        return sb.ToString();
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => ReferenceEquals(this, obj);

    /// <summary>A hash of the members (Java: <c>hashCode()</c>).</summary>
    public override int GetHashCode()
    {
        if (_hashCode == -1)
        {
            var h = 936247625;
            foreach (var v in _contents)
            {
                h += v;
            }
            _hashCode = h;
        }
        return _hashCode;
    }
}
