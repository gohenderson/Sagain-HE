// New in the port: not a port of a Saxon file. The text a collator reads, decomposed a piece at
// a time, as java.text.CollationElementIterator sees it.
// Copyright (c) the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;

namespace Sagain.JavaText;

/// <summary>
/// A cursor over the code points of a string after decomposition (none, NFD or NFKD, as a
/// collator's decomposition mode says), which also knows where in the original string it is.
/// </summary>
/// <remarks>
/// The string is taken a piece at a time. A piece is a code point and the code points after
/// it that can't be separated from it for normalizing (those with no normalization boundary
/// before them); each piece is decomposed by <see cref="JavaNormalizer"/> when the cursor
/// reaches it. <see cref="Index"/> is counted in the original string, and only in whole pieces:
/// it is the start of the piece the cursor is inside, and moves to the piece's end when the
/// last of its code points has been read. Collation offsets, and so the answers of
/// <c>substring-before</c> and <c>substring-after</c>, depend on that.
/// </remarks>
internal sealed class DecomposedText
{
    /// <summary>What <see cref="Next"/> and <see cref="Previous"/> give at either end.</summary>
    public const int Done = -1;

    private static readonly int[] Nothing = [];

    private string _source;

    // The piece the cursor is in: where it starts and ends in the source, its code points
    // after decomposition, and how many of them have been read.
    private int _pieceStart;
    private int _pieceEnd;
    private int[] _piece = Nothing;
    private int _read;

    /// <summary>A cursor at the start of a string.</summary>
    /// <param name="source">The string.</param>
    /// <param name="mode">The decomposition: one of <see cref="Collator"/>'s.</param>
    public DecomposedText(string source, int mode)
    {
        _source = source;
        Mode = mode;
    }

    /// <summary>The decomposition: one of <see cref="Collator"/>'s.</summary>
    public int Mode { get; set; }

    /// <summary>The length of the original string.</summary>
    public int EndIndex => _source.Length;

    /// <summary>
    /// Where the cursor is in the original string: the start of the piece it is inside, or the
    /// end of that piece once all of it has been read.
    /// </summary>
    public int Index => _read < _piece.Length ? _pieceStart : _pieceEnd;

    /// <summary>A copy of the cursor, which moves by itself.</summary>
    public DecomposedText Clone() => new(_source, Mode)
    {
        _pieceStart = _pieceStart,
        _pieceEnd = _pieceEnd,
        _piece = _piece,
        _read = _read,
    };

    /// <summary>Reads the next code point, or gives <see cref="Done"/> at the end.</summary>
    public int Next()
    {
        if (_read == _piece.Length && !TakePieceAfter())
        {
            return Done;
        }
        return _piece[_read++];
    }

    /// <summary>Steps back one code point and gives it, or <see cref="Done"/> at the start.</summary>
    public int Previous()
    {
        if (_read == 0 && !TakePieceBefore())
        {
            return Done;
        }
        return _piece[--_read];
    }

    /// <summary>Goes back to the start of the string.</summary>
    public void Reset() => MoveTo(0);

    /// <summary>Replaces the string, and goes to its start.</summary>
    public void SetText(string source)
    {
        _source = source;
        MoveTo(0);
    }

    /// <summary>Puts the cursor at an offset in the original string.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The offset is outside the string (where
    /// Java throws <c>IndexOutOfBoundsException</c>).</exception>
    public void SetIndexOnly(int index)
    {
        if (index < 0 || index > _source.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }
        MoveTo(index);
    }

    /// <summary>
    /// Puts the cursor at an offset in the original string and gives the code point there
    /// without reading it, or <see cref="Done"/> at the end.
    /// </summary>
    public int SetIndex(int index)
    {
        SetIndexOnly(index);
        return TakePieceAfter() ? _piece[0] : Done;
    }

    private void MoveTo(int index)
    {
        _pieceStart = _pieceEnd = index;
        _piece = Nothing;
        _read = 0;
    }

    private bool StartsPiece(int codePoint) =>
        Mode == Collator.NoDecomposition ||
        JavaNormalizer.HasBoundaryBefore(codePoint, Mode == Collator.FullDecomposition);

    // Makes the piece that starts where the current one ends the current one, unread.
    private bool TakePieceAfter()
    {
        var start = _pieceEnd;
        var end = start;
        while (end < _source.Length)
        {
            var c = JavaNormalizer.CodePointAt(_source, end);
            if (end > start && StartsPiece(c))
            {
                break;
            }
            end += Width(c);
        }
        MoveTo(start);
        if (end == start)
        {
            return false;
        }
        _pieceEnd = end;
        _piece = Decompose(start, end);
        return true;
    }

    // Makes the piece that ends where the current one starts the current one, all of it read.
    private bool TakePieceBefore()
    {
        var end = _pieceStart;
        var start = end;
        while (start > 0)
        {
            var c = JavaNormalizer.CodePointBefore(_source, start);
            start -= Width(c);
            if (StartsPiece(c))
            {
                break;
            }
        }
        MoveTo(start);
        if (end == start)
        {
            return false;
        }
        _pieceEnd = end;
        _piece = Decompose(start, end);
        _read = _piece.Length;
        return true;
    }

    private static int Width(int codePoint) => codePoint >= 0x10000 ? 2 : 1;

    private int[] Decompose(int start, int end)
    {
        var text = _source.Substring(start, end - start);
        if (Mode != Collator.NoDecomposition)
        {
            text = JavaNormalizer.Normalize(
                text, Mode == Collator.FullDecomposition ? NormalizationForm.FormKD : NormalizationForm.FormD);
        }
        var codePoints = new List<int>(text.Length);
        for (var i = 0; i < text.Length;)
        {
            var c = JavaNormalizer.CodePointAt(text, i);
            codePoints.Add(c);
            i += Width(c);
        }
        return codePoints.ToArray();
    }
}
