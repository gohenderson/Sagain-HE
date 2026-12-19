// New in the port: stands in for Java's own library, which Saxon-HE 13.1 relies on. Ported from
// OpenJDK 21: java.base/jdk/internal/icu/text/NormalizerBase.java.
// C# port by the Sagain-HE contributors.
//
// Copyright (c) 2005, 2022, Oracle and/or its affiliates. All rights reserved.
// DO NOT ALTER OR REMOVE COPYRIGHT NOTICES OR THIS FILE HEADER.
//
// This code is free software; you can redistribute it and/or modify it
// under the terms of the GNU General Public License version 2 only, as
// published by the Free Software Foundation.  Oracle designates this
// particular file as subject to the "Classpath" exception as provided
// by Oracle in the LICENSE file that accompanied this code.
//
// This code is distributed in the hope that it will be useful, but WITHOUT
// ANY WARRANTY; without even the implied warranty of MERCHANTABILITY or
// FITNESS FOR A PARTICULAR PURPOSE.  See the GNU General Public License
// version 2 for more details (a copy is included in the LICENSE file that
// accompanied this code).
//
// You should have received a copy of the GNU General Public License version
// 2 along with this work; if not, write to the Free Software Foundation,
// Inc., 51 Franklin St, Fifth Floor, Boston, MA 02110-1301 USA.
//
// Please contact Oracle, 500 Oracle Parkway, Redwood Shores, CA 94065 USA
// or visit www.oracle.com if you need additional information or have any
// questions.
//
// Copyright (C) 2000-2014, International Business Machines Corporation and
// others. All Rights Reserved.
//
// The LICENSE file is LICENSE-OpenJDK.txt in this directory.

using System.Text;

namespace Sagain.JavaText;

/// <summary>
/// Walks a string's code points, forwards or backwards, decomposed as a collator's
/// decomposition mode says: not at all, canonically (NFD) or for compatibility (NFKD). The
/// text is normalized a piece at a time, each piece running up to the next normalization
/// boundary, and <see cref="Index"/> is the piece's place in the original string.
/// </summary>
internal sealed class NormalizerBase
{
    public const int Done = -1;

    private readonly StringBuilder _buffer = new();
    private string _text;
    private int _textIndex;
    private int _bufferPos;
    private int _currentIndex;
    private int _nextIndex;

    public NormalizerBase(string text, int mode)
    {
        _text = text;
        Mode = mode;
    }

    private NormalizerBase(NormalizerBase that)
    {
        _text = that._text;
        Mode = that.Mode;
        _textIndex = that._textIndex;
        _buffer.Append(that._buffer);
        _bufferPos = that._bufferPos;
        _currentIndex = that._currentIndex;
        _nextIndex = that._nextIndex;
    }

    /// <summary>The decomposition mode: one of <see cref="Collator"/>'s.</summary>
    public int Mode { get; set; }

    public NormalizerBase Clone() => new(this);

    /// <summary>The next code point of the normalized text, or <see cref="Done"/>.</summary>
    public int Next()
    {
        if (_bufferPos < _buffer.Length || NextNormalize())
        {
            var c = CodePointAt(_buffer, _bufferPos);
            _bufferPos += c >= 0x10000 ? 2 : 1;
            return c;
        }
        return Done;
    }

    /// <summary>The previous code point of the normalized text, or <see cref="Done"/>.</summary>
    public int Previous()
    {
        if (_bufferPos > 0 || PreviousNormalize())
        {
            var c = CodePointBefore(_buffer, _bufferPos);
            _bufferPos -= c >= 0x10000 ? 2 : 1;
            return c;
        }
        return Done;
    }

    public void Reset()
    {
        _textIndex = 0;
        _currentIndex = _nextIndex = 0;
        ClearBuffer();
    }

    /// <summary>Moves to a place in the original text, without normalizing anything.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside the text.</exception>
    public void SetIndexOnly(int index)
    {
        if (index < 0 || index > _text.Length)
        {
            // The Java's UCharacterIterator.setIndex throws IndexOutOfBoundsException.
            throw new ArgumentOutOfRangeException(nameof(index));
        }
        _textIndex = index;
        _currentIndex = _nextIndex = index;
        ClearBuffer();
    }

