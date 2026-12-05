// Ported from net/sf/saxon/str/LargeTextBuffer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Str;

/// <summary>
/// A buffer for a large amount of text, held in segments of 65,536 code points (all but the last
/// full), each using one, two or three bytes per code point according to the largest code point
/// in it.
/// </summary>
/// <remarks>
/// This is more efficient than one contiguous array when the text grows very large and substrings
/// are rare. In the TinyTree, getting a node's string value copies characters only when the value
/// crosses a segment boundary. Java's <c>close()</c>, which does nothing, and its diagnostic
/// <c>showSegmentLengths()</c> aren't ported.
/// </remarks>
public sealed class LargeTextBuffer
{
    private const int Bits = 16;
    private const int SegLen = 1 << Bits;
    private const int Mask = SegLen - 1;
    private const int MaxSegments = 1 << (31 - Bits);
    private static readonly Segment EmptySegment = new Segment8([]);

    private readonly List<Segment> _completeSegments;
    private readonly int _initialSize;
    private Segment _lastSegment;
    private int _lastSegmentLength;

    /// <summary>Creates an empty buffer.</summary>
    /// <param name="initialSize">An estimate of the number of code points needed in the first segment.</param>
    public LargeTextBuffer(int initialSize)
    {
        _completeSegments = new List<Segment>(4);
        _lastSegment = EmptySegment;
        _lastSegmentLength = 0;
        _initialSize = Math.Max(initialSize, 65536);
    }

    // One segment of the buffer.
    private abstract class Segment
    {
        // Bits per code point: 8, 16 or 24.
        public abstract int Width { get; }

        // This segment, or a replacement, with room for newLength code points of the given width.
        public abstract Segment Stretch(int oldLength, int newLength, int newWidth);

        // The whole segment as a string; only for complete segments, which have no unused space.
        public abstract UnicodeString AsUnicodeString();

        // The code points from start (inclusive) to end (exclusive).
        public abstract UnicodeString Substring(int start, int end);
    }

    // A segment of code points 0-255.
    private sealed class Segment8(byte[] bytes) : Segment
    {
        public byte[] Bytes { get; private set; } = bytes;

        public override int Width => 8;

        public override Segment Stretch(int oldLength, int newLength, int newWidth)
        {
            if (newWidth <= 8)
            {
                if (newLength > Bytes.Length)
                {
                    var b = Bytes;
                    Array.Resize(ref b, Math.Max(newLength, Math.Min(oldLength * 2, SegLen)));
                    Bytes = b;
                }
                return this;
            }
            if (newWidth == 16)
            {
                var array16 = new char[newLength];
                StringTool.Copy8To16(Bytes, 0, array16, 0, oldLength);
                return new Segment16(array16);
            }
            var array24 = new byte[newLength * 3];
            StringTool.Copy8To24(Bytes, 0, array24, 0, oldLength);
            return new Segment24(array24);
        }

        public override UnicodeString AsUnicodeString() => new Twine8(Bytes);

        public override UnicodeString Substring(int start, int end) => new Slice8(Bytes, start, end);
    }

    // A segment of code points 0-65535, with no surrogates.
    private sealed class Segment16(char[] chars) : Segment
    {
        public char[] Chars { get; private set; } = chars;

        public override int Width => 16;

        public override Segment Stretch(int oldLength, int newLength, int newWidth)
        {
            if (newWidth <= 16)
            {
                if (newLength > Chars.Length)
                {
                    var c = Chars;
                    Array.Resize(ref c, Math.Max(newLength, Math.Min(oldLength * 2, SegLen)));
                    Chars = c;
                }
                return this;
            }
            var array24 = new byte[newLength * 3];
            StringTool.Copy16To24(Chars, 0, array24, 0, oldLength);
            return new Segment24(array24);
        }

        public override UnicodeString AsUnicodeString() => new Twine16(Chars);

        public override UnicodeString Substring(int start, int end) => new Slice16(Chars, start, end);
    }

    // A segment of any code points, three bytes each.
    private sealed class Segment24(byte[] bytes) : Segment
    {
        public byte[] Bytes { get; private set; } = bytes;

        public override int Width => 24;

        public override Segment Stretch(int oldLength, int newLength, int newWidth)
        {
            if (newLength * 3 > Bytes.Length)
            {
                var b = Bytes;
                Array.Resize(ref b, Math.Max(newLength * 3, Math.Min(oldLength * 6, SegLen * 3)));
                Bytes = b;
            }
            return this;
        }

        public override UnicodeString AsUnicodeString() => new Twine24(Bytes);

        public override UnicodeString Substring(int start, int end) => new Slice24(Bytes, start, end);
    }

