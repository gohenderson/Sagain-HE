// New in the port: stands in for Java's own library, which Saxon-HE 13.1 relies on. Ported from
// OpenJDK 21: java.base/java/text/CollationElementIterator.java.
// C# port by the Sagain-HE contributors.
//
// Copyright (c) 1996, 2023, Oracle and/or its affiliates. All rights reserved.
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
// (C) Copyright Taligent, Inc. 1996, 1997 - All Rights Reserved
// (C) Copyright IBM Corp. 1996-1998 - All Rights Reserved
//
//   The original version of this source code and documentation is copyrighted
// and owned by Taligent, Inc., a wholly-owned subsidiary of IBM. These
// materials are provided under terms of a License Agreement between Taligent
// and Sun. This technology is protected by multiple US and International
// patents. This notice and attribution to Taligent may not be removed.
//   Taligent is a registered trademark of Taligent, Inc.
//
// The LICENSE file is LICENSE-OpenJDK.txt in this directory.

using System.Text;

namespace Sagain.JavaText;

/// <summary>
/// Walks the collation elements of a string under a <see cref="RuleBasedCollator"/>: for each
/// character, or group of characters that the rules order as one, an int holding a primary
/// order (16 bits), a secondary order (8 bits) and a tertiary order (8 bits). The Java's
/// <c>previous()</c> and <c>getMaxExpansion()</c>, which Saxon doesn't call, aren't ported.
/// </summary>
internal sealed class CollationElementIterator
{
    /// <summary>Returned at the end of the string.</summary>
    public const int NullOrder = unchecked((int)0xffffffff);

    internal const int UnmappedCharValue = 0x7FFF0000;

    private readonly StringBuilder _key = new(5);
    private readonly RBCollationTables _ordering;
    private readonly RuleBasedCollator _owner;
    private readonly DecomposedText? _text;
    private int[]? _buffer;
    private int _expIndex;
    private int _swapOrder;

    internal CollationElementIterator(string sourceText, RuleBasedCollator owner)
    {
        _owner = owner;
        _ordering = owner.Tables;
        if (sourceText.Length != 0)
        {
            _text = new DecomposedText(sourceText, owner.Decomposition);
        }
    }

    /// <summary>Goes back to the start of the string.</summary>
    public void Reset()
    {
        if (_text is not null)
        {
            _text.Reset();
            _text.Mode = _owner.Decomposition;
        }
        _buffer = null;
        _expIndex = 0;
        _swapOrder = 0;
    }

    /// <summary>The next collation element, or <see cref="NullOrder"/> at the end.</summary>
    public int Next()
    {
        if (_text is null)
        {
            return NullOrder;
        }
        if (_text.Mode != _owner.Decomposition)
        {
            _text.Mode = _owner.Decomposition;
        }

        // if buffer contains any decomposed char values
        // return their strength orders before continuing in
        // the Normalizer's CharacterIterator.
        if (_buffer is not null)
        {
            if (_expIndex < _buffer.Length)
            {
                return StrengthOrder(_buffer[_expIndex++]);
            }
            _buffer = null;
            _expIndex = 0;
        }
        else if (_swapOrder != 0)
        {
            if (_swapOrder >= 0x10000)
            {
                var chars = char.ConvertFromUtf32(_swapOrder);
                _swapOrder = chars[1];
                return chars[0] << 16;
            }
            var order = _swapOrder << 16;
            _swapOrder = 0;
            return order;
        }
        var ch = _text.Next();

        // are we at the end of Normalizer's text?
        if (ch == DecomposedText.Done)
        {
            return NullOrder;
        }

        var value = _ordering.GetUnicodeOrder(ch);
        if (value == RBCollationTables.Unmapped)
        {
            _swapOrder = ch;
            return UnmappedCharValue;
        }
        else if (value >= RBCollationTables.ContractCharIndex)
        {
            value = NextContractChar(ch);
        }
        if (value >= RBCollationTables.ExpandCharIndex)
        {
            _buffer = _ordering.GetExpandValueList(value);
            _expIndex = 0;
            value = _buffer[_expIndex++];
        }

        if (_ordering.IsSEAsianSwapping)
        {
            int consonant;
            if (IsThaiPreVowel(ch))
            {
                consonant = _text.Next();
                if (IsThaiBaseConsonant(consonant))
                {
                    _buffer = MakeReorderedBuffer(consonant, value, _buffer);
                    value = _buffer[0];
                    _expIndex = 1;
                }
                else if (consonant != DecomposedText.Done)
                {
                    _text.Previous();
                }
            }
            if (IsLaoPreVowel(ch))
            {
                consonant = _text.Next();
                if (IsLaoBaseConsonant(consonant))
                {
                    _buffer = MakeReorderedBuffer(consonant, value, _buffer);
                    value = _buffer[0];
                    _expIndex = 1;
                }
                else if (consonant != DecomposedText.Done)
                {
                    _text.Previous();
                }
            }
        }

        return StrengthOrder(value);
    }

