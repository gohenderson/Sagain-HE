// New in the port: stands in for Java's own library, which Saxon-HE 13.1 relies on. Ported from
// OpenJDK 21: java.base/java/text/RuleBasedCollator.java, Collator.java and RuleBasedCollationKey.java.
// C# port by the Sagain-HE contributors.
//
// Copyright (c) 1997, 2025, Oracle and/or its affiliates. All rights reserved.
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

namespace Saxon.JavaText;

/// <summary>The strengths and decomposition modes of Java's <c>java.text.Collator</c>.</summary>
internal static class Collator
{
    /// <summary>Only primary differences count: base letters.</summary>
    public const int Primary = 0;

    /// <summary>Secondary differences count too: accents.</summary>
    public const int Secondary = 1;

    /// <summary>Tertiary differences count too: case.</summary>
    public const int Tertiary = 2;

    /// <summary>All differences count: strings that are otherwise equal are ordered by
    /// their (decomposed) UTF-16 code units.</summary>
    public const int Identical = 3;

    /// <summary>Accented characters aren't decomposed for collation.</summary>
    public const int NoDecomposition = 0;

    /// <summary>Characters that are canonical variants are decomposed (NFD).</summary>
    public const int CanonicalDecomposition = 1;

    /// <summary>Canonical and compatibility variants are decomposed (NFKD).</summary>
    public const int FullDecomposition = 2;
}

/// <summary>
/// Java's <c>java.text.RuleBasedCollator</c>: a collation from a table of rules, such as
/// <c>&lt; a, A &lt; b, B</c>. Saxon's collations with a language, a strength or rules are built
/// on it, so the port has its own to order strings as Saxon on Java does, on every host.
/// </summary>
/// <remarks>
/// Unlike the Java's, a collator keeps no state between calls: any number of threads can use
/// one, as long as none changes its strength or decomposition.
/// </remarks>
internal sealed class RuleBasedCollator : IComparer<string>
{
    private const int CollationKeyOffset = 1;

    /// <summary>A collator from rules, with canonical decomposition, as Java's public
    /// constructor gives.</summary>
    /// <exception cref="CollationRuleException">The rules are wrong.</exception>
    public RuleBasedCollator(string rules)
        : this(new RBCollationTables(rules ?? throw new ArgumentNullException(nameof(rules))), Collator.CanonicalDecomposition)
    {
    }

    internal RuleBasedCollator(RBCollationTables tables, int decomposition)
    {
        Tables = tables;
        Decomposition = decomposition;
    }

    /// <summary>One of <see cref="Collator"/>'s strengths; tertiary to begin with.</summary>
    public int Strength { get; set; } = Collator.Tertiary;

    /// <summary>One of <see cref="Collator"/>'s decomposition modes.</summary>
    public int Decomposition { get; set; }

    /// <summary>The collator's rules.</summary>
    public string Rules => Tables.Rules;

    internal RBCollationTables Tables { get; }

#if NET
    /// <summary>Spike: the table-driven engine that answers instead, if any.</summary>
    internal DataCollation.Engine? DataEngine { get; init; }
#endif

    /// <summary>An iterator over a string's collation elements.</summary>
    public CollationElementIterator GetCollationElementIterator(string source) => new(source, this);

    /// <summary>
    /// Compares the character data stored in two different strings based on the
    /// collation rules.
    /// </summary>
    public int Compare(string? source, string? target)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        if (target is null)
        {
            throw new ArgumentNullException(nameof(target));
        }
#if NET
        if (DataEngine is not null)
        {
            return DataEngine.Compare(source, target, DataCollation.Settings.FromJdk(Strength, Decomposition));
        }
#endif

        // The basic algorithm here is that we use CollationElementIterators
        // to step through both the source and target strings.  We compare each
        // collation element in the source string against the corresponding one
        // in the target, checking for differences.
        //
        // If a difference is found, we set <result> to LESS or GREATER to
        // indicate whether the source string is less or greater than the target.
        //
        // However, it's not that simple.  If we find a tertiary difference
        // (e.g. 'A' vs. 'a') near the beginning of a string, it can be
        // overridden by a primary difference (e.g. "A" vs. "B") much farther on.
        // Similarly, we have to keep track of secondary differences.
        //
        // In addition to the ordering of the elements, we also need to be
        // able to handle ignorable characters.  If one string contains ignorables
        // and the other doesn't, we skip them.  When both sides are ignorable,
        // they are compared in the normal way.
        if (string.Equals(source, target, StringComparison.Ordinal))
        {
            return 0;
        }

