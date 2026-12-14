// Ported from net/sf/saxon/expr/sort/RuleBasedSubstringMatcher.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;
using Saxon.Lib;
using Saxon.Str;

namespace Saxon.Expr.Sort;

/// <summary>How much of a difference between strings a <see cref="CompareInfoCollator"/> sees
/// (Java's <c>Collator</c> strengths).</summary>
internal enum CollationStrength
{
    /// <summary>Base letters only: case and accents are ignored.</summary>
    Primary,

    /// <summary>Base letters and accents: case is ignored.</summary>
    Secondary,

    /// <summary>Base letters, accents and case (the default).</summary>
    Tertiary,

    /// <summary>All differences: strings equal at tertiary strength are ordered by code point.</summary>
    Identical,
}

/// <summary>
/// A collation, with substring matching, from a .NET <see cref="CompareInfo"/> at a given
/// strength. It stands for Java's <c>SimpleCollation</c> over a <c>java.text.RuleBasedCollator</c>
/// and its <c>RuleBasedSubstringMatcher</c>: .NET has no rule-based collator, so the culture's
/// own ordering (ICU's on .NET 5 and later, Windows NLS on .NET Framework) is used, and
/// substrings are matched with <see cref="CompareInfo.IndexOf(string, string, CompareOptions)"/>
/// rather than by walking collation elements.
/// </summary>
internal sealed class CompareInfoCollator : ISubstringMatcher
{
    private readonly CompareInfo _compareInfo;
    private readonly CompareOptions _options;
    private readonly CompareOptions _matchOptions;

    /// <summary>A collation from a culture's ordering.</summary>
    /// <param name="uri">The collation URI.</param>
    /// <param name="compareInfo">The culture's ordering.</param>
    /// <param name="strength">The strength.</param>
    public CompareInfoCollator(string uri, CompareInfo compareInfo, CollationStrength strength)
    {
        CollationUri = uri ?? throw new ArgumentNullException(nameof(uri));
        _compareInfo = compareInfo ?? throw new ArgumentNullException(nameof(compareInfo));
        Strength = strength;
        _options = strength switch
        {
            CollationStrength.Primary => CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace |
                                         CompareOptions.IgnoreKanaType | CompareOptions.IgnoreWidth,
            CollationStrength.Secondary => CompareOptions.IgnoreCase | CompareOptions.IgnoreKanaType |
                                           CompareOptions.IgnoreWidth,
            _ => CompareOptions.None,
        };
        _matchOptions = strength == CollationStrength.Identical ? CompareOptions.Ordinal : _options;
    }

    /// <inheritdoc/>
    public string CollationUri { get; }

    /// <summary>The strength.</summary>
    public CollationStrength Strength { get; }

    /// <summary>The culture whose ordering is used.</summary>
    public string CultureName => _compareInfo.Name;

    /// <inheritdoc/>
    public int CompareStrings(UnicodeString o1, UnicodeString o2)
    {
        if (o1 is null)
        {
            throw new ArgumentNullException(nameof(o1));
        }
        if (o2 is null)
        {
            throw new ArgumentNullException(nameof(o2));
        }
        var c = _compareInfo.Compare(o1.ToString(), o2.ToString(), _options);
        if (c == 0 && Strength == CollationStrength.Identical)
        {
            return o1.CompareTo(o2);
        }
        return Math.Sign(c);
    }

    /// <inheritdoc/>
    public bool ComparesEqual(UnicodeString s1, UnicodeString s2) => CompareStrings(s1, s2) == 0;

    /// <inheritdoc/>
    public bool IsEqualToEmpty(UnicodeString s1) => ComparesEqual(s1, EmptyUnicodeString.Instance);

    /// <inheritdoc/>
    public IAtomicMatchKey GetCollationKey(UnicodeString s)
    {
        if (s is null)
        {
            throw new ArgumentNullException(nameof(s));
        }
        var str = s.ToString();
        var key = _compareInfo.GetSortKey(str, _options).KeyData;
        if (Strength == CollationStrength.Identical)
        {
            // Sort keys end with a terminator, so the UTF-8 bytes (which order as code points do)
            // break ties between strings that are otherwise equal.
            var utf8 = Encoding.UTF8.GetBytes(str);
            var both = new byte[key.Length + 1 + utf8.Length];
            key.CopyTo(both, 0);
            utf8.CopyTo(both, key.Length + 1);
            key = both;
        }
        return new CollationMatchKey(key);
    }

    /// <inheritdoc/>
    public bool Contains(UnicodeString s1, UnicodeString s2) =>
        Find(s1, s2, out _, out _);

    /// <inheritdoc/>
    public bool StartsWith(UnicodeString s1, UnicodeString s2)
    {
        if (s1 is null)
        {
            throw new ArgumentNullException(nameof(s1));
        }
        if (s2 is null)
        {
            throw new ArgumentNullException(nameof(s2));
        }
        return _compareInfo.IsPrefix(s1.ToString(), s2.ToString(), _matchOptions);
    }

    /// <inheritdoc/>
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
        return _compareInfo.IsSuffix(s1.ToString(), s2.ToString(), _matchOptions);
    }

    /// <inheritdoc/>
    public UnicodeString SubstringAfter(UnicodeString s1, UnicodeString s2)
    {
        if (!Find(s1, s2, out var start, out var length))
        {
            return EmptyUnicodeString.Instance;
        }
        var str = s1.ToString();
        return s1.Substring(CodePointOffset(str, start + length));
    }

    /// <inheritdoc/>
    public UnicodeString SubstringBefore(UnicodeString s1, UnicodeString s2)
    {
        if (!Find(s1, s2, out var start, out _))
        {
            return EmptyUnicodeString.Instance;
        }
        return s1.Prefix(CodePointOffset(s1.ToString(), start));
    }

    // The first match of s2 in s1: its start and length in UTF-16 code units.
    private bool Find(UnicodeString s1, UnicodeString s2, out int start, out int length)
    {
        if (s1 is null)
        {
            throw new ArgumentNullException(nameof(s1));
        }
        if (s2 is null)
        {
            throw new ArgumentNullException(nameof(s2));
        }
        var source = s1.ToString();
        var value = s2.ToString();
        length = 0;
        if (value.Length == 0)
        {
            start = 0;
            return true;
        }
#if NET5_0_OR_GREATER
        start = _compareInfo.IndexOf(source.AsSpan(), value.AsSpan(), _matchOptions, out length);
        return start >= 0;
#else
        start = _compareInfo.IndexOf(source, value, _matchOptions);
        if (start < 0)
        {
            return false;
        }
        // .NET Framework doesn't give the match's length: take the shortest that compares equal.
        for (var end = start + 1; end <= source.Length; end++)
        {
            if (_compareInfo.Compare(source.Substring(start, end - start), value, _matchOptions) == 0)
            {
                length = end - start;
                return true;
            }
        }
        length = source.Length - start;
        return true;
#endif
    }

    private static long CodePointOffset(string s, int utf16Offset)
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
