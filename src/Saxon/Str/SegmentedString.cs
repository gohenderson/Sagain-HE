// Ported from net/sf/saxon/str/SegmentedString.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;

namespace Saxon.Str;

/// <summary>
/// A string made of an array of segments, all but the last exactly
/// <see cref="SegmentLength"/> code points long, so finding a position is simple arithmetic.
/// Unlike <see cref="ZenoString"/>, it isn't designed to be changed cheaply.
/// </summary>
internal class SegmentedString : UnicodeString
{
    private const int LocalBits = 16; // segments of 2^16 = 65536 code points
    private const int InnerMask = SegmentLength - 1;

    /// <summary>The length of every segment but the last: 65536 code points.</summary>
    public const int SegmentLength = 1 << LocalBits;

    private readonly UnicodeString[] _segments;

    /// <summary>An empty string (no segments).</summary>
    public SegmentedString()
    {
        _segments = [];
    }

    /// <summary>A string of the given code points.</summary>
    public SegmentedString(IEnumerable<int> codePoints)
    {
        if (codePoints is null)
        {
            throw new ArgumentNullException(nameof(codePoints));
        }
        var segmentList = new List<UnicodeString>();
        var currentSegment = new UnicodeBuilder();
        foreach (var cp in codePoints)
        {
            currentSegment.Append(cp);
            if (currentSegment.Length == SegmentLength)
            {
                segmentList.Add(currentSegment.ToUnicodeString().Economize());
                currentSegment = new UnicodeBuilder();
            }
        }
        if (!currentSegment.IsEmpty)
        {
            segmentList.Add(currentSegment.ToUnicodeString().Economize());
        }
        _segments = [.. segmentList];
    }

    /// <summary>A string of the given segments, which must have the right lengths (for <see cref="UnicodeBuilder"/>).</summary>
    internal SegmentedString(UnicodeString[] segments)
    {
        _segments = segments;
    }

    /// <summary>The empty <see cref="SegmentedString"/>.</summary>
    public static SegmentedString Empty { get; } = new();

    /// <summary>A <see cref="SegmentedString"/> holding <paramref name="content"/>.</summary>
    public static SegmentedString Of(UnicodeString content)
    {
        if (content is null)
        {
            throw new ArgumentNullException(nameof(content));
        }
        if (content is SegmentedString s)
        {
            return s;
        }
        return content.IsEmpty ? new SegmentedString() : new SegmentedString(content.CodePoints());
    }

    /// <inheritdoc/>
    public override IEnumerable<int> CodePoints()
    {
        if (IsEmpty)
        {
            yield break;
        }
        var len = Length;
        for (long offset = 0; offset < len; offset++)
        {
            yield return CodePointAt(offset);
        }
    }

    /// <summary>
    /// The number of code points. (The Java throws for an empty <see cref="SegmentedString"/>;
    /// here it's zero: ARCHITECTURE.md, Differences.)
    /// </summary>
    public override long Length =>
        _segments.Length == 0 ? 0 : (((long)_segments.Length - 1) * SegmentLength) + _segments[_segments.Length - 1].Length;

    /// <inheritdoc/>
    public override bool IsEmpty => _segments.Length == 0;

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
    public override long IndexOf(int codePoint, long from) => Search(s => s.IndexOf(codePoint, 0), (s, f) => s.IndexOf(codePoint, f), from);

    /// <inheritdoc/>
    public override long IndexWhere(Predicate<int> predicate, long from) => Search(s => s.IndexWhere(predicate, 0), (s, f) => s.IndexWhere(predicate, f), from);

    // The Java's indexOf and indexWhere, which differ only in what they look for in a segment.
    private long Search(Func<UnicodeString, long> fromStart, Func<UnicodeString, long, long> fromPosition, long from)
    {
        from = Math.Max(from, 0);
        if (from >= Length)
        {
            return -1L;
        }
        var first = 0;
        if (from != 0L)
        {
            first = (int)(from >> LocalBits);
            var pos = fromPosition(_segments[first], from & InnerMask);
            if (pos >= 0)
            {
                return ((long)first * SegmentLength) + pos;
            }
            first++;
        }
        for (var i = first; i < _segments.Length; i++)
        {
            var pos = fromStart(_segments[i]);
            if (pos >= 0)
            {
                return ((long)i * SegmentLength) + pos;
            }
        }
        return -1;
    }

    /// <inheritdoc/>
    public override int CodePointAt(long index)
    {
        var segment = (int)(index >> LocalBits);
        if (index < 0 || segment >= _segments.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }
        return _segments[segment].CodePointAt(index & InnerMask);
    }

    /// <summary>
    /// The code points from <paramref name="start"/> up to <paramref name="end"/>. As in the
    /// Java, the bounds aren't checked beyond what the segments check.
    /// </summary>
    public override UnicodeString Substring(long start, long end)
    {
        var firstSegment = (int)(start >> LocalBits);
        var lastSegment = (int)(end >> LocalBits);
        if (firstSegment == lastSegment)
        {
            return _segments[firstSegment].Substring(start & InnerMask, end & InnerMask);
        }
        var zeno = ZenoString.Empty;
        zeno = zeno.ConcatZeno(_segments[firstSegment].Substring(start & InnerMask, SegmentLength));
        for (var i = firstSegment + 1; i < lastSegment; i++)
        {
            zeno = zeno.ConcatZeno(_segments[i]);
        }
        return zeno.ConcatZeno(_segments[lastSegment].Substring(0, end & InnerMask));
    }

    /// <inheritdoc/>
    public override UnicodeString Concat(UnicodeString other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (IsEmpty)
        {
            return other;
        }
        if (other.IsEmpty)
        {
            return this;
        }
        var segmentList = new List<UnicodeString>(_segments.Length);
        for (var i = 0; i < _segments.Length - 1; i++)
        {
            segmentList.Add(_segments[i]);
        }
        var currentSegment = new UnicodeBuilder();
        currentSegment.Append(_segments[_segments.Length - 1]);
        if (currentSegment.Length == SegmentLength)
        {
            segmentList.Add(currentSegment.ToUnicodeString().Economize());
            currentSegment = new UnicodeBuilder();
        }
        foreach (var cp in other.CodePoints())
        {
            currentSegment.Append(cp);
            if (currentSegment.Length == SegmentLength)
            {
                segmentList.Add(currentSegment.ToUnicodeString().Economize());
                currentSegment = new UnicodeBuilder();
            }
        }
        if (!currentSegment.IsEmpty)
        {
            segmentList.Add(currentSegment.ToUnicodeString().Economize());
        }
        return new SegmentedString([.. segmentList]);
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

    /// <summary>The same as <see cref="ZenoString.ConcatSegments"/>.</summary>
    public static UnicodeString ConcatSegments(UnicodeString left, UnicodeString right) => ZenoString.ConcatSegments(left, right);

    /// <summary>
    /// The string in its most economical form: nothing, the only segment, or a
    /// <see cref="BmpString"/> for a short BMP string in a few segments.
    /// </summary>
    public override UnicodeString Economize()
    {
        var segs = _segments.Length;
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
}