        var result = 0;
        var sourceCursor = GetCollationElementIterator(source);
        var targetCursor = GetCollationElementIterator(target);

        int sOrder = 0, tOrder = 0;

        var initialCheckSecTer = Strength >= Collator.Secondary;
        var checkSecTer = initialCheckSecTer;
        var checkTertiary = Strength >= Collator.Tertiary;

        bool gets = true, gett = true;

        while (true)
        {
            // Get the next collation element in each of the strings, unless
            // we've been requested to skip it.
            if (gets)
            {
                sOrder = sourceCursor.Next();
            }
            else
            {
                gets = true;
            }
            if (gett)
            {
                tOrder = targetCursor.Next();
            }
            else
            {
                gett = true;
            }

            // If we've hit the end of one of the strings, jump out of the loop
            if (sOrder == CollationElementIterator.NullOrder || tOrder == CollationElementIterator.NullOrder)
            {
                break;
            }

            var pSOrder = CollationElementIterator.PrimaryOrder(sOrder);
            var pTOrder = CollationElementIterator.PrimaryOrder(tOrder);

            // If there's no difference at this position, we can skip it
            if (sOrder == tOrder)
            {
                if (Tables.IsFrenchSec && pSOrder != 0)
                {
                    if (!checkSecTer)
                    {
                        // in french, a secondary difference more to the right is stronger,
                        // so accents have to be checked with each base element
                        checkSecTer = initialCheckSecTer;

                        // but tertiary differences are less important than the first
                        // secondary difference, so checking tertiary remains disabled
                        checkTertiary = false;
                    }
                }
                continue;
            }

            // Compare primary differences first.
            if (pSOrder != pTOrder)
            {
                if (sOrder == 0)
                {
                    // The entire source element is ignorable.
                    // Skip to the next source element, but don't fetch another target element.
                    gett = false;
                    continue;
                }
                if (tOrder == 0)
                {
                    gets = false;
                    continue;
                }

                // The source and target elements aren't ignorable, but it's still possible
                // for the primary component of one of the elements to be ignorable....
                if (pSOrder == 0)
                {
                    // primary order in source is ignorable
                    // The source's primary is ignorable, but the target's isn't.  We treat ignorables
                    // as a secondary difference, so remember that we found one.
                    if (checkSecTer)
                    {
                        result = 1; // (strength is SECONDARY)
                        checkSecTer = false;
                    }

                    // Skip to the next source element, but don't fetch another target element.
                    gett = false;
                }
                else if (pTOrder == 0)
                {
                    // record differences - see the comment above.
                    if (checkSecTer)
                    {
                        result = -1; // (strength is SECONDARY)
                        checkSecTer = false;
                    }

                    // Skip to the next source element, but don't fetch another target element.
                    gets = false;
                }
                else
                {
                    // Neither of the orders is ignorable, and we already know that the primary
                    // orders are different because of the (pSOrder != pTOrder) test above.
                    // Record the difference and stop the comparison.
                    return pSOrder < pTOrder ? -1 : 1; // (strength is PRIMARY)
                }
            }
            else
            {
                // else of if ( pSOrder != pTOrder )
                // primary order is the same, but complete order is different. So there
                // are no base elements at this point, only ignorables (Since the strings are
                // normalized)
                if (checkSecTer)
                {
                    // a secondary or tertiary difference may still matter
                    var secSOrder = CollationElementIterator.SecondaryOrder(sOrder);
                    var secTOrder = CollationElementIterator.SecondaryOrder(tOrder);
                    if (secSOrder != secTOrder)
                    {
                        // there is a secondary difference
                        result = secSOrder < secTOrder ? -1 : 1; // (strength is SECONDARY)
                        checkSecTer = false;

                        // (even in french, only the first secondary difference within
                        //  a base character matters)
                    }
                    else
                    {
                        if (checkTertiary)
                        {
                            // a tertiary difference may still matter
                            var terSOrder = CollationElementIterator.TertiaryOrder(sOrder);
                            var terTOrder = CollationElementIterator.TertiaryOrder(tOrder);
                            if (terSOrder != terTOrder)
                            {
                                // there is a tertiary difference
                                result = terSOrder < terTOrder ? -1 : 1; // (strength is TERTIARY)
                                checkTertiary = false;
                            }
                        }
                    }
                }
            }
        }

