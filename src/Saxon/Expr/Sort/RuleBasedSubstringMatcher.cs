// Ported from net/sf/saxon/expr/sort/RuleBasedSubstringMatcher.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.JavaText;
using Sagain.Lib;
using Sagain.Str;

namespace Sagain.Expr.Sort;

/// <summary>
/// A collation over a <see cref="RuleBasedCollator"/> that can also match substrings
/// (<c>contains()</c> and the rest), by comparing the strings' collation elements.
/// </summary>
/// <remarks>
/// The offsets the collation elements give are UTF-16 offsets, which the Java uses as they are
/// to cut a <c>UnicodeString</c>, whose offsets are code points; the port converts them
/// (SAXON-BUGS.md). The matching itself is in <see cref="CollationElementMatcher"/>.
/// </remarks>
internal sealed class RuleBasedSubstringMatcher : SimpleCollation, ISubstringMatcher
{
    /// <summary>A substring matcher over a collator.</summary>
    /// <param name="uri">The collation URI.</param>
    /// <param name="collator">The collator.</param>
    public RuleBasedSubstringMatcher(string uri, RuleBasedCollator collator)
        : base(uri, collator)
    {
    }

    // Elements match if they're the same; wholly ignorable elements are skipped.
    private static readonly CollationElementMatcher Matcher = new(true, static (e0, e1) => e0 == e1);

    private RuleBasedCollator Collator => (RuleBasedCollator)Comparator;

    /// <inheritdoc/>
    public override IAtomicMatchKey GetCollationKey(UnicodeString s) =>
        new CollationMatchKey(Collator.GetCollationKey(s.ToString()));

    /// <inheritdoc/>
    public bool Contains(UnicodeString s1, UnicodeString s2)
    {
        var collator = Collator;
        var iter1 = collator.GetCollationElementIterator(s1.ToString());
        var iter2 = collator.GetCollationElementIterator(s2.ToString());
        return Matcher.Contains(iter1, iter2, null, false);
    }

    /// <inheritdoc/>
    public bool EndsWith(UnicodeString s1, UnicodeString s2)
    {
        var collator = Collator;
        var iter1 = collator.GetCollationElementIterator(s1.ToString());
        var iter2 = collator.GetCollationElementIterator(s2.ToString());
        return Matcher.Contains(iter1, iter2, null, true);
    }

    /// <inheritdoc/>
    public bool StartsWith(UnicodeString s1, UnicodeString s2)
    {
        var collator = Collator;
        var iter1 = collator.GetCollationElementIterator(s1.ToString());
        var iter2 = collator.GetCollationElementIterator(s2.ToString());
        return Matcher.StartsWith(iter1, iter2);
    }

    /// <inheritdoc/>
    public UnicodeString SubstringAfter(UnicodeString s1, UnicodeString s2)
    {
        var collator = Collator;
        var g1 = s1.ToString();
        var iter1 = collator.GetCollationElementIterator(g1);
        var iter2 = collator.GetCollationElementIterator(s2.ToString());
        var ia = new int[2];
        return Matcher.Contains(iter1, iter2, ia, false)
            ? s1.Substring(CodePointOffset(g1, ia[1]))
            : EmptyUnicodeString.Instance;
    }

    /// <inheritdoc/>
    public UnicodeString SubstringBefore(UnicodeString s1, UnicodeString s2)
    {
        var collator = Collator;
        var g1 = s1.ToString();
        var iter1 = collator.GetCollationElementIterator(g1);
        var iter2 = collator.GetCollationElementIterator(s2.ToString());
        var ib = new int[2];
        return Matcher.Contains(iter1, iter2, ib, false)
            ? s1.Prefix(CodePointOffset(g1, ib[0]))
            : EmptyUnicodeString.Instance;
    }

    /// <summary>The number of code points before a UTF-16 offset of a string.</summary>
    internal static long CodePointOffset(string s, int utf16Offset)
    {
        long cp = 0;
        for (var i = 0; i < utf16Offset && i < s.Length; i++)
        {
            if (!(char.IsLowSurrogate(s[i]) && i > 0 && char.IsHighSurrogate(s[i - 1])))
            {
                cp++;
            }
        }
        return cp;
    }
}
