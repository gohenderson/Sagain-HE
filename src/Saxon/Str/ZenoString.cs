// Ported from net/sf/saxon/str/ZenoString.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;

namespace Saxon.Str;

/// <summary>
/// A string made of a list of segments, each a non-empty substring of the whole, with an index of
/// where each starts, used to find the code point at a position. Segments are never
/// <see cref="ZenoString"/>s themselves, so the tree is shallow; an empty string has no segments.
/// </summary>
/// <remarks>
/// What makes it fast (and gives it its name) is how segments are merged when strings are
/// joined: the number of segments grows logarithmically with the length, with short segments
/// at the ends so that more can be joined there cheaply. See Michael Kay's paper at Balisage
/// 2021. The Java's unused private alternatives (<c>consolidate</c>, <c>consolidate1</c>) and
/// diagnostics that print to <c>System.err</c> aren't ported.
/// </remarks>
internal class ZenoString : UnicodeString
{
    private List<UnicodeString> _segments = [];
    private List<long> _offsets = [];

    private ZenoString()
    {
    }

    private ZenoString(UnicodeString content)
    {
        _segments.Add(content);
        _offsets.Add(0L);
    }

    /// <summary>The empty <see cref="ZenoString"/>.</summary>
    public static ZenoString Empty { get; } = new();

    /// <summary>A <see cref="ZenoString"/> holding <paramref name="content"/>.</summary>
    public static ZenoString Of(UnicodeString content)
    {
        if (content is null)
        {
            throw new ArgumentNullException(nameof(content));
        }
        if (content is ZenoString z)
        {
            return z;
        }
        return content.IsEmpty ? new ZenoString() : new ZenoString(content);
    }

