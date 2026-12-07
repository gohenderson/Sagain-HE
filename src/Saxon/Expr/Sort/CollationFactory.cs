// Ported from net/sf/saxon/java/JavaCollationFactory.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using Saxon.Lib;
using Saxon.Trans;

namespace Saxon.Expr.Sort;

/// <summary>
/// Makes the collations named by Saxon's own collation URIs
/// (<c>http://saxon.sf.net/collation?lang=…;strength=…</c>), from a .NET culture's ordering.
/// </summary>
/// <remarks>
/// Java's <c>class</c> and <c>rules</c> parameters name a Java class and give
/// <c>java.text.RuleBasedCollator</c> rules; .NET has neither, so both are errors.
/// <c>decomposition</c> is checked but has no effect: .NET's orderings always normalize.
/// </remarks>
public static class CollationFactory
{
    /// <summary>A collation with the given properties.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="uri">The collation URI.</param>
    /// <param name="props">The URI's parameters.</param>
    /// <exception cref="XPathException">A parameter's value is wrong.</exception>
    public static IStringCollator MakeCollation(Configuration config, string uri, IReadOnlyDictionary<string, string> props)
    {
        if (props is null)
        {
            throw new ArgumentNullException(nameof(props));
        }
        string? Get(string key) => props.TryGetValue(key, out var v) ? v : null;

        var classAtt = Get("class");
        if (classAtt is not null)
        {
            throw new XPathException("Failed to load collation class " + classAtt +
                                     " (collation classes are not supported on .NET)");
        }
        if (Get("rules") is not null)
        {
            throw new XPathException("Invalid collation rules: collation rules are not supported on .NET");
        }

        // Start with the lang attribute
        var langAtt = Get("lang");
        var compareInfo = langAtt is null ? CultureInfo.InvariantCulture.CompareInfo : GetCompareInfo(langAtt);
        var strength = CollationStrength.Tertiary;

        // See if there is a strength attribute
        var strengthAtt = Get("strength");
        if (strengthAtt is not null)
        {
            strength = strengthAtt switch
            {
                "primary" => CollationStrength.Primary,
                "secondary" => CollationStrength.Secondary,
                "tertiary" => CollationStrength.Tertiary,
                "identical" => CollationStrength.Identical,
                _ => throw new XPathException("strength must be primary, secondary, tertiary, or identical"),
            };
        }

        // Look for the properties ignore-case, ignore-modifiers, ignore-width
        var ignore = Get("ignore-width");
        if (ignore is not null)
        {
            if (ignore == "yes" && strengthAtt is null)
            {
                strength = CollationStrength.Tertiary;
            }
            else if (ignore != "no")
            {
                throw new XPathException("ignore-width must be yes or no");
            }
        }

        ignore = Get("ignore-case");
        if (ignore is not null && strengthAtt is null)
        {
            switch (ignore)
            {
                case "yes":
                    strength = CollationStrength.Secondary;
                    break;
                case "no":
                    break;
                default:
                    throw new XPathException("ignore-case must be yes or no");
            }
        }

        ignore = Get("ignore-modifiers");
        if (ignore is not null)
        {
            if (ignore == "yes" && strengthAtt is null)
            {
                strength = CollationStrength.Primary;
            }
            else if (ignore != "no")
            {
                throw new XPathException("ignore-modifiers must be yes or no");
            }
        }

        // The ignore-symbols property is ignored

        var decompositionAtt = Get("decomposition");
        if (decompositionAtt is not null && decompositionAtt is not ("none" or "standard" or "full"))
        {
            throw new XPathException("decomposition must be none, standard, or full");
        }

        // See if there is a case-order property
        var caseOrder = Get("case-order");
        IStringCollator stringCollator;
        if (caseOrder is not null && caseOrder != "#default")
        {
            // force base collator to ignore case differences
            stringCollator = CaseFirstCollator.MakeCaseOrderedCollator(
                uri, new CompareInfoCollator(uri, compareInfo, CollationStrength.Secondary), caseOrder);
        }
        else
        {
            stringCollator = new CompareInfoCollator(uri, compareInfo, strength);
        }

        // See if there is an alphanumeric property
        var alphanumeric = Get("alphanumeric");
        if (alphanumeric is not null && alphanumeric != "no")
        {
            stringCollator = alphanumeric switch
            {
                "yes" => new AlphanumericCollator(stringCollator),
                "codepoint" => new AlphanumericCollator(CodepointCollator.Instance),
                _ => throw new XPathException("alphanumeric must be yes, no, or codepoint"),
            };
        }
        _ = config;
        return stringCollator;
    }

    /// <summary>
    /// The ordering for a language code such as <c>en</c> or <c>de-AT</c>: the culture's, or the
    /// invariant culture's if .NET doesn't know it (as Java falls back to the root locale).
    /// </summary>
    /// <param name="lang">The language code.</param>
    public static CompareInfo GetCompareInfo(string lang)
    {
        if (string.IsNullOrEmpty(lang))
        {
            return CultureInfo.InvariantCulture.CompareInfo;
        }
        try
        {
            return CultureInfo.GetCultureInfo(lang).CompareInfo;
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.InvariantCulture.CompareInfo;
        }
    }
}