    /// <summary>The primary order of a collation element.</summary>
    public static int PrimaryOrder(int order) =>
        (int)((uint)(order & RBCollationTables.PrimaryOrderMask) >> RBCollationTables.PrimaryOrderShift);

    /// <summary>The secondary order of a collation element.</summary>
    public static short SecondaryOrder(int order) =>
        (short)((order & RBCollationTables.SecondaryOrderMask) >> RBCollationTables.SecondaryOrderShift);

    /// <summary>The tertiary order of a collation element.</summary>
    public static short TertiaryOrder(int order) => (short)(order & RBCollationTables.TertiaryOrderMask);

    // Get the comparison order in the desired strength.  Ignore the other
    // differences.
    private int StrengthOrder(int order)
    {
        var s = _owner.Strength;
        if (s == Collator.Primary)
        {
            order &= RBCollationTables.PrimaryDifferenceOnly;
        }
        else if (s == Collator.Secondary)
        {
            order &= RBCollationTables.SecondaryDifferenceOnly;
        }
        return order;
    }

    /// <summary>
    /// Moves to the collation element of the character at an offset of the string. If the
    /// offset is in the middle of a contracting character sequence, the iterator moves to the
    /// sequence's start, so <see cref="Offset"/> can then be different.
    /// </summary>
    public void SetOffset(int newOffset)
    {
        if (_text is not null)
        {
            if (newOffset < 0 || newOffset >= _text.EndIndex)
            {
                _text.SetIndexOnly(newOffset);
            }
            else
            {
                var c = _text.SetIndex(newOffset);

                // if the desired character isn't used in a contracting character
                // sequence, bypass all the backing-up logic-- we're sitting on
                // the right character already
                if (_ordering.UsedInContractSeq(c))
                {
                    // walk backwards through the string until we see a character
                    // that DOESN'T participate in a contracting character sequence
                    while (_ordering.UsedInContractSeq(c))
                    {
                        c = _text.Previous();
                    }

                    // now walk forward using this object's next() method until
                    // we pass the starting point and set our current position
                    // to the beginning of the last "character" before or at
                    // our starting position
                    var last = _text.Index;
                    while (_text.Index <= newOffset)
                    {
                        last = _text.Index;
                        Next();
                    }
                    _text.SetIndexOnly(last);
                }
            }
        }
        _buffer = null;
        _expIndex = 0;
        _swapOrder = 0;
    }

    /// <summary>The offset in the string of the character the next element is for.</summary>
    public int Offset => _text is not null ? _text.Index : 0;

    private static bool IsThaiPreVowel(int ch) => ch >= 0x0e40 && ch <= 0x0e44;

    private static bool IsThaiBaseConsonant(int ch) => ch >= 0x0e01 && ch <= 0x0e2e;

    private static bool IsLaoPreVowel(int ch) => ch >= 0x0ec0 && ch <= 0x0ec4;

    private static bool IsLaoBaseConsonant(int ch) => ch >= 0x0e81 && ch <= 0x0eae;

