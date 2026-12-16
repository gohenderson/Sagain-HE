// Ported from net/sf/saxon/expr/sort/HTML5CaseBlindCollator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Str;

namespace Sagain.Expr.Sort;

/// <summary>
/// The HTML ASCII case-insensitive collation: code point order, with the ASCII letters a to z
/// taken as A to Z. (Java <c>HTML5CaseBlindCollator</c>.)
/// </summary>
internal sealed class Html5CaseBlindCollator : ISubstringMatcher
{
    /// <summary>The one instance.</summary>
    public static Html5CaseBlindCollator Instance { get; } = new();

    private Html5CaseBlindCollator()
    {
    }

    /// <inheritdoc/>
    public string CollationUri => NamespaceConstant.Html5CaseBlindCollationUri;

    /// <inheritdoc/>
    public int CompareStrings(UnicodeString o1, UnicodeString o2) => CompareCs(o1, o2);

    private static int CompareCs(UnicodeString a, UnicodeString b)
    {
        if (a is null)
        {
            throw new ArgumentNullException(nameof(a));
        }
        if (b is null)
        {
            throw new ArgumentNullException(nameof(b));
        }
        // Code points, not UTF-16 code units, so compare character by character
        var alen = a.Length;
        var blen = b.Length;
        long i = 0;
        long j = 0;
        while (true)
        {
            if (i == alen)
            {
                return j == blen ? 0 : -1;
            }
            if (j == blen)
            {
                return +1;
            }
            var nexta = a.CodePointAt(i++);
            var nextb = b.CodePointAt(j++);
            if (nexta is >= 'a' and <= 'z')
            {
                nexta += 'A' - 'a';
            }
            if (nextb is >= 'a' and <= 'z')
            {
                nextb += 'A' - 'a';
            }
            var c = nexta - nextb;
            if (c != 0)
            {
                return c;
            }
        }
    }

    /// <inheritdoc/>
    public bool ComparesEqual(UnicodeString s1, UnicodeString s2) => CompareCs(s1, s2) == 0;

    /// <inheritdoc/>
    public bool IsEqualToEmpty(UnicodeString s1) => ComparesEqual(s1, EmptyUnicodeString.Instance);

    /// <inheritdoc/>
    public bool Contains(UnicodeString s1, UnicodeString s2) => Normalize(s1).IndexOf(Normalize(s2), 0) >= 0;

    /// <summary>Whether the first string ends with the second, ignoring ASCII case.</summary>
    /// <param name="s1">The string.</param>
    /// <param name="s2">The possible ending.</param>
    /// <remarks>SAXON-BUGS.md 44: the Java throws when the second string is the longer; this is false.</remarks>
    public bool EndsWith(UnicodeString s1, UnicodeString s2)
    {
        if (s1 is null)
        {
            throw new ArgumentNullException(nameof(s1));
        }
        if (s2 is null)
        {
            throw new ArgumentNullException(nameof(s2));
        }
        if (s2.Length > s1.Length)
        {
            return false;
        }
        return Normalize(s1).HasSubstring(Normalize(s2), s1.Length - s2.Length);
    }

    /// <inheritdoc/>
    public bool StartsWith(UnicodeString s1, UnicodeString s2) => Normalize(s1).HasSubstring(Normalize(s2), 0);

    /// <inheritdoc/>
    public UnicodeString SubstringAfter(UnicodeString s1, UnicodeString s2)
    {
        var i = Normalize(s1).IndexOf(Normalize(s2), 0);
        if (i < 0)
        {
            return EmptyUnicodeString.Instance;
        }
        return s1.Substring(i + s2.Length, s1.Length);
    }

    /// <inheritdoc/>
    public UnicodeString SubstringBefore(UnicodeString s1, UnicodeString s2)
    {
        var j = Normalize(s1).IndexOf(Normalize(s2), 0);
        if (j < 0)
        {
            return EmptyUnicodeString.Instance;
        }
        return s1.Prefix(j);
    }

    /// <summary>The string with a to z in upper case.</summary>
    /// <param name="s">The string.</param>
    public IAtomicMatchKey GetCollationKey(UnicodeString s) => Normalize(s);

    private static UnicodeString Normalize(UnicodeString cs)
    {
        if (cs is null)
        {
            throw new ArgumentNullException(nameof(cs));
        }
        var tb = TwineBuilder.Make((int)cs.Length);
        foreach (var c in cs.CodePoints())
        {
            tb = c is >= 'a' and <= 'z' ? tb.Append(c + 'A' - 'a') : tb.Append(c);
        }
        return tb.ToUnicodeString();
    }
}