    // Adds a full segment (exactly SegLen code points) to the complete segments.
    private void AddSegment(Segment segment)
    {
        if (_completeSegments.Count == MaxSegments)
        {
            throw new InvalidOperationException("TinyTree capacity exceeded: more than 2^31 characters of text data");
        }
        _completeSegments.Add(segment);
    }

    // The n'th segment from zero, which may be the last (incomplete) one.
    private Segment GetSegment(int n) => n == _completeSegments.Count ? _lastSegment : _completeSegments[n];

    /// <summary>Appends a string.</summary>
    public void AppendUnicodeString(UnicodeString chars)
    {
        if (chars is null)
        {
            throw new ArgumentNullException(nameof(chars));
        }
        if (chars.IsEmpty)
        {
            return;
        }
        if (ReferenceEquals(_lastSegment, EmptySegment))
        {
            // The first string added.
            var newWidth = chars.Width;
            var newLength = Math.Max(_initialSize, chars.Length32) & 65535;
            _lastSegment = newWidth <= 8
                ? new Segment8(new byte[newLength])
                : newWidth == 16
                    ? new Segment16(new char[newLength])
                    : new Segment24(new byte[newLength * 3]);
        }
        var spaceAvailableInLastSegment = SegLen - _lastSegmentLength;
        var charsSupplied = chars.Length;
        if (charsSupplied < spaceAvailableInLastSegment)
        {
            ExtendLastSegment(chars);
            return;
        }
        long start = 0;
        ExtendLastSegment(chars.Substring(0, spaceAvailableInLastSegment));
        charsSupplied -= spaceAvailableInLastSegment;
        start += spaceAvailableInLastSegment;
        while (charsSupplied > SegLen)
        {
            ExtendLastSegment(chars.Substring(start, start + SegLen));
            charsSupplied -= SegLen;
            start += SegLen;
        }
        if (charsSupplied > 0)
        {
            ExtendLastSegment(chars.Substring(start, start + charsSupplied));
        }
    }

    private void ExtendLastSegment(UnicodeString chars)
    {
        _lastSegment = _lastSegment.Stretch(_lastSegmentLength, _lastSegmentLength + chars.Length32, chars.Width);
        switch (_lastSegment)
        {
            case Segment8 s8:
                chars.Copy8Bit(s8.Bytes, _lastSegmentLength);
                break;
            case Segment16 s16:
                chars.Copy16Bit(s16.Chars, _lastSegmentLength);
                break;
            case Segment24 s24:
                chars.Copy24Bit(s24.Bytes, _lastSegmentLength * 3);
                break;
        }
        _lastSegmentLength += chars.Length32;
        if (_lastSegmentLength == SegLen)
        {
            AddSegment(_lastSegment);
            _lastSegment = new Segment8(new byte[1024]);
            _lastSegmentLength = 0;
        }
    }

    /// <summary>The code points from <paramref name="start"/> (inclusive) to <paramref name="end"/> (exclusive).</summary>
    /// <exception cref="ArgumentOutOfRangeException">The range isn't within the buffer.</exception>
    public UnicodeString Substring(int start, int end)
    {
        var firstSeg = start >> Bits;
        var lastSeg = (end - 1) >> Bits;
        var lastCP = end & Mask;
        if (lastCP == 0)
        {
            lastCP = SegLen;
        }
        if (firstSeg == lastSeg)
        {
            // Within one segment.
            return GetSegment(firstSeg).Substring(start & Mask, lastCP);
        }
        // Across two or more segments.
        var ub = new UnicodeBuilder();
        var segNr = firstSeg;
        ub.Accept(GetSegment(segNr++).Substring(start & Mask, SegLen));
        while (segNr < lastSeg)
        {
            ub.Accept(GetSegment(segNr++).AsUnicodeString());
        }
        ub.Accept(GetSegment(lastSeg).Substring(0, lastCP));
        return ub.ToUnicodeString();
    }

    /// <summary>The number of code points in the buffer.</summary>
    public int Length => ReferenceEquals(_lastSegment, EmptySegment) ? 0 : (_completeSegments.Count * SegLen) + _lastSegmentLength;

    /// <summary>
    /// Truncates the buffer to <paramref name="newLength"/> code points; a length beyond the
    /// current one does nothing. (The TinyTree uses this to remove a duplicate text node.)
    /// </summary>
    public void SetLength(int newLength)
    {
        if (newLength < Length)
        {
            var segCount = _completeSegments.Count;
            if (newLength <= segCount * SegLen)
            {
                // Make the last complete segment the last segment again.
                _lastSegment = _completeSegments[segCount - 1];
                _completeSegments.RemoveAt(segCount - 1);
            }
            _lastSegmentLength = newLength & Mask;
        }
    }
}
