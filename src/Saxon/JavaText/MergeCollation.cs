// New in the port: stands in for Java's own library, which Saxon-HE 13.1 relies on. Ported from
// OpenJDK 21: java.base/java/text/MergeCollation.java.
// C# port by the Sagain-HE contributors.
//
// Copyright (c) 1996, 2022, Oracle and/or its affiliates. All rights reserved.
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
// (C) Copyright IBM Corp. 1996, 1997 - All Rights Reserved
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
/// The entries of a collation rule string, merged into one ordered list: a later entry for
/// characters that are already there replaces the earlier one, and an entry after a reset goes
/// in after the entry the reset names.
/// </summary>
internal sealed class MergeCollation
{
    private const int BitArrayMask = 0x1;
    private const int BytePower = 3;
    private const int ByteMask = (1 << BytePower) - 1;

    private readonly List<PatternEntry> _patterns = new();
    private readonly StringBuilder _excess = new();

    // Which single characters are in the list, a bit each, to save searching it.
    private readonly byte[] _statusArray = new byte[8192];
    private PatternEntry? _saveEntry;
    private PatternEntry? _lastEntry;

    /// <summary>The merged entries of some rules.</summary>
    /// <exception cref="CollationRuleException">The rules are wrong.</exception>
    public MergeCollation(string pattern)
    {
        var parser = new PatternEntry.Parser(pattern);
        var entry = parser.Next();
        while (entry is not null)
        {
            FixEntry(entry);
            entry = parser.Next();
        }
    }

    public int Count => _patterns.Count;

    public PatternEntry GetItemAt(int index) => _patterns[index];

    private int LastIndexOf(PatternEntry entry)
    {
        for (var i = _patterns.Count - 1; i >= 0; i--)
        {
            if (_patterns[i].SameChars(entry))
            {
                return i;
            }
        }
        return -1;
    }

    // If the strength is RESET, then just change the lastEntry to be the current one (so the
    // next entry goes after it); otherwise, remove any old entry for the same characters and
    // add the new one after the last entry.
    private void FixEntry(PatternEntry newEntry)
    {
        // check to see whether the new entry has the same characters as the previous
        // entry did (this can happen when a pattern declaring a difference between two
        // strings that are canonically equivalent is normalized).  If so, and the strength
        // is anything other than IDENTICAL or RESET, throw an exception (you can't
        // declare a string to be unequal to itself).
        if (_lastEntry is not null && newEntry.SameChars(_lastEntry)
            && string.Equals(newEntry.Extension, _lastEntry.Extension, StringComparison.Ordinal))
        {
            if (newEntry.Strength != Collator.Identical && newEntry.Strength != PatternEntry.Reset)
            {
                throw new CollationRuleException(
                    "The entries " + _lastEntry + " and " + newEntry + " are adjacent in the rules, but have conflicting " +
                    "strengths: A character can't be unequal to itself.", -1);
            }

            // otherwise, just skip this entry and behave as though you never saw it
            return;
        }

        var changeLastEntry = true;
        if (newEntry.Strength != PatternEntry.Reset)
        {
            var oldIndex = -1;

            if (newEntry.Chars.Length == 1)
            {
                var c = newEntry.Chars[0];
                var statusIndex = c >> BytePower;
                var bitClump = _statusArray[statusIndex];
                var setBit = unchecked((byte)(BitArrayMask << (c & ByteMask)));

                if (bitClump != 0 && (bitClump & setBit) != 0)
                {
                    oldIndex = LastIndexOf(newEntry);
                }
                else
                {
                    // We're going to add an element that starts with this
                    // character, so go ahead and set its bit.
                    _statusArray[statusIndex] = (byte)(bitClump | setBit);
                }
            }
            else
            {
                oldIndex = LastIndexOf(newEntry);
            }
            if (oldIndex != -1)
            {
                _patterns.RemoveAt(oldIndex);
            }

            _excess.Length = 0;
            var lastIndex = FindLastEntry(_lastEntry, _excess);

            if (_excess.Length != 0)
            {
                newEntry.Extension = _excess.ToString() + newEntry.Extension;
                if (lastIndex != _patterns.Count)
                {
                    _lastEntry = _saveEntry;
                    changeLastEntry = false;
                }
            }
            if (lastIndex == _patterns.Count)
            {
                _patterns.Add(newEntry);
                _saveEntry = newEntry;
            }
            else
            {
                _patterns.Insert(lastIndex, newEntry);
            }
        }
        if (changeLastEntry)
        {
            _lastEntry = newEntry;
        }
    }

    private int FindLastEntry(PatternEntry? entry, StringBuilder excessChars)
    {
        if (entry is null)
        {
            return 0;
        }

        if (entry.Strength != PatternEntry.Reset)
        {
            // Search backwards for string that contains this one;
            // most likely entry is last one
            var oldIndex = -1;
            if (entry.Chars.Length == 1)
            {
                var index = entry.Chars[0] >> BytePower;
                if ((_statusArray[index] & (BitArrayMask << (entry.Chars[0] & ByteMask))) != 0)
                {
                    oldIndex = LastIndexOf(entry);
                }
            }
            else
            {
                oldIndex = LastIndexOf(entry);
            }
            if (oldIndex == -1)
            {
                throw new CollationRuleException("couldn't find last entry: " + entry, oldIndex);
            }
            return oldIndex + 1;
        }
        else
        {
            int i;
            for (i = _patterns.Count - 1; i >= 0; --i)
            {
                var e = _patterns[i];
                if (e.Chars.Length <= entry.Chars.Length
                    && string.CompareOrdinal(e.Chars, 0, entry.Chars, 0, e.Chars.Length) == 0)
                {
                    excessChars.Append(entry.Chars, e.Chars.Length, entry.Chars.Length - e.Chars.Length);
                    break;
                }
            }
            if (i == -1)
            {
                throw new CollationRuleException("couldn't find: " + entry, i);
            }
            return i + 1;
        }
    }
}