    private int SegmentForOffset(long offset)
    {
        if (_segments.Count == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(offset), "ZenoString is empty");
        }
        var result = BinarySearch(offset, 0, _offsets.Count - 1);
        if (result < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(offset), $"Index {offset} out of range 0-{Length - 1}");
        }
        return result;
    }

    private int BinarySearch(long offset, int start, int end)
    {
        while (start != end)
        {
            var mid = start + ((end - start + 1) / 2);
            if (_offsets[mid] > offset)
            {
                end = mid - 1;
            }
            else
            {
                start = mid;
            }
        }
        var s = _offsets[start];
        var e = s + _segments[start].Length;
        return s <= offset && e > offset ? start : -1;
    }

    /// <inheritdoc/>
    public override IEnumerable<int> CodePoints()
    {
        foreach (var segment in _segments)
        {
            foreach (var cp in segment.CodePoints())
            {
                yield return cp;
            }
        }
    }

    /// <inheritdoc/>
    public override long Length
    {
        get
        {
            var i = _segments.Count - 1;
            return i < 0 ? 0L : _offsets[i] + _segments[i].Length;
        }
    }

    /// <inheritdoc/>
    public override bool IsEmpty => _segments.Count == 0;

    /// <inheritdoc/>
    public override int Width
    {
        get
        {
            var maxWidth = 7;
            foreach (var entry in _segments)
            {
                var width = entry.Width;
                if (width == 24)
                {
                    return 24;
                }
                maxWidth = Math.Max(maxWidth, width);
            }
            return maxWidth;
        }
    }

    /// <inheritdoc/>
    public override long IndexOf(int codePoint, long from)
    {
        from = Math.Max(from, 0);
        if (from >= Length)
        {
            return -1L;
        }
        var first = SegmentForOffset(from);
        for (var i = first; i < _segments.Count; i++)
        {
            var offset = _offsets[i];
            var pos = _segments[i].IndexOf(codePoint, i == first ? from - offset : 0);
            if (pos >= 0)
            {
                return pos + offset;
            }
        }
        return -1;
    }

    /// <summary>
    /// As <see cref="UnicodeString.IndexWhere"/>, except that <paramref name="from"/> must be a
    /// position in the string, as in the Java.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="from"/> isn't a position in the string.</exception>
    public override long IndexWhere(Predicate<int> predicate, long from)
    {
        var first = SegmentForOffset(from);
        for (var i = first; i < _segments.Count; i++)
        {
            var offset = _offsets[i];
            var pos = _segments[i].IndexWhere(predicate, i == first ? from - offset : 0);
            if (pos >= 0)
            {
                return pos + offset;
            }
        }
        return -1;
    }

    /// <inheritdoc/>
    public override int CodePointAt(long index)
    {
        var entry = SegmentForOffset(index);
        return _segments[entry].CodePointAt(index - _offsets[entry]);
    }

    /// <inheritdoc/>
    public override UnicodeString Substring(long start, long end)
    {
        CheckSubstringBounds(start, end);
        if (start == end)
        {
            return EmptyUnicodeString.Instance;
        }
        if (start + 1 == end)
        {
            return new UnicodeChar(CodePointAt(start));
        }
        var first = SegmentForOffset(start);
        var last = SegmentForOffset(end - 1);
        if (first == last)
        {
            var offset = _offsets[first];
            return _segments[first].Substring(start - offset, end - offset);
        }
        var z = Of(_segments[first].Substring(start - _offsets[first]));
        for (var i = first + 1; i < last; i++)
        {
            z = z.ConcatZeno(_segments[i]);
        }
        return z.ConcatZeno(_segments[last].Prefix(end - _offsets[last]));
    }

    /// <inheritdoc/>
    public override bool HasSubstring(UnicodeString other, long offset)
    {
        // Overrides the inherited method because CodePointAt is relatively slow here.
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (offset < 0 || offset > Length)
        {
            throw new ArgumentOutOfRangeException(nameof(offset));
        }
        var len = other.Length;
        if (len + offset > Length)
        {
            return false;
        }
        var end = offset + len;
        var first = SegmentForOffset(offset);
        var last = SegmentForOffset(end - 1);
        if (first == last)
        {
            return _segments[first].HasSubstring(other, offset - _offsets[first]);
        }
        return Substring(offset, end).Equals(other);
    }

    /// <summary>A copy with the code point at <paramref name="index"/> replaced by <paramref name="replacement"/>.</summary>
    public ZenoString Replace(int index, UnicodeString replacement) =>
        Of(Substring(0, index).Concat(replacement).Concat(Substring(index + 1)));

    /// <summary>A copy with <paramref name="replacement"/> inserted at <paramref name="index"/>.</summary>
    public ZenoString Insert(int index, UnicodeString replacement) =>
        Of(Substring(0, index).Concat(replacement).Concat(Substring(index)));

    /// <summary>This string followed by <paramref name="other"/>: always a <see cref="ZenoString"/>.</summary>
    public override UnicodeString Concat(UnicodeString other) => ConcatZeno(other);

    /// <summary>
    /// This string followed by <paramref name="other"/>, typed as a <see cref="ZenoString"/>
    /// (Java: <c>concat</c>, which returns <c>ZenoString</c>; .NET Framework can't override
    /// with a narrower return type: ARCHITECTURE.md, Differences).
    /// </summary>
    public ZenoString ConcatZeno(UnicodeString other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        // The critical decision: whether to merge the new string with the last segment.
        if (IsEmpty)
        {
            return other as ZenoString ?? new ZenoString(other);
        }
        if (other.IsEmpty)
        {
            return this;
        }
        var z = new ZenoString
        {
            _segments = [.. _segments],
            _offsets = [.. _offsets],
        };
        var len = Length;
        if (other is ZenoString otherZeno)
        {
            z._segments.AddRange(otherZeno._segments);
            foreach (var offset in otherZeno._offsets)
            {
                z._offsets.Add(offset + len);
            }
            return len < 32 || other.Length < 32 ? z.Consolidate0() : z;
        }
        z._segments.Add(other);
        z._offsets.Add(len);
        return z.Consolidate0();
    }

    internal override void Copy8Bit(byte[] target, int offset)
    {
        foreach (var us in _segments)
        {
            us.Copy8Bit(target, offset);
            offset += us.Length32;
        }
    }

    internal override void Copy16Bit(char[] target, int offset)
    {
        foreach (var us in _segments)
        {
            us.Copy16Bit(target, offset);
            offset += us.Length32;
        }
    }

    internal override void Copy24Bit(byte[] target, int offset)
    {
        foreach (var us in _segments)
        {
            us.Copy24Bit(target, offset);
            offset += us.Length32 * 3;
        }
    }

    internal override void Copy32Bit(int[] target, int offset)
    {
        foreach (var us in _segments)
        {
            us.Copy32Bit(target, offset);
            offset += us.Length32;
        }
    }

    /// <summary>Writes each segment in turn to <paramref name="writer"/>.</summary>
    public void WriteSegments(IUnicodeWriter writer)
    {
        if (writer is null)
        {
            throw new ArgumentNullException(nameof(writer));
        }
        foreach (var str in _segments)
        {
            writer.Write(str);
        }
    }

    /// <summary>
    /// Two strings joined into one <see cref="Twine8"/>, <see cref="Twine16"/> or
    /// <see cref="Twine24"/>, whichever is narrowest for both.
    /// </summary>
    public static UnicodeString ConcatSegments(UnicodeString left, UnicodeString right)
    {
        if (left is null)
        {
            throw new ArgumentNullException(nameof(left));
        }
        if (right is null)
        {
            throw new ArgumentNullException(nameof(right));
        }
        if (left.Width <= 8 && right.Width <= 8)
        {
            var newByteArray = new byte[left.Length32 + right.Length32];
            left.Copy8Bit(newByteArray, 0);
            right.Copy8Bit(newByteArray, left.Length32);
            return new Twine8(newByteArray);
        }
        if (left.Width <= 16 && right.Width <= 16)
        {
            var newCharArray = new char[left.Length32 + right.Length32];
            left.Copy16Bit(newCharArray, 0);
            right.Copy16Bit(newCharArray, left.Length32);
            return new Twine16(newCharArray);
        }
        var newTriples = new byte[(left.Length32 + right.Length32) * 3];
        left.Copy24Bit(newTriples, 0);
        right.Copy24Bit(newTriples, left.Length32 * 3);
        return new Twine24(newTriples);
    }

    // Merges, in place, each segment that's shorter than 1.1 times the one after it.
    private ZenoString Consolidate0()
    {
        for (var i = _segments.Count - 2; i >= 0; i--)
        {
            var nextLength = _segments[i + 1].Length * 1.1;
            if (_segments[i].Length < nextLength)
            {
                _segments[i] = ConcatSegments(_segments[i], _segments[i + 1]);
                _segments.RemoveAt(i + 1);
                _offsets.RemoveAt(i + 1);
            }
        }
        return this;
    }

    /// <summary>
    /// The string in its most economical form: nothing, the only segment, or a
    /// <see cref="BmpString"/> for a short BMP string in a few segments.
    /// </summary>
    public override UnicodeString Economize()
    {
        var segs = _segments.Count;
        if (segs == 0)
        {
            return EmptyUnicodeString.Instance;
        }
        if (segs == 1)
        {
            return _segments[0];
        }
        if (segs < 32 && Length < 256 && Width <= 16)
        {
            // One wrapped .NET string, so later ToString() calls cost nothing.
            return new BmpString(ToString());
        }
        return this;
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        var sb = new StringBuilder();
        foreach (var str in _segments)
        {
            sb.Append(str);
        }
        return sb.ToString();
    }

    /// <summary>
    /// The lengths of the segments, for diagnostics and tests only: an implementation detail
    /// that may change.
    /// </summary>
    public IReadOnlyList<long> DebugSegmentLengths()
    {
        var lengths = new List<long>(_segments.Count);
        foreach (var s in _segments)
        {
            lengths.Add(s.Length);
        }
        return lengths;
    }
}
