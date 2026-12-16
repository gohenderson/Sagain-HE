// Ported from net/sf/saxon/expr/sort/RuleBasedSubstringMatcher.java and
// net/sf/saxon/expr/sort/UcaCollatorUsingJava.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.JavaText;

namespace Sagain.Expr.Sort;

/// <summary>
/// Substring matching over collation elements: Java's <c>collationStartsWith</c> and
/// <c>collationContains</c>, which <c>RuleBasedSubstringMatcher</c> and
/// <c>UcaCollatorUsingJava</c> each have a copy of. The copies differ in how two elements are
/// compared and in whether wholly ignorable elements (0) are skipped.
/// </summary>
/// <remarks>
/// After a match that doesn't work out, the Java goes back to the offset it noted and looks on
/// from there. With a collator that decomposes, the offset of an element that comes from the
/// middle of a decomposed character is where that character starts, so the Java finds the same
/// element again, for ever (SAXON-BUGS.md). The port does as the Java does while the offsets it
/// goes back to grow; when one doesn't, it goes back to the last offset and counts elements from
/// there instead, so it always ends.
/// </remarks>
internal sealed class CollationElementMatcher
{
    private readonly bool _skipIgnorable;
    private readonly Func<int, int, bool> _matches;

    /// <summary>A matcher.</summary>
    /// <param name="skipIgnorable">Whether elements that are 0 are skipped.</param>
    /// <param name="matches">Whether two elements match.</param>
    public CollationElementMatcher(bool skipIgnorable, Func<int, int, bool> matches)
    {
        _skipIgnorable = skipIgnorable;
        _matches = matches;
    }

    private int Next(CollationElementIterator iterator)
    {
        int e;
        do
        {
            e = iterator.Next();
        }
        while (_skipIgnorable && e == 0);
        return e;
    }

    /// <summary>
    /// Whether the elements of one string, from where its iterator is, start with all the
    /// elements of another.
    /// </summary>
    public bool StartsWith(CollationElementIterator s0, CollationElementIterator s1)
    {
        while (true)
        {
            var e1 = Next(s1);
            if (e1 == CollationElementIterator.NullOrder)
            {
                return true;
            }
            var e0 = Next(s0);
            if (e0 == CollationElementIterator.NullOrder || !_matches(e0, e1))
            {
                return false;
            }
        }
    }

    /// <summary>Whether one string contains another.</summary>
    /// <param name="s0">The elements of the containing string.</param>
    /// <param name="s1">The elements of the contained string.</param>
    /// <param name="offsets">If not null and there's a match, <c>offsets[0]</c> is set to the
    /// offset of the match's start and <c>offsets[1]</c> to the offset of its end.</param>
    /// <param name="matchAtEnd">Whether the match must be at the end of the string.</param>
    public bool Contains(CollationElementIterator s0, CollationElementIterator s1, int[]? offsets, bool matchAtEnd)
    {
        var e1 = Next(s1);
        if (e1 == CollationElementIterator.NullOrder)
        {
            return true;
        }
        var e0 = CollationElementIterator.NullOrder;

        // New in the port (see the remarks): the offset last gone back to, how many elements
        // have been read since, and whether the offsets have stopped growing.
        var lastStart = -1;
        var read = 0;
        var counting = false;
        while (true)
        {
            // scan the first string to find a matching character
            while (!_matches(e0, e1))
            {
                e0 = Next(s0);
                read++;
                if (e0 == CollationElementIterator.NullOrder)
                {
                    // hit the end, no match
                    return false;
                }
            }

            // matched first character, note the position of the possible match
            var start = s0.Offset;
            if (StartsWith(s0, s1))
            {
                if (matchAtEnd)
                {
                    e0 = Next(s0);
                    if (e0 == CollationElementIterator.NullOrder)
                    {
                        // the match is at the end
                        return true;
                    }

                    // else ignore this match and keep looking
                }
                else
                {
                    if (offsets is not null)
                    {
                        offsets[0] = start - 1;
                        offsets[1] = s0.Offset;
                    }
                    return true;
                }
            }

            // reset the position and try again
            if (!counting && start > lastStart)
            {
                lastStart = start;
                GoBackTo(s0, start);
                read = 0;
            }
            else
            {
                // The Java would find this element again and again: go on from the one after it.
                counting = true;
                var skip = read;
                GoBackTo(s0, lastStart);
                for (var i = 0; i < skip; i++)
                {
                    Next(s0);
                }
            }
            s1.Reset();
            e0 = CollationElementIterator.NullOrder;
            e1 = Next(s1);

            // loop round to try again
        }
    }

    private static void GoBackTo(CollationElementIterator s0, int start)
    {
        s0.SetOffset(start);

        // workaround for a difference between JDK 1.4.0 and JDK 1.4.1
        if (s0.Offset != start)
        {
            // JDK 1.4.0 takes this path
            s0.Next();
        }
    }
}
