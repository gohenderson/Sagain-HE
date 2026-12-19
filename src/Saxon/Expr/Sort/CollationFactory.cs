// Ported from net/sf/saxon/java/JavaCollationFactory.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.JavaText;
using Sagain.Lib;
using Sagain.Trans;

namespace Sagain.Expr.Sort;

/// <summary>
/// Makes the collations of Saxon's own collation URIs
/// (<c>http://saxon.sf.net/collation?lang=…;strength=…</c>) from <see cref="RuleBasedCollator"/>,
/// which stands for Java's <c>java.text.RuleBasedCollator</c>.
/// </summary>
/// <remarks>
/// Java's <c>class</c> parameter names a Java class to load, which .NET can't, so it's an error.
/// </remarks>
internal static class CollationFactory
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
        RuleBasedCollator collator;
        var rulesAtt = Get("rules");
        if (rulesAtt is not null)
        {
            try
            {
                collator = new RuleBasedCollator(rulesAtt);
            }
            catch (CollationRuleException e)
            {
                throw new XPathException("Invalid collation rules: " + e.Message);
            }
        }
        else
        {
            // Start with the lang attribute
            var langAtt = Get("lang");

            // With no lang, Java's Collator.getInstance(): the JVM's default locale, which is
            // taken to be one with no rules of its own, such as en-US (ARCHITECTURE.md).
            collator = langAtt is null ? CollatorProvider.GetInstance("", "") : GetCollator(langAtt);
        }

        // See if there is a strength attribute
        var strengthAtt = Get("strength");
        if (strengthAtt is not null)
        {
            collator.Strength = strengthAtt switch
            {
                "primary" => Collator.Primary,
                "secondary" => Collator.Secondary,
                "tertiary" => Collator.Tertiary,
                "identical" => Collator.Identical,
                _ => throw new XPathException("strength must be primary, secondary, tertiary, or identical"),
            };
        }

        // Look for the properties ignore-case, ignore-modifiers, ignore-width
        var ignore = Get("ignore-width");
        if (ignore is not null)
        {
            if (ignore == "yes" && strengthAtt is null)
            {
                collator.Strength = Collator.Tertiary;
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
                    collator.Strength = Collator.Secondary;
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
                collator.Strength = Collator.Primary;
            }
            else if (ignore != "no")
            {
                throw new XPathException("ignore-modifiers must be yes or no");
            }
        }

        // The ignore-symbols property is ignored

        var decompositionAtt = Get("decomposition");
        if (decompositionAtt is not null)
        {
            collator.Decomposition = decompositionAtt switch
            {
                "none" => Collator.NoDecomposition,
                "standard" => Collator.CanonicalDecomposition,
                "full" => Collator.FullDecomposition,
                _ => throw new XPathException("decomposition must be none, standard, or full"),
            };
        }

        IStringCollator stringCollator = new SimpleCollation(uri, collator);

        // See if there is a case-order property
        var caseOrder = Get("case-order");
        if (caseOrder is not null && caseOrder != "#default")
        {
            // force base collator to ignore case differences
            collator.Strength = Collator.Secondary;
            stringCollator = CaseFirstCollator.MakeCaseOrderedCollator(uri, stringCollator, caseOrder);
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
    /// The collator for a language code such as <c>en</c> or <c>de-AT</c>: Java's
    /// <c>Collator.getInstance(new Locale(language, country))</c>, where the country is
    /// everything after the first hyphen.
    /// </summary>
    /// <param name="lang">The language code.</param>
    private static RuleBasedCollator GetCollator(string lang)
    {
        var hyphen = lang.IndexOf('-');
        return hyphen < 1
            ? CollatorProvider.GetInstance(lang, "")
            : CollatorProvider.GetInstance(lang.Substring(0, hyphen), lang.Substring(hyphen + 1));
    }
}
