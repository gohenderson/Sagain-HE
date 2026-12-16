// New in the port: stands in for Java's own library, which Saxon-HE 13.1 relies on. Ported from
// OpenJDK 21: java.base/sun/util/locale/provider/CollatorProviderImpl.java.
// C# port by the Sagain-HE contributors.
//
// Copyright (c) 1999, 2013, Oracle and/or its affiliates. All rights reserved.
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
// (C) Copyright IBM Corp. 1996 - 2002 - All Rights Reserved
//
//   The original version of this source code and documentation is copyrighted
// and owned by Taligent, Inc., a wholly-owned subsidiary of IBM. These
// materials are provided under terms of a License Agreement between Taligent
// and Sun. This technology is protected by multiple US and International
// patents. This notice and attribution to Taligent may not be removed.
//   Taligent is a registered trademark of Taligent, Inc.
//
// The LICENSE file is LICENSE-OpenJDK.txt in this directory.

using System.Collections.Concurrent;
using System.Globalization;
using System.Text;

namespace Saxon.JavaText;

/// <summary>
/// Java's <c>Collator.getInstance(Locale)</c>: a collator from the JDK's rules for a locale
/// (<c>Data/collation-rules.txt</c>, written by <c>tools/reference/JavaTextData.java</c>).
/// </summary>
internal static class CollatorProvider
{
    private static readonly Lazy<Dictionary<string, string>> LocaleRules = new(Load);

    private static readonly ConcurrentDictionary<string, RBCollationTables> Cache = new(StringComparer.Ordinal);

    private static Dictionary<string, string> Load()
    {
        var rules = new Dictionary<string, string>(StringComparer.Ordinal);
        using var input = typeof(CollatorProvider).Assembly.GetManifestResourceStream("Saxon.Data.JavaText.collation-rules.txt")
                          ?? throw new InvalidOperationException("The collation rules are missing from the assembly");
        using var reader = new StreamReader(input, Encoding.UTF8);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }
            var tab = line.IndexOf('\t');
            rules[line.Substring(0, tab)] = Unescape(line, tab + 1);
        }
        return rules;
    }

    // Java's LocaleUtils.toLowerString and toUpperString: ASCII letters only.
    private static string AsciiCase(string s, bool upper)
    {
        var chars = s.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            var c = chars[i];
            if (upper ? c is >= 'a' and <= 'z' : c is >= 'A' and <= 'Z')
            {
                chars[i] = (char)(c ^ 0x20);
            }
        }
        return new string(chars);
    }

    private static string Unescape(string s, int from)
    {
        var sb = new StringBuilder(s.Length - from);
        for (var i = from; i < s.Length; i++)
        {
            if (s[i] == '\\')
            {
                sb.Append((char)int.Parse(s.Substring(i + 2, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture));
                i += 5;
            }
            else
            {
                sb.Append(s[i]);
            }
        }
        return sb.ToString();
    }

    /// <summary>
    /// The collator for a locale given as Java's <c>new Locale(language, country)</c> is: the
    /// rules of the language and country if the JDK has some, otherwise the language's,
    /// otherwise the root locale's alone. Its strength is tertiary and it doesn't decompose.
    /// </summary>
    /// <param name="language">The language code, in any case; empty for the root locale.</param>
    /// <param name="country">The country code, in any case, or empty.</param>
    public static RuleBasedCollator GetInstance(string language, string country)
    {
        var rules = LocaleRules.Value;

        // As java.util.Locale does: lower-case language, upper-case country, and the old
        // codes for Hebrew, Indonesian and Yiddish read as the new ones.
        language = AsciiCase(language, false) switch
        {
            "iw" => "he",
            "in" => "id",
            "ji" => "yi",
            var l => l,
        };
        country = AsciiCase(country, true);
        string key;
        if (country.Length != 0 && rules.ContainsKey(language + "_" + country))
        {
            key = language + "_" + country;
        }
        else if (rules.ContainsKey(language))
        {
            key = language;
        }
        else
        {
            key = "";
        }
        var tables = Cache.GetOrAdd(key, static k =>
        {
            var all = LocaleRules.Value;
            var root = all[""];
            try
            {
                return new RBCollationTables(k.Length == 0 ? root : root + all[k]);
            }
            catch (CollationRuleException)
            {
                return new RBCollationTables(root);
            }
        });
#if NET
        return new RuleBasedCollator(tables, Collator.NoDecomposition) { DataEngine = DataEngineFor(tables.Rules) };
#else
        return new RuleBasedCollator(tables, Collator.NoDecomposition);
#endif
    }
#if NET

    // Spike (spike/data-driven-collation): with SAGAIN_DATA_COLLATION naming a folder of exported
    // tables, comparisons and keys come from the table-driven engine instead of the port.
    private static readonly string? DataDir = Environment.GetEnvironmentVariable("SAGAIN_DATA_COLLATION");
    private static readonly ConcurrentDictionary<string, DataCollation.Engine?> DataEngines = new(StringComparer.Ordinal);

    private static DataCollation.Engine? DataEngineFor(string rules)
    {
        if (DataDir is null)
        {
            return null;
        }
        return DataEngines.GetOrAdd(rules, static r =>
        {
            if (!DataCollation.Normalizer.Loaded)
            {
                DataCollation.Normalizer.Load(Path.Combine(DataDir!, "..", "unicode", "ucd-norm.txt"));
            }
            var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.Unicode.GetBytes(r))).ToLowerInvariant();
            foreach (var line in File.ReadLines(Path.Combine(DataDir!, "jdk-rules.tsv")))
            {
                var tab = line.IndexOf('\t');
                if (line.Substring(0, tab) == hash)
                {
                    return new DataCollation.Engine(DataCollation.Table.Load(Path.Combine(DataDir!, "jdk-" + line.Substring(tab + 1) + ".txt")));
                }
            }
            throw new InvalidOperationException("No exported table for these rules: " + hash);
        });
    }
#endif
}
