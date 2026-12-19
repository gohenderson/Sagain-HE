// Ported from net/sf/saxon/expr/sort/UcaCollatorUsingJava.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Functions;
using Sagain.JavaText;
using Sagain.Lib;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>
/// The collations of the XPath 3.1 Unicode Collation Algorithm URIs
/// (<c>http://www.w3.org/2013/collation/UCA?lang=…;strength=…</c>): as in Saxon-HE on Java, an
/// approximation to the UCA from <see cref="RuleBasedCollator"/>, which stands for Java's
/// <c>java.text.RuleBasedCollator</c>. Only <c>fallback</c>, <c>lang</c>, <c>strength</c>,
/// <c>normalization</c> and (through <c>StandardCollationUriResolver</c>) <c>numeric</c> have an
/// effect, as in the Java; the other parameters are accepted and ignored.
/// </summary>
internal sealed class UcaCollator : ISubstringMatcher
{
    private static readonly HashSet<string> Keys = new(StringComparer.Ordinal)
    {
        "fallback", "lang", "version", "strength", "alternate", "backwards", "normalization",
        "maxVariable", "caseLevel", "caseFirst", "numeric", "reorder",
    };

    private readonly CollationElementMatcher _matcher;
    private RuleBasedCollator _uca;

    /// <summary>The collation for a UCA collation URI.</summary>
    /// <param name="uri">The URI.</param>
    /// <exception cref="XPathException">The URI's parameters are wrong (FOCH0002).</exception>
    public UcaCollator(string uri)
    {
        CollationUri = uri ?? throw new ArgumentNullException(nameof(uri));

        // Java's Collator.getInstance(): the JVM's default locale, which is taken to be one
        // with no rules of its own, such as en-US (ARCHITECTURE.md).
        _uca = CollatorProvider.GetInstance("", "");
        Properties = ParseProps(uri);
        SetProps();
        _matcher = new CollationElementMatcher(false, (e0, e1) => CompareElements(e0, e1) == 0);
    }

    /// <inheritdoc/>
    public string CollationUri { get; }

    /// <summary>The URI's parameters.</summary>
    public IReadOnlyDictionary<string, string> Properties { get; }

    /// <summary>The underlying collator.</summary>
    public RuleBasedCollator RuleBasedCollator => _uca;

    /// <summary>The strength: one of <see cref="Collator"/>'s.</summary>
    public int Strength => _uca.Strength;

    private XPathException Error(string field, string allowed) =>
        Error("value of " + field + " must be " + allowed);

    private XPathException Error(string message) =>
        new("Error in UCA Collation URI " + CollationUri + ": " + message, "FOCH0002");

    private void SetProps()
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

        var lang = Get("lang");
        if (!string.IsNullOrEmpty(lang))
        {
            if (StringConverter.StringToLanguage.Instance.Validate(StringView.Of(lang!).Tidy()) is not null)
            {
                throw Error("lang", "a valid language code");
            }

            // new Locale(language, country, variant): the variant doesn't change the rules.
            var parts = JavaSplit(lang!, '-');
            _uca = CollatorProvider.GetInstance(parts[0], parts.Count > 1 ? parts[1] : "");
        }

        switch (Get("strength"))
        {
            case "primary":
            case "1":
                _uca.Strength = Collator.Primary;
                break;
            case "secondary":
            case "2":
                _uca.Strength = Collator.Secondary;
                break;
            case "tertiary":
            case "3":
                _uca.Strength = Collator.Tertiary;
                break;
            case "quaternary":
            case "4": // fallback to nearest supported option
            case "identical":
            case "5":
                _uca.Strength = Collator.Identical;
                break;
            default:
                break;
        }

        switch (Get("normalization"))
        {
            case "yes":
                _uca.Decomposition = Collator.CanonicalDecomposition;
                break;
            case "no":
                _uca.Decomposition = Collator.NoDecomposition;
                break;
            default:
                break;
        }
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
    public bool ComparesEqual(UnicodeString s1, UnicodeString s2) =>
        _uca.Compare(s1.ToString(), s2.ToString()) == 0;

    /// <inheritdoc/>
    public int CompareStrings(UnicodeString o1, UnicodeString o2) => _uca.Compare(o1.ToString(), o2.ToString());

    /// <inheritdoc/>
    public bool IsEqualToEmpty(UnicodeString s1) => ComparesEqual(s1, EmptyUnicodeString.Instance);

    /// <inheritdoc/>
    public IAtomicMatchKey GetCollationKey(UnicodeString s) =>
        new CollationMatchKey(_uca.GetCollationKey(s.ToString()));

    /// <inheritdoc/>
    public bool Contains(UnicodeString s1, UnicodeString s2)
    {
        var iter1 = _uca.GetCollationElementIterator(s1.ToString());
        var iter2 = _uca.GetCollationElementIterator(s2.ToString());
        return _matcher.Contains(iter1, iter2, null, false);
    }

    /// <inheritdoc/>
    public bool EndsWith(UnicodeString s1, UnicodeString s2)
    {
        var iter1 = _uca.GetCollationElementIterator(s1.ToString());
        var iter2 = _uca.GetCollationElementIterator(s2.ToString());
        return _matcher.Contains(iter1, iter2, null, true);
    }

    /// <inheritdoc/>
    public bool StartsWith(UnicodeString s1, UnicodeString s2)
    {
        var iter1 = _uca.GetCollationElementIterator(s1.ToString());
        var iter2 = _uca.GetCollationElementIterator(s2.ToString());
        return _matcher.StartsWith(iter1, iter2);
    }

    /// <inheritdoc/>
    public UnicodeString SubstringAfter(UnicodeString s1, UnicodeString s2)
    {
        var g1 = s1.ToString();
        var iter1 = _uca.GetCollationElementIterator(g1);
        var iter2 = _uca.GetCollationElementIterator(s2.ToString());
        var ia = new int[2];
        return _matcher.Contains(iter1, iter2, ia, false)
            ? s1.Substring(RuleBasedSubstringMatcher.CodePointOffset(g1, ia[1]))
            : EmptyUnicodeString.Instance;
    }

    /// <inheritdoc/>
    public UnicodeString SubstringBefore(UnicodeString s1, UnicodeString s2)
    {
        var g1 = s1.ToString();
        var iter1 = _uca.GetCollationElementIterator(g1);
        var iter2 = _uca.GetCollationElementIterator(s2.ToString());
        var ib = new int[2];
        return _matcher.Contains(iter1, iter2, ib, false)
            ? s1.Prefix(RuleBasedSubstringMatcher.CodePointOffset(g1, ib[0]))
            : EmptyUnicodeString.Instance;
    }

    // Java's Strength objects: two collation elements compared at the collation's strength.
    private int CompareElements(int ce1, int ce2)
    {
        var strength = _uca.Strength;
        if (strength is not (Collator.Primary or Collator.Secondary or Collator.Tertiary))
        {
            return ce1.CompareTo(ce2);
        }
        var c = CollationElementIterator.PrimaryOrder(ce1).CompareTo(CollationElementIterator.PrimaryOrder(ce2));
        if (c == 0 && strength >= Collator.Secondary)
        {
            c = CollationElementIterator.SecondaryOrder(ce1).CompareTo(CollationElementIterator.SecondaryOrder(ce2));
            if (c == 0 && strength >= Collator.Tertiary)
            {
                c = CollationElementIterator.TertiaryOrder(ce1).CompareTo(CollationElementIterator.TertiaryOrder(ce2));
            }
        }
        return c;
    }
}
