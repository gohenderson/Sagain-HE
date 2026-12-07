// Ported from net/sf/saxon/expr/sort/UcaCollatorUsingJava.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using Saxon.Functions;
using Saxon.Lib;
using Saxon.Str;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Expr.Sort;

/// <summary>
/// The collations of the XPath 3.1 Unicode Collation Algorithm URIs
/// (<c>http://www.w3.org/2013/collation/UCA?lang=…;strength=…</c>), from a .NET culture's
/// ordering in place of Java's <c>java.text.RuleBasedCollator</c>. Only <c>fallback</c>,
/// <c>lang</c>, <c>strength</c> and (through <see cref="CollationFactory"/>'s caller)
/// <c>numeric</c> have an effect, as in the Java; the other parameters are accepted and ignored.
/// </summary>
public sealed class UcaCollator : ISubstringMatcher
{
    private static readonly HashSet<string> Keys = new(StringComparer.Ordinal)
    {
        "fallback", "lang", "version", "strength", "alternate", "backwards", "normalization",
        "maxVariable", "caseLevel", "caseFirst", "numeric", "reorder",
    };

    private readonly CompareInfoCollator _collator;

    /// <summary>The collation for a UCA collation URI.</summary>
    /// <param name="uri">The URI.</param>
    /// <exception cref="XPathException">The URI's parameters are wrong (FOCH0002).</exception>
    public UcaCollator(string uri)
    {
        CollationUri = uri ?? throw new ArgumentNullException(nameof(uri));
        Properties = ParseProps(uri);
        _collator = MakeCollator();
    }

    /// <inheritdoc/>
    public string CollationUri { get; }

    /// <summary>The URI's parameters.</summary>
    public IReadOnlyDictionary<string, string> Properties { get; }

    /// <summary>The strength.</summary>
    public CollationStrength Strength => _collator.Strength;

    private XPathException Error(string field, string allowed) =>
        Error("value of " + field + " must be " + allowed);

    private XPathException Error(string message) =>
        new("Error in UCA Collation URI " + CollationUri + ": " + message, "FOCH0002");

    private CompareInfoCollator MakeCollator()
    {
        var props = Properties;
        string? Get(string key) => props.TryGetValue(key, out var v) ? v : null;
        var fallback = Get("fallback");
        if (fallback is not null)
        {
            switch (fallback)
            {
                case "yes":
                    break;
                case "no":
                    throw Error("fallback=no is not supported in Saxon-HE");
                default:
                    throw Error("fallback", "yes|no");
            }
        }

        var compareInfo = CultureInfo.InvariantCulture.CompareInfo;
        var lang = Get("lang");
        if (!string.IsNullOrEmpty(lang))
        {
            if (StringConverter.StringToLanguage.Instance.Validate(StringView.Of(lang!).Tidy()) is not null)
            {
                throw Error("lang", "a valid language code");
            }
            compareInfo = CollationFactory.GetCompareInfo(lang!);
        }

        var strength = Get("strength") switch
        {
            "primary" or "1" => CollationStrength.Primary,
            "secondary" or "2" => CollationStrength.Secondary,
            "quaternary" or "4" or "identical" or "5" => CollationStrength.Identical, // nearest supported
            _ => CollationStrength.Tertiary,
        };
        // normalization=yes|no has no effect: .NET's orderings always normalize.
        return new CompareInfoCollator(CollationUri, compareInfo, strength);
    }

    private Dictionary<string, string> ParseProps(string uri)
    {
        string? rawQuery;
        try
        {
            rawQuery = new JavaUri(uri).Query;
        }
        catch (FormatException e)
        {
            throw new XPathException(e);
        }
        var unknownKeys = new List<string>();
        var props = new Dictionary<string, string>(StringComparer.Ordinal);
        var query = rawQuery is null ? null : AnyUriValue.Decode(rawQuery);
        if (!string.IsNullOrEmpty(query))
        {
            foreach (var s in JavaSplit(query!, ';'))
            {
                var tokens = JavaSplit(s, '=');
                var key = tokens.Count > 0 ? tokens[0] : "";
                if (!Keys.Contains(key))
                {
                    unknownKeys.Add(key);
                }
                props[key] = tokens.Count >= 2 ? tokens[1] : "";
            }
        }
        if (props.TryGetValue("fallback", out var fallback) && fallback == "no" && unknownKeys.Count > 0)
        {
            var message = new System.Text.StringBuilder(unknownKeys.Count > 1 ? "unknown parameters:" : "unknown parameter:");
            foreach (var u in unknownKeys)
            {
                message.Append(u).Append(' ');
            }
            throw Error(message.ToString());
        }
        return props;
    }

    /// <summary>Java's <c>String.split</c> on one character: trailing empty strings are dropped.</summary>
    internal static List<string> JavaSplit(string s, char separator)
    {
        var parts = new List<string>(s.Split(separator));
        if (s.Length == 0)
        {
            return parts;
        }
        while (parts.Count > 0 && parts[parts.Count - 1].Length == 0)
        {
            parts.RemoveAt(parts.Count - 1);
        }
        return parts;
    }

    /// <inheritdoc/>
    public bool ComparesEqual(UnicodeString s1, UnicodeString s2) => _collator.ComparesEqual(s1, s2);

    /// <inheritdoc/>
    public int CompareStrings(UnicodeString o1, UnicodeString o2) => _collator.CompareStrings(o1, o2);

    /// <inheritdoc/>
    public bool IsEqualToEmpty(UnicodeString s1) => _collator.IsEqualToEmpty(s1);

    /// <inheritdoc/>
    public IAtomicMatchKey GetCollationKey(UnicodeString s) => _collator.GetCollationKey(s);

    /// <inheritdoc/>
    public bool Contains(UnicodeString s1, UnicodeString s2) => _collator.Contains(s1, s2);

    /// <inheritdoc/>
    public bool EndsWith(UnicodeString s1, UnicodeString s2) => _collator.EndsWith(s1, s2);

    /// <inheritdoc/>
    public bool StartsWith(UnicodeString s1, UnicodeString s2) => _collator.StartsWith(s1, s2);

    /// <inheritdoc/>
    public UnicodeString SubstringAfter(UnicodeString s1, UnicodeString s2) => _collator.SubstringAfter(s1, s2);

    /// <inheritdoc/>
    public UnicodeString SubstringBefore(UnicodeString s1, UnicodeString s2) => _collator.SubstringBefore(s1, s2);
}