    /// <summary>Moves to a place in the original text and returns the code point there.</summary>
    public int SetIndex(int index)
    {
        SetIndexOnly(index);
        return Current();
    }

    private int Current()
    {
        if (_bufferPos < _buffer.Length || NextNormalize())
        {
            return CodePointAt(_buffer, _bufferPos);
        }
        return Done;
    }

    public int EndIndex => _text.Length;

    /// <summary>
    /// Where in the original text the iterator is: the start of the piece being read, or its
    /// end once all of it has been read.
    /// </summary>
    public int Index => _bufferPos < _buffer.Length ? _currentIndex : _nextIndex;

    public void SetText(string newText)
    {
        _text = newText;
        Reset();
    }

    private void ClearBuffer()
    {
        _buffer.Length = 0;
        _bufferPos = 0;
    }

    private static int CodePointAt(StringBuilder sb, int index)
    {
        var c = sb[index];
        if (char.IsHighSurrogate(c) && index + 1 < sb.Length && char.IsLowSurrogate(sb[index + 1]))
        {
            return char.ConvertToUtf32(c, sb[index + 1]);
        }
        return c;
    }

    private static int CodePointBefore(StringBuilder sb, int index)
    {
        var c = sb[index - 1];
        if (char.IsLowSurrogate(c) && index >= 2 && char.IsHighSurrogate(sb[index - 2]))
        {
            return char.ConvertToUtf32(sb[index - 2], c);
        }
        return c;
    }

    private int NextCodePoint()
    {
        if (_textIndex >= _text.Length)
        {
            return Done;
        }
        var c = JavaNormalizer.CodePointAt(_text, _textIndex);
        _textIndex += c >= 0x10000 ? 2 : 1;
        return c;
    }

    private int PreviousCodePoint()
    {
        if (_textIndex <= 0)
        {
            return Done;
        }
        var c = JavaNormalizer.CodePointBefore(_text, _textIndex);
        _textIndex -= c >= 0x10000 ? 2 : 1;
        return c;
    }

    private bool HasBoundaryBefore(int c) =>
        Mode == Collator.NoDecomposition || JavaNormalizer.HasBoundaryBefore(c, Mode == Collator.FullDecomposition);

    private void Normalize(StringBuilder segment)
    {
        if (Mode == Collator.NoDecomposition)
        {
            _buffer.Append(segment);
        }
        else
        {
            _buffer.Append(JavaNormalizer.Normalize(
                segment.ToString(),
                Mode == Collator.FullDecomposition ? NormalizationForm.FormKD : NormalizationForm.FormD));
        }
    }

    private bool NextNormalize()
    {
        ClearBuffer();
        _currentIndex = _nextIndex;
        _textIndex = _nextIndex;

        // Skip at least one character so we make progress.
        var c = NextCodePoint();
        if (c < 0)
        {
            return false;
        }
        var segment = new StringBuilder();
        JavaNormalizer.AppendCodePoint(segment, c);
        while ((c = NextCodePoint()) >= 0)
        {
            if (HasBoundaryBefore(c))
            {
                _textIndex -= c >= 0x10000 ? 2 : 1;
                break;
            }
            JavaNormalizer.AppendCodePoint(segment, c);
        }
        _nextIndex = _textIndex;
        Normalize(segment);
        return _buffer.Length != 0;
    }

    private bool PreviousNormalize()
    {
        ClearBuffer();
        _nextIndex = _currentIndex;
        _textIndex = _currentIndex;
        var segment = new StringBuilder();
        int c;
        while ((c = PreviousCodePoint()) >= 0)
        {
            if (c <= 0xffff)
            {
                segment.Insert(0, (char)c);
            }
            else
            {
                segment.Insert(0, char.ConvertFromUtf32(c));
            }
            if (HasBoundaryBefore(c))
            {
                break;
            }
        }
        _currentIndex = _textIndex;
        Normalize(segment);
        _bufferPos = _buffer.Length;
        return _buffer.Length != 0;
    }
}
