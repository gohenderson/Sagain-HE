// Ported from net/sf/saxon/regex/REFlags.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Regex;

/// <summary>
/// The flags of a regular expression, and the language whose rules apply to it (XSD 1.0 or
/// 1.1, XPath 2.0, 3.0, 3.1 or 4.0).
/// </summary>
public class REFlags
{
    /// <summary>
    /// Reads a flags string (such as <c>"im"</c>, with Saxon's own flags after a semicolon) for
    /// a language such as <c>"XP31"</c>, <c>"XSD10"</c> or <c>"XP31/XSD11"</c>.
    /// </summary>
    /// <exception cref="RESyntaxException">A flag isn't recognized or isn't allowed.</exception>
    public REFlags(string flags, string language)
    {
        if (flags is null)
        {
            throw new ArgumentNullException(nameof(flags));
        }
        if (language is null)
        {
            throw new ArgumentNullException(nameof(language));
        }
        if (language == "XSD10")
        {
            // no action
        }
        else if (language.Contains("XSD11"))
        {
            IsAllowUnknownBlockNames = !language.Contains("XP");
            IsAllowsXsd11Syntax = true;
        }
        if (language.Contains("XP20"))
        {
            IsAllowsXPath20Extensions = true;
        }
        else if (language.Contains("XP30") || language.Contains("XP31"))
        {
            IsAllowsXPath20Extensions = true;
            IsAllowsXPath30Extensions = true;
        }
        else if (language.Contains("XP40"))
        {
            IsAllowsXPath20Extensions = true;
            IsAllowsXPath30Extensions = true;
            IsAllowsXPath40Extensions = true;
        }
        var semi = flags.IndexOf(';');
        var endStd = semi >= 0 ? semi : flags.Length;
        for (var i = 0; i < endStd; i++)
        {
            var c = flags[i];
            switch (c)
            {
                case 'i':
                    IsCaseIndependent = true;
                    break;
                case 'm':
                    IsMultiLine = true;
                    break;
                case 's':
                    IsSingleLine = true;
                    break;
                case 'q':
                    IsLiteral = true;
                    if (!IsAllowsXPath30Extensions)
                    {
                        throw new RESyntaxException("'q' flag requires XPath 3.0 to be enabled");
                    }
                    break;
                case 'x':
                    IsAllowWhitespace = true;
                    break;
                case 'c':
                    if (!IsAllowsXPath40Extensions)
                    {
                        throw new RESyntaxException("'c' flag requires XPath 4.0 to be enabled");
                    }
                    IsAllowComments = true;
                    break;
                default:
                    throw new RESyntaxException("Unrecognized flag '" + c + "'");
            }
        }
        if (IsLiteral)
        {
            // 'q' flag means that 'm', 's', 'x' and 'c' are ignored
            IsAllowWhitespace = false;
            IsAllowComments = false;
            IsMultiLine = false;
            IsSingleLine = false;
        }
        for (var i = semi + 1; i < flags.Length; i++)
        {
            switch (flags[i])
            {
                case 'g':
                    IsDebug = true;
                    break;
                case 'k':
                    IsAllowUnknownBlockNames = true;
                    break;
                case 'K':
                    IsAllowUnknownBlockNames = false;
                    break;
            }
        }
    }

    /// <summary>The <c>i</c> flag: match case-blind.</summary>
    public bool IsCaseIndependent { get; }

    /// <summary>The <c>m</c> flag: <c>^</c> and <c>$</c> match at line ends.</summary>
    public bool IsMultiLine { get; }

    /// <summary>The <c>s</c> flag: <c>.</c> matches a newline too.</summary>
    public bool IsSingleLine { get; }

    /// <summary>The <c>x</c> flag: whitespace outside square brackets is ignored.</summary>
    public bool IsAllowWhitespace { get; }

    /// <summary>The <c>c</c> flag (XPath 4.0): comments between <c>#</c>s are ignored.</summary>
    public bool IsAllowComments { get; }

    /// <summary>The <c>q</c> flag: the regular expression is a literal string.</summary>
    public bool IsLiteral { get; }

    /// <summary>Whether XPath 2.0's extensions to XSD regular expressions are allowed.</summary>
    public bool IsAllowsXPath20Extensions { get; }

    /// <summary>Whether XPath 3.0's extensions are allowed (non-capturing groups, the <c>q</c> flag).</summary>
    public bool IsAllowsXPath30Extensions { get; }

    /// <summary>Whether XPath 4.0's extensions are allowed (lookaround, <c>\b</c>, the <c>c</c> flag).</summary>
    public bool IsAllowsXPath40Extensions { get; }

    /// <summary>Whether XSD 1.1's syntax is allowed (hyphens in character classes).</summary>
    public bool IsAllowsXsd11Syntax { get; }

    /// <summary>Saxon's <c>;g</c> flag: debug.</summary>
    public bool IsDebug { get; set; }

    /// <summary>Saxon's <c>;k</c> flag: an unknown block name in <c>\p{IsX}</c> matches every character, with a warning.</summary>
    public bool IsAllowUnknownBlockNames { get; set; }
}
