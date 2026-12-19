// New in the port: stands in for Java's own library, which Saxon-HE 13.1 relies on. Ported from
// OpenJDK 21: java.base/java/text/RBCollationTables.java and RBTableBuilder.java.
// C# port by the Sagain-HE contributors.
//
// Copyright (c) 1999, 2022, Oracle and/or its affiliates. All rights reserved.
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
/// The tables a <see cref="RuleBasedCollator"/> orders strings by, built from its rules: each
/// character's collation element, and the tables of contracting and expanding characters.
/// Once built they don't change, so collators share them.
/// </summary>
internal sealed class RBCollationTables
{
    internal const int ExpandCharIndex = 0x7E000000; // Expand index follows
    internal const int ContractCharIndex = 0x7F000000; // contract indexes follow
    internal const int Unmapped = unchecked((int)0xFFFFFFFF);

    internal const int PrimaryOrderMask = unchecked((int)0xffff0000);
    internal const int SecondaryOrderMask = 0x0000ff00;
    internal const int TertiaryOrderMask = 0x000000ff;
    internal const int PrimaryDifferenceOnly = unchecked((int)0xffff0000);
    internal const int SecondaryDifferenceOnly = unchecked((int)0xffffff00);
    internal const int PrimaryOrderShift = 16;
    internal const int SecondaryOrderShift = 8;

    private readonly UCompactIntArray _mapping;
    private readonly List<List<EntryPair>>? _contractTable;
    private readonly List<int[]>? _expandTable;
    private readonly HashSet<int> _contractFlags;

    /// <summary>The tables for some rules.</summary>
    /// <exception cref="CollationRuleException">The rules are wrong.</exception>
    public RBCollationTables(string rules)
    {
        Rules = rules;
        var builder = new Builder();
        builder.Build(rules);
        IsFrenchSec = builder.FrenchSec;
        IsSEAsianSwapping = builder.SeAsianSwapping;
        _mapping = builder.Mapping;
        _contractTable = builder.ContractTable;
        _expandTable = builder.ExpandTable;
        _contractFlags = builder.ContractFlags;
        MaxSecOrder = builder.MaxSecOrder;
        MaxTerOrder = builder.MaxTerOrder;
    }

    /// <summary>The rules the tables were built from.</summary>
    public string Rules { get; }

    /// <summary>Whether secondary differences are compared from the end ("French secondary").</summary>
    public bool IsFrenchSec { get; }

    /// <summary>Whether Thai and Lao vowels that are written before a consonant sort after it.</summary>
    public bool IsSEAsianSwapping { get; }

    public short MaxSecOrder { get; }

    public short MaxTerOrder { get; }

    /// <summary>The contracting-character table of a character that starts one, or null.</summary>
    internal List<EntryPair>? GetContractValues(int ch)
    {
        var index = _mapping.ElementAt(ch) - ContractCharIndex;
        return index >= 0 ? _contractTable![index] : null;
    }

    /// <summary>Whether a character is part of a contracting character sequence.</summary>
    internal bool UsedInContractSeq(int c) => _contractFlags.Contains(c);

    /// <summary>The longest expansion that ends with a collation element.</summary>
    internal int GetMaxExpansion(int order)
    {
        var result = 1;
        if (_expandTable is not null)
        {
            // Right now this does a linear search through the entire
            // expansion table.
            foreach (var valueList in _expandTable)
            {
                var length = valueList.Length;
                if (length > result && valueList[length - 1] == order)
                {
                    result = length;
                }
            }
        }
        return result;
    }

    internal int[] GetExpandValueList(int idx) => _expandTable![idx - ExpandCharIndex];

    /// <summary>A character's entry in the table: its collation element, or an index.</summary>
    internal int GetUnicodeOrder(int ch) => _mapping.ElementAt(ch);

    /// <summary>Reverses part of a string.</summary>
    internal static void Reverse(StringBuilder result, int from, int to)
    {
        var i = from;
        var j = to - 1;
        while (i < j)
        {
            (result[i], result[j]) = (result[j], result[i]);
            i++;
            j--;
        }
    }