        if (sOrder != CollationElementIterator.NullOrder)
        {
            // (tOrder must be CollationElementIterator::NULLORDER,
            //  since this point is only reached when sOrder or tOrder is NULLORDER.)
            // The source string has more elements, but the target string hasn't.
            do
            {
                if (CollationElementIterator.PrimaryOrder(sOrder) != 0)
                {
                    // We found an additional non-ignorable base character in the source string.
                    // This is a primary difference, so the source is greater
                    return 1; // (strength is PRIMARY)
                }
                else if (CollationElementIterator.SecondaryOrder(sOrder) != 0)
                {
                    // Additional secondary elements mean the source string is greater
                    if (checkSecTer)
                    {
                        result = 1; // (strength is SECONDARY)
                        checkSecTer = false;
                    }
                }
            }
            while ((sOrder = sourceCursor.Next()) != CollationElementIterator.NullOrder);
        }
        else if (tOrder != CollationElementIterator.NullOrder)
        {
            // The target string has more elements, but the source string hasn't.
            do
            {
                if (CollationElementIterator.PrimaryOrder(tOrder) != 0)
                {
                    // We found an additional non-ignorable base character in the target string.
                    // This is a primary difference, so the source is less
                    return -1; // (strength is PRIMARY)
                }
                else if (CollationElementIterator.SecondaryOrder(tOrder) != 0)
                {
                    // Additional secondary elements in the target mean the source string is less
                    if (checkSecTer)
                    {
                        result = -1; // (strength is SECONDARY)
                        checkSecTer = false;
                    }
                }
            }
            while ((tOrder = targetCursor.Next()) != CollationElementIterator.NullOrder);
        }

        // For IDENTICAL comparisons, we use a bitwise character comparison
        // as a tiebreaker if all else is equal
        if (result == 0 && Strength == Collator.Identical)
        {
            return Decomposition switch
            {
                Collator.CanonicalDecomposition => JavaCompareTo(
                    JavaNormalizer.Normalize(source, NormalizationForm.FormD),
                    JavaNormalizer.Normalize(target, NormalizationForm.FormD)),
                Collator.FullDecomposition => JavaCompareTo(
                    JavaNormalizer.Normalize(source, NormalizationForm.FormKD),
                    JavaNormalizer.Normalize(target, NormalizationForm.FormKD)),
                _ => JavaCompareTo(source, target),
            };
        }
        return result;
    }

    // Java's String.compareTo: the difference of the first UTF-16 code units that differ, or
    // of the lengths. (Saxon looks at the sign only, but SimpleCollation hands the number on.)
    private static int JavaCompareTo(string a, string b)
    {
        var n = Math.Min(a.Length, b.Length);
        for (var i = 0; i < n; i++)
        {
            if (a[i] != b[i])
            {
                return a[i] - b[i];
            }
        }
        return a.Length - b.Length;
    }

    /// <summary>
    /// Transforms the string into a series of characters that can be compared, UTF-16 code
    /// unit by code unit, to order strings as <see cref="Compare"/> does: the string of a
    /// Java <c>CollationKey</c>.
    /// </summary>
    public string GetCollationKeyString(string source)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
#if NET
        if (DataEngine is not null)
        {
            var k = DataEngine.JdkKey(source, DataCollation.Settings.FromJdk(Strength, Decomposition));
            var chars = new char[k.Length / 2];
            for (var i = 0; i < chars.Length; i++)
            {
                chars[i] = (char)((k[2 * i] << 8) | k[2 * i + 1]);
            }
            return new string(chars);
        }
