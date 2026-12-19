// Ported from net/sf/saxon/om/NameChecker.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Serialize.CharCode;
using Sagain.Str;
using Sagain.Trans;

namespace Sagain.Om;

/// <summary>
/// Validates and analyses XML names. XML 1.0 fifth edition and XML 1.1 have the same rules
/// for names, so there is one set of checks, and they don't check for valid XML characters.
/// </summary>
internal static class NameChecker
{
    /// <summary>Whether a sequence of code points is a valid lexical QName.</summary>
    public static bool IsQName(IEnumerable<int> codePoints)
    {
        if (codePoints is null)
        {
            throw new ArgumentNullException(nameof(codePoints));
        }
        var atStart = true;
        var foundColon = false;
        foreach (var ch in codePoints)
        {
            if (ch == ':')
            {
                if (atStart || foundColon)
                {
                    return false;
                }
                atStart = true;
                foundColon = true;
            }
            else if (atStart)
            {
                if (!IsNCNameStartChar(ch))
                {
                    return false;
                }
                atStart = false;
            }
            else if (!IsNCNameChar(ch))
            {
                return false;
            }
        }
        return !atStart;
    }

    /// <summary>The prefix of a lexical QName, or "" if it has none. The name isn't checked.</summary>
    public static string GetPrefix(string qname)
    {
        if (qname is null)
        {
            throw new ArgumentNullException(nameof(qname));
        }
        var colon = qname.IndexOf(':');
        return colon < 0 ? string.Empty : qname.Substring(0, colon);
    }

    /// <summary>
    /// The prefix and local part of a lexical QName, as a two-element array; the prefix is ""
    /// if there is none. The prefix isn't checked.
    /// </summary>
    /// <exception cref="QNameException">The name isn't a valid QName.</exception>
    public static string[] GetQNameParts(string qname)
    {
        if (qname is null)
        {
            throw new ArgumentNullException(nameof(qname));
        }
        var parts = new string[2];
        var len = qname.Length;
        var colon = qname.IndexOf(':');
        if (colon < 0)
        {
            parts[0] = string.Empty;
            parts[1] = qname;
            if (!IsValidNCName(StringTool.CodePoints(qname)))
            {
                throw new QNameException("Invalid QName " + Err.Wrap(qname));
            }
        }
        else
        {
            if (colon == 0)
            {
                throw new QNameException("QName cannot start with colon: " + Err.Wrap(qname));
            }
            if (colon == len - 1)
            {
                throw new QNameException("QName cannot end with colon: " + Err.Wrap(qname));
            }
            parts[0] = qname.Substring(0, colon);
            parts[1] = qname.Substring(colon + 1);
            if (!IsValidNCName(parts[1]))
            {
                if (!IsValidNCName(parts[0]))
                {
                    throw new QNameException("Both the prefix " + Err.Wrap(parts[0])
                        + " and the local part " + Err.Wrap(parts[1]) + " are invalid");
                }
                throw new QNameException("Invalid QName local part " + Err.Wrap(parts[1]));
            }
        }
        return parts;
    }

    /// <summary>
    /// The prefix and local part of a lexical QName, as <see cref="GetQNameParts"/>, checking
    /// the prefix too.
    /// </summary>
    /// <exception cref="XPathException">The name isn't a valid QName (FORG0001).</exception>
    public static string[] CheckQNameParts(string qname)
    {
        try
        {
            var parts = GetQNameParts(qname);
            if (parts[0].Length > 0 && !IsValidNCName(parts[0]))
            {
                throw new XPathException("Invalid QName prefix " + Err.Wrap(parts[0]));
            }
            return parts;
        }
        catch (QNameException e)
        {
            throw new XPathException(e.Message, "FORG0001");
        }
    }

    /// <summary>Whether a sequence of code points is a valid NCName.</summary>
    public static bool IsValidNCName(IEnumerable<int> codePoints)
    {
        if (codePoints is null)
        {
            throw new ArgumentNullException(nameof(codePoints));
        }
        var first = true;
        foreach (var ch in codePoints)
        {
            if (first)
            {
                if (!IsNCNameStartChar(ch))
                {
                    return false;
                }
                first = false;
            }
            else if (!IsNCNameChar(ch))
            {
                return false;
            }
        }
        return !first;
    }

    /// <summary>Whether a string is a valid NCName.</summary>
    public static bool IsValidNCName(string str) => IsValidNCName(StringTool.CodePoints(str));

    /// <summary>Whether a string is a valid NCName.</summary>
    public static bool IsValidNCName(UnicodeString str)
    {
        if (str is null)
        {
            throw new ArgumentNullException(nameof(str));
        }
        return IsValidNCName(str.CodePoints());
    }

    /// <summary>Whether a string is a valid NMTOKEN.</summary>
    public static bool IsValidNmtoken(UnicodeString input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        var empty = true;
        foreach (var ch in input.CodePoints())
        {
            empty = false;
            if (ch != ':' && !IsNCNameChar(ch))
            {
                return false;
            }
        }
        return !empty;
    }

    /// <summary>Whether a character can appear in an NCName (XML 1.1 rules).</summary>
    public static bool IsNCNameChar(int ch) => XmlCharacterData.IsNCName11(ch);

    /// <summary>Whether a character can start an NCName (XML 1.1 rules).</summary>
    public static bool IsNCNameStartChar(int ch) => XmlCharacterData.IsNCNameStart11(ch);
}