    internal static int GetEntry(List<EntryPair> list, string name, bool fwd)
    {
        for (var i = 0; i < list.Count; i++)
        {
            var pair = list[i];
            if (pair.Fwd == fwd && string.Equals(pair.EntryName, name, StringComparison.Ordinal))
            {
                return i;
            }
        }
        return Unmapped;
    }

    /// <summary>Java's <c>RBTableBuilder</c>: builds the tables from the rules.</summary>
    private sealed class Builder
    {
        private const int CharIndex = 0x70000000; // need look up in .commit()
        private const int IgnorableMask = 0x0000ffff;
        private const int PrimaryOrderIncrement = 0x00010000;
        private const int SecondaryOrderIncrement = 0x00000100;
        private const int TertiaryOrderIncrement = 0x00000001;

        internal readonly UCompactIntArray Mapping = new(Unmapped);
        internal readonly HashSet<int> ContractFlags = new();
        internal bool FrenchSec;
        internal bool SeAsianSwapping;
        internal List<List<EntryPair>>? ContractTable;
        internal List<int[]>? ExpandTable;
        internal short MaxSecOrder;
        internal short MaxTerOrder;
        private bool _isOverIgnore;

        public void Build(string pattern)
        {
            if (pattern.Length == 0)
            {
                throw new CollationRuleException("Build rules empty.", 0);
            }

            // Normalize the build rules.  Find occurrences of all decomposed characters
            // and normalize the rules before feeding into the builder.  By "normalize",
            // we mean that all precomposed Unicode characters must be converted into
            // a base character and one or more combining characters (such as accents).
            // When there are multiple combining characters attached to a base character,
            // the combining characters must be in their canonical order
            pattern = RuleNormalizer.Decompose(pattern);

            // Build the merged collation entries
            // Since rules can be specified in any order in the string
            // (e.g. "c , C < d , D < e , E .... C < CH")
            // this splits all of the rules in the string out into separate
            // objects and then sorts them.  In the above example, it merges the
            // "C < CH" rule in just before the "C < D" rule.
            var mPattern = new MergeCollation(pattern);

            var order = 0;

            // Now walk though each entry and add it to my own tables
            for (var i = 0; i < mPattern.Count; ++i)
            {
                var entry = mPattern.GetItemAt(i);
                var groupChars = entry.Chars;
                if (groupChars.Length > 1)
                {
                    switch (groupChars[groupChars.Length - 1])
                    {
                        case '@':
                            FrenchSec = true;
                            groupChars = groupChars.Substring(0, groupChars.Length - 1);
                            break;
                        case '!':
                            SeAsianSwapping = true;
                            groupChars = groupChars.Substring(0, groupChars.Length - 1);
                            break;
                        default:
                            break;
                    }
                }

                order = Increment(entry.Strength, order);
                var expChars = entry.Extension;

                if (expChars.Length != 0)
                {
                    AddExpandOrder(groupChars, expChars, order);
                }
                else if (groupChars.Length > 1)
                {
                    var ch = groupChars[0];
                    if (char.IsHighSurrogate(ch) && groupChars.Length == 2)
                    {
                        AddOrder(ToCodePoint(ch, groupChars[1]), order);
                    }
                    else
                    {
                        AddContractOrder(groupChars, order);
                    }
                }
                else
                {
                    AddOrder(groupChars[0], order);
                }
            }
            AddComposedChars();

            Commit();
            Mapping.Compact();
        }

        // Java's Character.toCodePoint, which doesn't check its arguments are surrogates.
        private static int ToCodePoint(char high, char low) => (high << 10) + low + (0x10000 - (0xD800 << 10) - 0xDC00);

