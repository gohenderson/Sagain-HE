// Ported from net/sf/saxon/regex/UnicodeBlocks.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;
using System.Xml;
using Saxon.Z;

namespace Saxon.Regex;

/// <summary>
/// The Unicode blocks, for <c>\p{IsBasicLatin}</c> and the like, from Saxon's own
/// <c>unicodeBlocks.xml</c> (Unicode 15.1), embedded in the assembly and read with an
/// <see cref="XmlReader"/> (the Java builds a tree from it).
/// </summary>
/// <remarks>
/// The Java writes "Loading" and the block's name to <c>System.err</c> for every block the first
/// time a block is asked for; the port doesn't (SAXON-BUGS.md).
/// </remarks>
internal static class UnicodeBlocks
{
    private static readonly Lazy<Dictionary<string, IntSet>> Blocks = new(Build);

    /// <summary>The block with a name, matched without spaces and underscores, or null if there's none.</summary>
    public static IntSet? GetBlock(string name)
    {
        var blocks = Blocks.Value;
        if (blocks.TryGetValue(name, out var cc))
        {
            return cc;
        }
        return blocks.TryGetValue(NormalizeBlockName(name), out cc) ? cc : null;
    }

    private static string NormalizeBlockName(string name)
    {
        var fsb = new StringBuilder(name.Length);
        foreach (var c in name)
        {
            switch (c)
            {
                case ' ':
                case '\t':
                case '\r':
                case '\n':
                case '_':
                    // no action
                    break;
                default:
                    fsb.Append(c);
                    break;
            }
        }
        return fsb.ToString();
    }

    private static Dictionary<string, IntSet> Build()
    {
        var blocks = new Dictionary<string, IntSet>(250);
        using var input = typeof(UnicodeBlocks).Assembly.GetManifestResourceStream("Saxon.Data.unicodeBlocks.xml")
                          ?? throw new RESyntaxException("Unable to read unicodeBlocks.xml file");
        using var reader = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        string? blockName = null;
        IntSet? range = null;
        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "block")
            {
                blockName = NormalizeBlockName(reader.GetAttribute("name")!);
                range = null;
                if (reader.IsEmptyElement)
                {
                    blocks[blockName] = null!;
                }
            }
            else if (reader.NodeType == XmlNodeType.Element && blockName is not null)
            {
                var from = ParseHex(reader.GetAttribute("from")!);
                var to = ParseHex(reader.GetAttribute("to")!);
                IntSet cr = new IntBlockSet(from, to);
                if (range is null)
                {
                    range = cr;
                }
                else if (range is IntBlockSet)
                {
                    range = range.MutableCopy().Union(cr);
                }
                else
                {
                    range = range.Union(cr);
                }
            }
            else if (reader.NodeType == XmlNodeType.EndElement && reader.LocalName == "block")
            {
                blocks[blockName!] = range!;
                blockName = null;
            }
        }
        return blocks;
    }

    private static int ParseHex(string s) =>
        int.Parse(s.Substring(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
}
