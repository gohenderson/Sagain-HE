// Ported from net/sf/saxon/expr/sort/UnicodeCaseBlindCollator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Str;

namespace Sagain.Expr.Sort;

/// <summary>
/// The Unicode case-insensitive collation: code point order of the strings in lower case.
/// (Java <c>UnicodeCaseBlindCollator</c>.)
/// </summary>
/// <remarks>
/// SAXON-BUGS.md 44 and 45: the Java's <c>endsWith</c> throws when the second string is the
/// longer, and its <c>substringAfter</c> and <c>substringBefore</c> use positions in the
/// lower-cased string on the original, which is wrong where lower-casing changes a string's
/// length (U+0130 becomes two code points). The port answers false, and maps the positions
/// back to the original string.
/// </remarks>
internal sealed class UnicodeCaseBlindCollator : ISubstringMatcher
{
    /// <summary>The one instance.</summary>
    public static UnicodeCaseBlindCollator Instance { get; } = new();

    private UnicodeCaseBlindCollator()
    {
    }

    /// <inheritdoc/>
    public string CollationUri => NamespaceConstant.UnicodeCaseBlindCollationUri;

    /// <inheritdoc/>
    public int CompareStrings(UnicodeString o1, UnicodeString o2) => CompareCs(o1, o2);

    private static int CompareCs(UnicodeString a, UnicodeString b) =>
        CodepointCollator.Instance.CompareStrings(Normalize(a), Normalize(b));

    /// <inheritdoc/>
    public bool ComparesEqual(UnicodeString s1, UnicodeString s2) => CompareCs(s1, s2) == 0;

    /// <inheritdoc/>
    public bool IsEqualToEmpty(UnicodeString s1) => ComparesEqual(s1, EmptyUnicodeString.Instance);

    /// <inheritdoc/>
    public bool Contains(UnicodeString s1, UnicodeString s2) => Normalize(s1).IndexOf(Normalize(s2), 0) >= 0;

    /// <inheritdoc/>
    public bool EndsWith(UnicodeString s1, UnicodeString s2)
    {
        var n1 = Normalize(s1);
        var n2 = Normalize(s2);
        if (n2.Length > n1.Length)
        {
            return false;
        }
        return n1.HasSubstring(n2, n1.Length - n2.Length);
    }

    /// <inheritdoc/>
    public bool StartsWith(UnicodeString s1, UnicodeString s2) => Normalize(s1).HasSubstring(Normalize(s2), 0);

    /// <inheritdoc/>
    public UnicodeString SubstringAfter(UnicodeString s1, UnicodeString s2)
    {
        var n2 = Normalize(s2);
        var (n1, starts) = NormalizeWithPositions(s1);
        var i = n1.IndexOf(n2, 0);
        if (i < 0)
        {
            return EmptyUnicodeString.Instance;
        }
        return s1.Substring(OriginalPosition(starts, i + n2.Length, s1.Length), s1.Length);
    }

    /// <inheritdoc/>
    public UnicodeString SubstringBefore(UnicodeString s1, UnicodeString s2)
    {
        var (n1, starts) = NormalizeWithPositions(s1);
        var j = n1.IndexOf(Normalize(s2), 0);
        if (j < 0)
        {
            return EmptyUnicodeString.Instance;
        }
        return s1.Prefix(OriginalPosition(starts, j, s1.Length));
    }

    /// <summary>The string in lower case.</summary>
    /// <param name="s">The string.</param>
    public IAtomicMatchKey GetCollationKey(UnicodeString s) => Normalize(s);

    private static UnicodeString Normalize(UnicodeString cs) => ToLower.Transform(cs);

    // The string in lower case, and where each original code point's lower case starts in it.
    private static (UnicodeString Lower, List<long> Starts) NormalizeWithPositions(UnicodeString cs)
    {
        if (cs is null)
        {
            throw new ArgumentNullException(nameof(cs));
        }
        var starts = new List<long>((int)cs.Length);
        var tb = TwineBuilder.Make((int)cs.Length);
        long position = 0;
        foreach (var cp in cs.CodePoints())
        {
            starts.Add(position);
            var lower = ToLower.Transform(new UnicodeChar(cp));
            position += lower.Length;
            tb = tb.Append(lower);
        }
        return (tb.ToUnicodeString(), starts);
    }

    // The position in the original string of a position in the lower-cased one: the first
    // original code point whose lower case starts there or later.
    private static long OriginalPosition(List<long> starts, long normalizedPosition, long originalLength)
    {
        for (var k = 0; k < starts.Count; k++)
        {
            if (starts[k] >= normalizedPosition)
            {
                return k;
            }
        }
        return originalLength;
    }
}