        // Add expanding entries for pre-composed unicode characters so that this
        // collator can be used reasonably well with decomposition turned off.
        private void AddComposedChars()
        {
            // Iterate through all of the pre-composed characters in Unicode
            foreach (var c in JavaNormalizer.ComposedChars)
            {
                // The Java's list of them (sun.text.ComposedCharIter) leaves these ranges out to
                // start up faster, on the grounds that nothing in them decomposes. One character
                // now does (U+11938, new in Unicode 13), so it gets no entry here, as in the Java.
                if (c is (>= 0x30FF and < 0xF900) or (>= 0x115BC and < 0x1D15E) or (>= 0x1D1C1 and < 0x2F800) or >= 0x2FA1E)
                {
                    continue;
                }
                if (GetCharOrder(c) == Unmapped)
                {
                    // We don't already have an ordering for this pre-composed character.
                    //
                    // First, see if the decomposed string is already in our
                    // tables as a single contracting-string ordering.
                    // If so, just map the precomposed character to that order.
                    //
                    // TODO: What we should really be doing here is trying to find the
                    // longest initial substring of the decomposition that is present
                    // in the tables as a contracting character sequence, and find its
                    // ordering.  Then do this recursively with the remaining chars
                    // so that we build a list of orderings, and add that list to
                    // the expansion table.
                    // That would be more correct but also significantly slower, so
                    // I'm not totally sure it's worth doing.
                    var s = JavaNormalizer.GetCanonicalDecomposition(c)!;

                    // sherman/Note: if this is 1 character decomposed string, the
                    // only thing need to do is to check if this decomposed character
                    // has an entry in our order table, this order is not necessary
                    // to be a contraction order, if it does have one, add an entry
                    // for the precomposed character by using the same order, the
                    // previous impl unnecessarily adds a single character expansion
                    // entry.
                    if (s.Length == 1)
                    {
                        var order = GetCharOrder(s[0]);
                        if (order != Unmapped)
                        {
                            AddOrder(c, order);
                        }
                        continue;
                    }
                    else if (s.Length == 2)
                    {
                        var ch0 = s[0];
                        if (char.IsHighSurrogate(ch0))
                        {
                            var order = GetCharOrder(JavaNormalizer.CodePointAt(s, 0));
                            if (order != Unmapped)
                            {
                                AddOrder(c, order);
                            }
                            continue;
                        }
                    }
                    var contractOrder = GetContractOrder(s);
                    if (contractOrder != Unmapped)
                    {
                        AddOrder(c, contractOrder);
                    }
                    else
                    {
                        // We don't have a contracting ordering for the entire string
                        // that results from the decomposition, but if we have orders
                        // for each individual character, we can add an expanding
                        // table entry for the pre-composed character
                        var allThere = true;
                        for (var i = 0; i < s.Length; i++)
                        {
                            if (GetCharOrder(s[i]) == Unmapped)
                            {
                                allThere = false;
                                break;
                            }
                        }
                        if (allThere)
                        {
                            AddExpandOrder(c, s, Unmapped);
                        }
                    }
                }
            }
        }

        // Look up for unmapped values in the expanded character table.
        //
        // When the expanding character tables are built by addExpandOrder,
        // it doesn't know what the final ordering of each character
        // in the expansion will be.  Instead, it just puts the raw character
        // code into the table, adding CHARINDEX as a flag.  Now that we've
        // finished building the mapping table, we can go back and look up
        // that character to see what its real collation order is and
        // stick that into the expansion table.  That lets us avoid doing
        // a two-stage lookup later.
        private void Commit()
        {
            if (ExpandTable is null)
            {
                return;
            }
            foreach (var valueList in ExpandTable)
            {
                for (var j = 0; j < valueList.Length; j++)
                {
                    var order = valueList[j];
                    if (order < ExpandCharIndex && order > CharIndex)
                    {
                        // found a expanding character that isn't filled in yet
                        var ch = order - CharIndex;

                        // Get the real values for the non-filled entry
                        var realValue = GetCharOrder(ch);

                        if (realValue == Unmapped)
                        {
                            // The real value is still unmapped, maybe it's ignorable
                            valueList[j] = IgnorableMask & ch;
                        }
                        else
                        {
                            // just fill in the value
                            valueList[j] = realValue;
                        }
                    }
                }
            }
        }