#endif

        // The basic algorithm here is to find all of the collation elements for each
        // character in the source string, convert them to a char representation,
        // and put them into the collation key.  But it's trickier than that.
        // Each collation element in a string has three components: primary (A vs B),
        // secondary (A vs A-acute), and tertiary (A' vs a); and a primary difference
        // at the end of a string takes precedence over a secondary or tertiary
        // difference earlier in the string.
        //
        // To account for this, we put all of the primary orders at the beginning of the
        // string, followed by the secondary and tertiary orders, separated by nulls.
        //
        // Here's a hypothetical example, with the collation element represented as
        // a three-digit number, one digit for primary, one for secondary, etc.
        //
        // String:              A     a     B   é <--(e-acute)
        // Collation Elements: 101   100   201  510
        //
        // Collation Key:      1125<null>0001<null>1010
        //
        // To make things even trickier, secondary differences (accent marks) are compared
        // starting at the *end* of the string in languages with French secondary ordering.
        // But when comparing the accent marks on a single base character, they are compared
        // from the beginning.  To handle this, we reverse all of the accents that belong
        // to each base character, then we reverse the entire string of secondary orderings
        // at the end.  Taking the same example above, a French collator might return
        // this instead:
        //
        // Collation Key:      1125<null>1000<null>1010
        var primResult = new StringBuilder();
        var secResult = new StringBuilder();
        var terResult = new StringBuilder();
        int order;
        var compareSec = Strength >= Collator.Secondary;
        var compareTer = Strength >= Collator.Tertiary;
        var preSecIgnore = 0;

        var sourceCursor = GetCollationElementIterator(source);

        // walk through each character
        while ((order = sourceCursor.Next()) != CollationElementIterator.NullOrder)
        {
            int secOrder = CollationElementIterator.SecondaryOrder(order);
            int terOrder = CollationElementIterator.TertiaryOrder(order);
            if (CollationElementIterator.PrimaryOrder(order) != 0)
            {
                primResult.Append(unchecked((char)(CollationElementIterator.PrimaryOrder(order) + CollationKeyOffset)));

                if (compareSec)
                {
                    // accumulate all of the ignorable/secondary characters attached
                    // to a given base character
                    if (Tables.IsFrenchSec && preSecIgnore < secResult.Length)
                    {
                        // If we've accumulated any secondary characters after the last base character,
                        // reverse them.
                        RBCollationTables.Reverse(secResult, preSecIgnore, secResult.Length);
                    }

                    // Remember where we are in the secondary orderings - this is how far back
                    // to go if we need to reverse them later.
                    secResult.Append(unchecked((char)(secOrder + CollationKeyOffset)));
                    preSecIgnore = secResult.Length;
                }
                if (compareTer)
                {
                    terResult.Append(unchecked((char)(terOrder + CollationKeyOffset)));
                }
            }
            else
            {
                if (compareSec && secOrder != 0)
                {
                    secResult.Append(unchecked((char)(secOrder + Tables.MaxSecOrder + CollationKeyOffset)));
                }
                if (compareTer && terOrder != 0)
                {
                    terResult.Append(unchecked((char)(terOrder + Tables.MaxTerOrder + CollationKeyOffset)));
                }
            }
        }
        if (Tables.IsFrenchSec)
        {
            if (preSecIgnore < secResult.Length)
            {
                // If we've accumulated any secondary characters after the last base character,
                // reverse them.
                RBCollationTables.Reverse(secResult, preSecIgnore, secResult.Length);
            }

            // And now reverse the entire secResult to get French secondary ordering.
            RBCollationTables.Reverse(secResult, 0, secResult.Length);
        }
        primResult.Append((char)0);
        secResult.Append((char)0);
        secResult.Append(terResult);
        primResult.Append(secResult);

        if (Strength == Collator.Identical)
        {
            primResult.Append((char)0);
            primResult.Append(Decomposition switch
            {
                Collator.CanonicalDecomposition => JavaNormalizer.Normalize(source, NormalizationForm.FormD),
                Collator.FullDecomposition => JavaNormalizer.Normalize(source, NormalizationForm.FormKD),
                _ => source,
            });
        }
        return primResult.ToString();
    }

    /// <summary>
    /// The bytes of a Java <c>CollationKey</c> (its <c>toByteArray</c>): each UTF-16 code unit
    /// of <see cref="GetCollationKeyString"/>, high byte first. Keys compared byte by byte,
    /// unsigned, order strings as <see cref="Compare"/> does.
    /// </summary>
    public byte[] GetCollationKey(string source)
    {
        var key = GetCollationKeyString(source);
        var dest = new byte[2 * key.Length];
        var j = 0;
        foreach (var c in key)
        {
            dest[j++] = (byte)(c >> 8);
            dest[j++] = (byte)(c & 0x00ff);
        }
        return dest;
    }
}