    // This method produces a buffer which contains the collation
    // elements for the two characters, with colFirst's values preceding
    // another character's.  Presumably, the other character precedes colFirst
    // in logical order (otherwise you wouldn't need this method would you?).
    // The assumption is that the other char's value(s) have already been
    // computed.  If this char has a single element it is passed to this
    // method as lastValue, and lastExpansion is null.  If it has an
    // expansion it is passed in lastExpansion, and colLastValue is ignored.
    private int[] MakeReorderedBuffer(int colFirst, int lastValue, int[]? lastExpansion)
    {
        int[] result;

        var firstValue = _ordering.GetUnicodeOrder(colFirst);
        if (firstValue >= RBCollationTables.ContractCharIndex)
        {
            firstValue = NextContractChar(colFirst);
        }

        int[]? firstExpansion = null;
        if (firstValue >= RBCollationTables.ExpandCharIndex)
        {
            firstExpansion = _ordering.GetExpandValueList(firstValue);
        }

        if (firstExpansion is null && lastExpansion is null)
        {
            result = new int[2];
            result[0] = firstValue;
            result[1] = lastValue;
        }
        else
        {
            var firstLength = firstExpansion?.Length ?? 1;
            var lastLength = lastExpansion?.Length ?? 1;
            result = new int[firstLength + lastLength];

            if (firstExpansion is null)
            {
                result[0] = firstValue;
            }
            else
            {
                Array.Copy(firstExpansion, 0, result, 0, firstLength);
            }

            if (lastExpansion is null)
            {
                result[firstLength] = lastValue;
            }
            else
            {
                Array.Copy(lastExpansion, 0, result, firstLength, lastLength);
            }
        }

        return result;
    }

    // Get the ordering priority of the next contracting character in the
    // string.
    private int NextContractChar(int ch)
    {
        // First get the ordering of this single character,
        // which is always the first element in the list
        var list = _ordering.GetContractValues(ch)!;
        var pair = list[0];
        var order = pair.Value;

        // find out the length of the longest contracting character sequence in the list.
        // (list should be sorted in ascending order of length, so the last
        // one in the list should be the longest.)
        pair = list[list.Count - 1];
        var maxLength = pair.EntryName.Length;

        // (the Normalizer is cloned here so that the seeking we do in the next loop
        // won't affect our real position in the text)
        var tempText = _text!.Clone();

        // extract the next maxLength characters in the string (we have to do this using the
        // Normalizer to ensure that our offsets correspond to those the rest of the
        // iterator is using) and store it in "fragment".
        tempText.Previous();
        _key.Length = 0;
        var c = tempText.Next();
        while (maxLength > 0 && c != DecomposedText.Done)
        {
            if (c >= 0x10000)
            {
                _key.Append(char.ConvertFromUtf32(c));
                maxLength -= 2;
            }
            else
            {
                _key.Append((char)c);
                --maxLength;
            }
            c = tempText.Next();
        }
        var fragment = _key.ToString();

        // now that we have that fragment, iterate through this list looking for the
        // longest sequence that matches the characters in the actual text.  (maxLength
        // is used here to keep track of the length of the longest sequence)
        // Upon exit from this loop, maxLength will contain the length of the matching
        // sequence and order will contain the collation-element value corresponding
        // to this sequence
        maxLength = 1;
        for (var i = list.Count - 1; i > 0; i--)
        {
            pair = list[i];
            if (!pair.Fwd)
            {
                continue;
            }

            if (fragment.StartsWith(pair.EntryName, StringComparison.Ordinal) && pair.EntryName.Length > maxLength)
            {
                maxLength = pair.EntryName.Length;
                order = pair.Value;
            }
        }

        // seek our current iteration position to the end of the matching sequence
        // and return the appropriate collation-element value (if there was no matching
        // sequence, we're already seeked to the right position and order already contains
        // the correct collation-element value for the single character)
        while (maxLength > 1)
        {
            c = _text.Next();
            maxLength -= c >= 0x10000 ? 2 : 1;
        }
        return order;
    }
}