        // Increment of the last order based on the comparison level.
        private int Increment(int aStrength, int lastValue)
        {
            switch (aStrength)
            {
                case Collator.Primary:
                    // increment priamry order  and mask off secondary and tertiary difference
                    lastValue += PrimaryOrderIncrement;
                    lastValue &= PrimaryOrderMask;
                    _isOverIgnore = true;
                    break;
                case Collator.Secondary:
                    // increment secondary order and mask off tertiary difference
                    lastValue += SecondaryOrderIncrement;
                    lastValue &= SecondaryDifferenceOnly;

                    // record max # of ignorable chars with secondary difference
                    if (!_isOverIgnore)
                    {
                        MaxSecOrder++;
                    }
                    break;
                case Collator.Tertiary:
                    // increment tertiary order
                    lastValue += TertiaryOrderIncrement;

                    // record max # of ignorable chars with tertiary difference
                    if (!_isOverIgnore)
                    {
                        MaxTerOrder++;
                    }
                    break;
                default:
                    break;
            }
            return lastValue;
        }

        // Adds a character and its designated order into the collation table.
        private void AddOrder(int ch, int anOrder)
        {
            // See if the char already has an order in the mapping table
            var order = Mapping.ElementAt(ch);

            if (order >= ContractCharIndex)
            {
                // There's already an entry for this character that points to a contracting
                // character table.  Instead of adding the character directly to the mapping
                // table, we must add it to the contract table instead.
                AddContractOrder(ch >= 0x10000 ? char.ConvertFromUtf32(ch) : ((char)ch).ToString(), anOrder);
            }
            else
            {
                // add the entry to the mapping table,
                // the same later entry replaces the previous one
                Mapping.SetElementAt(ch, anOrder);
            }
        }

        // Adds the contracting string into the collation table.
        private void AddContractOrder(string groupChars, int anOrder, bool fwd = true)
        {
            ContractTable ??= new List<List<EntryPair>>(20);

            // initial character
            var ch = JavaNormalizer.CodePointAt(groupChars, 0);

            // See if the initial character of the string already has a contract table.
            var entry = Mapping.ElementAt(ch);
            var entryTable = GetContractValuesImpl(entry - ContractCharIndex);

            if (entryTable is null)
            {
                // We need to create a new table of contract entries for this base char
                var tableIndex = ContractCharIndex + ContractTable.Count;
                entryTable = new List<EntryPair>(20);
                ContractTable.Add(entryTable);

                // Add the initial character's current ordering first. then
                // update its mapping to point to this contract table
                entryTable.Add(new EntryPair(groupChars.Substring(0, ch >= 0x10000 ? 2 : 1), entry));
                Mapping.SetElementAt(ch, tableIndex);
            }

            // Now add (or replace) this string in the table
            var index = GetEntry(entryTable, groupChars, fwd);
            if (index != Unmapped)
            {
                entryTable[index].Value = anOrder;
            }
            else
            {
                var pair = entryTable[entryTable.Count - 1];

                // NOTE:  This little bit of logic is here to speed CollationElementIterator
                // .nextContractChar().  This code ensures that the longest sequence in
                // this list is always the _last_ one in the list.  This keeps
                // nextContractChar() from having to search the entire list for the longest
                // sequence.
                if (groupChars.Length > pair.EntryName.Length)
                {
                    entryTable.Add(new EntryPair(groupChars, anOrder, fwd));
                }
                else
                {
                    entryTable.Insert(entryTable.Count - 1, new EntryPair(groupChars, anOrder, fwd));
                }
            }

            // If this was a forward mapping for a contracting string, also add a
            // reverse mapping for it, so that CollationElementIterator.previous
            // can work right
            if (fwd && groupChars.Length > 1)
            {
                AddContractFlags(groupChars);
                var reversed = groupChars.ToCharArray();
                JavaReverse(reversed);
                AddContractOrder(new string(reversed), anOrder, false);
            }
        }

        // Java's StringBuilder.reverse: the UTF-16 code units are reversed, but surrogate
        // pairs are kept the right way round.
        private static void JavaReverse(char[] chars)
        {
            Array.Reverse(chars);
            for (var i = 0; i < chars.Length - 1; i++)
            {
                if (char.IsLowSurrogate(chars[i]) && char.IsHighSurrogate(chars[i + 1]))
                {
                    (chars[i], chars[i + 1]) = (chars[i + 1], chars[i]);
                    i++;
                }
            }
        }

