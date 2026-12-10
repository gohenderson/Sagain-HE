// New in the port: reads the attribute-list declarations of a DTD, for the attribute types
// XmlValidatingReader doesn't report (net/sf/saxon/event/ReceivingContentHandler.java,
// Saxon-HE 13.1, has them from the SAX parser).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Xml;

namespace Saxon.Event;

/// <summary>
/// The attribute types declared by the <c>&lt;!ATTLIST …&gt;</c> declarations of a DTD's text.
/// </summary>
/// <remarks>
/// A SAX parser reports the declared type of every attribute. <see cref="XmlValidatingReader"/>
/// reports it only when the element is declared too (<c>&lt;!ELEMENT …&gt;</c>), so for an
/// attribute it gives no type for, <see cref="XmlReaderSender"/> looks here: the declarations
/// of the internal subset and of the external DTD, read as text. Declarations that use
/// parameter entities, or that come from parameter entities, aren't seen. As in XML, the first
/// declaration of an attribute is the one that counts.
/// </remarks>
internal sealed class DtdAttributeList
{
    private readonly Dictionary<(string Element, string Attribute), XmlTokenizedType> _types = [];

    /// <summary>Whether no attribute types were found.</summary>
    public bool IsEmpty => _types.Count == 0;

    /// <summary>The declared type of an attribute, if a declaration was found.</summary>
    /// <param name="element">The element's lexical name.</param>
    /// <param name="attribute">The attribute's lexical name.</param>
    /// <param name="type">The type.</param>
    /// <returns>Whether a declaration was found.</returns>
    public bool TryGetType(string element, string attribute, out XmlTokenizedType type) =>
        _types.TryGetValue((element, attribute), out type);

    /// <summary>Adds the attribute-list declarations in some DTD text.</summary>
    /// <param name="dtd">The text of an internal subset or external DTD.</param>
    public void Add(string dtd)
    {
        var i = 0;
        while (i < dtd.Length)
        {
            if (string.CompareOrdinal(dtd, i, "<!--", 0, 4) == 0)
            {
                i = Skip(dtd, i + 4, "-->");
            }
            else if (string.CompareOrdinal(dtd, i, "<?", 0, 2) == 0)
            {
                i = Skip(dtd, i + 2, "?>");
            }
            else if (string.CompareOrdinal(dtd, i, "<!ATTLIST", 0, 9) == 0)
            {
                i = AttList(dtd, i + 9);
            }
            else if (string.CompareOrdinal(dtd, i, "<!", 0, 2) == 0)
            {
                // another declaration: skip it, minding its quoted strings
                i += 2;
                while (i < dtd.Length && dtd[i] != '>')
                {
                    i = dtd[i] is '"' or '\'' ? Skip(dtd, i + 1, dtd[i].ToString()) : i + 1;
                }
                i++;
            }
            else
            {
                i++;
            }
        }
    }

    private static int Skip(string s, int from, string end)
    {
        var at = s.IndexOf(end, from, StringComparison.Ordinal);
        return at < 0 ? s.Length : at + end.Length;
    }

    // Reads one <!ATTLIST ...> after its keyword; returns where it ends. A declaration with a
    // parameter entity reference, or one that isn't well-formed, is passed over.
    private int AttList(string s, int i)
    {
        var found = new List<(string, XmlTokenizedType)>();
        var element = Name(s, ref i);
        while (element is not null)
        {
            SkipSpace(s, ref i);
            if (i >= s.Length || s[i] == '>')
            {
                foreach (var (name, type) in found)
                {
                    if (!_types.ContainsKey((element, name)))
                    {
                        _types[(element, name)] = type;
                    }
                }
                return i + 1;
            }
            var attribute = Name(s, ref i);
            var keyword = Name(s, ref i);
            XmlTokenizedType? attType;
            if (attribute is null)
            {
                break;
            }
            if (keyword is null)
            {
                // an enumeration
                SkipSpace(s, ref i);
                attType = Group(s, ref i) ? XmlTokenizedType.ENUMERATION : null;
            }
            else if (keyword == "NOTATION")
            {
                SkipSpace(s, ref i);
                attType = Group(s, ref i) ? XmlTokenizedType.NOTATION : null;
            }
            else
            {
                attType = keyword switch
                {
                    "CDATA" => XmlTokenizedType.CDATA,
                    "ID" => XmlTokenizedType.ID,
                    "IDREF" => XmlTokenizedType.IDREF,
                    "IDREFS" => XmlTokenizedType.IDREFS,
                    "ENTITY" => XmlTokenizedType.ENTITY,
                    "ENTITIES" => XmlTokenizedType.ENTITIES,
                    "NMTOKEN" => XmlTokenizedType.NMTOKEN,
                    "NMTOKENS" => XmlTokenizedType.NMTOKENS,
                    _ => null,
                };
            }
            if (attType is null || !Default(s, ref i))
            {
                break;
            }
            found.Add((attribute, attType.Value));
        }
        // not understood: skip to the end of the declaration
        while (i < s.Length && s[i] != '>')
        {
            i = s[i] is '"' or '\'' ? Skip(s, i + 1, s[i].ToString()) : i + 1;
        }
        return i + 1;
    }

    private static void SkipSpace(string s, ref int i)
    {
        while (i < s.Length && s[i] is ' ' or '\t' or '\r' or '\n')
        {
            i++;
        }
    }

    // A name, after optional space; null if there's none (such as a '%' or '(').
    private static string? Name(string s, ref int i)
    {
        SkipSpace(s, ref i);
        var start = i;
        while (i < s.Length && (XmlConvert.IsNCNameChar(s[i]) || s[i] == ':' || char.IsSurrogate(s[i])))
        {
            i++;
        }
        return i > start && s[start] != '%' ? s.Substring(start, i - start) : null;
    }

    // A parenthesised list of names or tokens.
    private static bool Group(string s, ref int i)
    {
        if (i >= s.Length || s[i] != '(')
        {
            return false;
        }
        var end = s.IndexOf(')', i);
        if (end < 0 || s.IndexOf('%', i, end - i) >= 0)
        {
            return false;
        }
        i = end + 1;
        return true;
    }

    // #REQUIRED, #IMPLIED, or an optional #FIXED and a quoted default value.
    private static bool Default(string s, ref int i)
    {
        SkipSpace(s, ref i);
        if (i < s.Length && s[i] == '#')
        {
            i++;
            var keyword = Name(s, ref i);
            if (keyword is "REQUIRED" or "IMPLIED")
            {
                return true;
            }
            if (keyword != "FIXED")
            {
                return false;
            }
            SkipSpace(s, ref i);
        }
        if (i >= s.Length || s[i] is not ('"' or '\''))
        {
            return false;
        }
        i = Skip(s, i + 1, s[i].ToString());
        return true;
    }
}
