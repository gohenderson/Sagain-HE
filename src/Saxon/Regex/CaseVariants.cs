// Ported from net/sf/saxon/regex/CaseVariants.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Xml;
using Saxon.Z;

namespace Saxon.Regex;

/// <summary>
/// The case variants of each character, for case-blind matching (the <c>i</c> flag): for
/// example K's are k, K (Kelvin sign) and k.
/// </summary>
/// <remarks>
/// They come from Saxon's own <c>casevariants.xml</c> (from the Unicode database), embedded in
/// the assembly. The Java builds a tree from it and keeps the variants in Saxon's
/// <c>IntToIntHashMap</c> and <c>IntHashMap</c>; the port reads it with an
/// <see cref="XmlReader"/> into <see cref="Dictionary{TKey, TValue}"/>s.
/// </remarks>
internal static class CaseVariants
{
    private sealed class Tables
    {
        // One map for characters with a single case variant, another for characters with several
        public readonly Dictionary<int, int> MonoVariants = new(2500);
        public readonly Dictionary<int, int[]> PolyVariants = new(100);
    }

    private static readonly Lazy<Tables> Instance = new(Build);

    private static Tables Build()
    {
        var tables = new Tables();
        using var input = typeof(CaseVariants).Assembly.GetManifestResourceStream("Saxon.Data.casevariants.xml")
                          ?? throw new InvalidOperationException("Unable to read casevariants.xml file");
        using var reader = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        while (reader.Read())
        {
            if (reader.NodeType != XmlNodeType.Element || reader.LocalName != "c" || reader.NamespaceURI.Length != 0)
            {
                continue;
            }
            var code = reader.GetAttribute("n")!;
            var icode = int.Parse(code, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
            var variants = reader.GetAttribute("v")!;
            var vhex = variants.Split(',');
            var vint = new int[vhex.Length];
            for (var i = 0; i < vhex.Length; i++)
            {
                vint[i] = int.Parse(vhex[i], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
            }
            if (vhex.Length == 1)
            {
                tables.MonoVariants[icode] = vint[0];
            }
            else
            {
                tables.PolyVariants[icode] = vint;
            }
        }
        return tables;
    }

    /// <summary>The case variants of a character (not counting itself); empty if it has none.</summary>
    public static int[] GetCaseVariants(int code)
    {
        var variants = Instance.Value;
        if (variants.MonoVariants.TryGetValue(code, out var mono))
        {
            return [mono];
        }
        return variants.PolyVariants.TryGetValue(code, out var result) ? result : IntArraySet.EmptyIntArray;
    }

    /// <summary>
    /// The variants added to <c>[a-z]</c> and <c>[A-Z]</c> with the <c>i</c> flag: the Turkish
    /// dotted and dotless i, the Kelvin sign and the long s.
    /// </summary>
    public static readonly int[] RomanVariants = [0x0130, 0x0131, 0x212A, 0x017F];
}