        // If the given string has been specified as a contracting string
        // in this collation table, return its ordering.
        // Otherwise return UNMAPPED.
        private int GetContractOrder(string groupChars)
        {
            var result = Unmapped;
            if (ContractTable is not null)
            {
                var ch = JavaNormalizer.CodePointAt(groupChars, 0);
                var entryTable = GetContractValuesImpl(Mapping.ElementAt(ch) - ContractCharIndex);
                if (entryTable is not null)
                {
                    var index = GetEntry(entryTable, groupChars, true);
                    if (index != Unmapped)
                    {
                        result = entryTable[index].Value;
                    }
                }
            }
            return result;
        }

        private int GetCharOrder(int ch)
        {
            var order = Mapping.ElementAt(ch);

            if (order >= ContractCharIndex)
            {
                var groupList = GetContractValuesImpl(order - ContractCharIndex)!;
                order = groupList[0].Value;
            }
            return order;
        }

        private List<EntryPair>? GetContractValuesImpl(int index) => index >= 0 ? ContractTable![index] : null;

        // Adds the expanding string into the collation table.
        private void AddExpandOrder(string contractChars, string expandChars, int anOrder)
        {
            // Create an expansion table entry
            var tableIndex = AddExpansion(anOrder, expandChars);

            // And add its index into the main mapping table
            if (contractChars.Length > 1)
            {
                var ch = contractChars[0];
                if (char.IsHighSurrogate(ch) && contractChars.Length == 2)
                {
                    var ch2 = contractChars[1];
                    if (char.IsLowSurrogate(ch2))
                    {
                        // only add into table when it is a legal surrogate
                        AddOrder(ToCodePoint(ch, ch2), tableIndex);
                    }
                }
                else
                {
                    AddContractOrder(contractChars, tableIndex);
                }
            }
            else
            {
                AddOrder(contractChars[0], tableIndex);
            }
        }

        private void AddExpandOrder(int ch, string expandChars, int anOrder)
        {
            var tableIndex = AddExpansion(anOrder, expandChars);
            AddOrder(ch, tableIndex);
        }

        // Create a new entry in the expansion table that contains the orderings
        // for the given characters.  If anOrder is valid, it is added to the
        // beginning of the expanded list of orders.
        private int AddExpansion(int anOrder, string expandChars)
        {
            ExpandTable ??= new List<int[]>(20);

            // If anOrder is valid, we want to add it at the beginning of the list
            var offset = anOrder == Unmapped ? 0 : 1;

            var valueList = new int[expandChars.Length + offset];
            if (offset == 1)
            {
                valueList[0] = anOrder;
            }

            var j = offset;
            for (var i = 0; i < expandChars.Length; i++)
            {
                var ch0 = expandChars[i];
                int ch;
                if (char.IsHighSurrogate(ch0))
                {
                    if (++i == expandChars.Length || !char.IsLowSurrogate(expandChars[i]))
                    {
                        // ether we are missing the low surrogate or the next char
                        // is not a legal low surrogate, so stop loop
                        break;
                    }
                    ch = ToCodePoint(ch0, expandChars[i]);
                }
                else
                {
                    ch = ch0;
                }

                var mapValue = GetCharOrder(ch);

                if (mapValue != Unmapped)
                {
                    valueList[j++] = mapValue;
                }
                else
                {
                    // can't find it in the table, will be filled in by commit().
                    valueList[j++] = CharIndex + ch;
                }
            }
            if (j < valueList.Length)
            {
                // we had at least one supplementary character, the size of valueList
                // is bigger than it really needs...
                Array.Resize(ref valueList, j);
            }

            // Add the expanding char list into the expansion table.
            var tableIndex = ExpandCharIndex + ExpandTable.Count;
            ExpandTable.Add(valueList);

            return tableIndex;
        }

        private void AddContractFlags(string chars)
        {
            for (var i = 0; i < chars.Length; i++)
            {
                var c0 = chars[i];
                var c = char.IsHighSurrogate(c0) ? ToCodePoint(c0, chars[++i]) : c0;
                ContractFlags.Add(c);
            }
        }
    }
}
