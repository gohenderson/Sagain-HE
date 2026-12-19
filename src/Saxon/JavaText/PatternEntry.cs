// New in the port: stands in for Java's own library, which Saxon-HE 13.1 relies on. Ported from
// OpenJDK 21: java.base/java/text/PatternEntry.java.
// C# port by the Sagain-HE contributors.
//
// Copyright (c) 1996, 2022, Oracle and/or its affiliates. All rights reserved.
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
// (C) Copyright IBM Corp. 1996, 1997 - All Rights Reserved
//
//   The original version of this source code and documentation is copyrighted
// and owned by Taligent, Inc., a wholly-owned subsidiary of IBM. These
// materials are provided under terms of a License Agreement between Taligent
// and Sun. This technology is protected by multiple US and International
// patents. This notice and attribution to Taligent may not be removed.
//   Taligent is a registered trademark of Taligent, Inc.
//
// The LICENSE file is LICENSE-OpenJDK.txt in this directory.

using System.Globalization;
using System.Text;

namespace Sagain.JavaText;

/// <summary>Collation rules that can't be parsed (Java's <c>java.text.ParseException</c>).</summary>
internal sealed class CollationRuleException : Exception
{
    public CollationRuleException(string message, int errorOffset, bool javaFailsOtherwise = false)
        : base(message)
    {
        ErrorOffset = errorOffset;
        JavaFailsOtherwise = javaFailsOtherwise;
    }

    /// <summary>
    /// Whether the Java fails on these rules with an exception other than its
    /// <c>ParseException</c> (an index out of bounds), which Saxon doesn't catch.
    /// </summary>
    public bool JavaFailsOtherwise { get; }

    /// <summary>Where in the rules the error was found.</summary>
    public int ErrorOffset { get; }
}

/// <summary>
/// One entry of a collation rule string: a strength, the characters it orders and, for an
/// expansion, the characters they expand to.
/// </summary>
internal sealed class PatternEntry
{
    public const int Reset = -2;
    public const int Unset = -1;

    internal int Strength;
    internal string Chars;
    internal string Extension;

    private PatternEntry(int strength, StringBuilder chars, StringBuilder extension)
    {
        Strength = strength;
        Chars = chars.ToString();
        Extension = extension.Length > 0 ? extension.ToString() : "";
    }

    /// <summary>Entries are the same if they order the same characters.</summary>
    public bool SameChars(PatternEntry other) => string.Equals(Chars, other.Chars, StringComparison.Ordinal);

    /// <summary>For displaying: the entry as it's written in rules.</summary>
    public override string ToString()
    {
        var result = new StringBuilder();
        AddToBuilder(result, true, false, null);
        return result.ToString();
    }

    private void AddToBuilder(StringBuilder toAddTo, bool showExtension, bool showWhiteSpace, PatternEntry? lastEntry)
    {
        if (showWhiteSpace && toAddTo.Length > 0)
        {
            toAddTo.Append(Strength == Collator.Primary || lastEntry is not null ? '\n' : ' ');
        }
        if (lastEntry is not null)
        {
            toAddTo.Append('&');
            if (showWhiteSpace)
            {
                toAddTo.Append(' ');
            }
            AppendQuoted(lastEntry.Chars, toAddTo);
            AppendQuoted(Extension, toAddTo);
            if (showWhiteSpace)
            {
                toAddTo.Append(' ');
            }
        }
        toAddTo.Append(Strength switch
        {
            Collator.Identical => '=',
            Collator.Tertiary => ',',
            Collator.Secondary => ';',
            Collator.Primary => '<',
            Reset => '&',
            _ => '?',
        });
        if (showWhiteSpace)
        {
            toAddTo.Append(' ');
        }
        AppendQuoted(Chars, toAddTo);
        if (showExtension && Extension.Length != 0)
        {
            toAddTo.Append('/');
            AppendQuoted(Extension, toAddTo);
        }
    }

    private static void AppendQuoted(string chars, StringBuilder toAddTo)
    {
        var inQuote = false;
        var ch = chars[0];
        if (IsJavaSpaceChar(ch) || IsSpecialChar(ch) || ch is '\u0010' or '\f' or '\r' or '\t' or '\n' or '@' or '\'')
        {
            inQuote = true;
            toAddTo.Append('\'');
        }
        toAddTo.Append(chars);
        if (inQuote)
        {
            toAddTo.Append('\'');
        }
    }

    // Java's Character.isSpaceChar: the Unicode space, line and paragraph separators.
    private static bool IsJavaSpaceChar(char ch) =>
        CharUnicodeInfo.GetUnicodeCategory(ch) is UnicodeCategory.SpaceSeparator or UnicodeCategory.LineSeparator
            or UnicodeCategory.ParagraphSeparator;

    internal static bool IsSpecialChar(char ch) =>
        ch == ' ' ||
        (ch <= '/' && ch >= '"') ||
        (ch <= '?' && ch >= ':') ||
        (ch <= '`' && ch >= '[') ||
        (ch <= '~' && ch >= '{');

    /// <summary>Reads the entries of a rule string, one at a time.</summary>
    internal sealed class Parser
    {
        private readonly string _pattern;
        private readonly StringBuilder _newChars = new();
        private readonly StringBuilder _newExtension = new();
        private int _i;

        public Parser(string pattern) => _pattern = pattern;

        /// <summary>The next entry, or null at the end.</summary>
        /// <exception cref="CollationRuleException">The rules are wrong.</exception>
        public PatternEntry? Next()
        {
            var newStrength = Unset;
            _newChars.Length = 0;
            _newExtension.Length = 0;

            var inChars = true;
            var inQuote = false;
            var done = false;
            while (!done && _i < _pattern.Length)
            {
                var ch = _pattern[_i];
                if (inQuote)
                {
                    if (ch == '\'')
                    {
                        inQuote = false;
                    }
                    else
                    {
                        Add(ch, inChars);
                    }
                }
                else
                {
                    switch (ch)
                    {
                        case '=':
                            done = Start(ref newStrength, Collator.Identical);
                            break;
                        case ',':
                            done = Start(ref newStrength, Collator.Tertiary);
                            break;
                        case ';':
                            done = Start(ref newStrength, Collator.Secondary);
                            break;
                        case '<':
                            done = Start(ref newStrength, Collator.Primary);
                            break;
                        case '&':
                            done = Start(ref newStrength, Reset);
                            break;
                        case '\t':
                        case '\n':
                        case '\f':
                        case '\r':
                        case ' ':
                            break; // skip whitespace
                        case '/':
                            inChars = false;
                            break;
                        case '\'':
                            inQuote = true;
                            if (++_i >= _pattern.Length)
                            {
                                // The Java fails with a StringIndexOutOfBoundsException here.
                                throw new CollationRuleException("unterminated quote at the end of the rules", _i, true);
                            }
                            ch = _pattern[_i];
                            Add(ch, inChars);
                            break;
                        default:
                            if (newStrength == Unset)
                            {
                                throw new CollationRuleException("missing char (=,;<&) : " + Excerpt(), _i);
                            }
                            if (IsSpecialChar(ch))
                            {
                                throw new CollationRuleException(
                                    "Unquoted punctuation character : " + ((int)ch).ToString("x", CultureInfo.InvariantCulture), _i);
                            }
                            if (inChars)
                            {
                                _newChars.Append(ch);
                            }
                            else
                            {
                                _newExtension.Append(ch);
                            }
                            break;
                    }
                }
                if (!done)
                {
                    _i++;
                }
            }
            if (newStrength == Unset)
            {
                return null;
            }
            if (_newChars.Length == 0)
            {
                throw new CollationRuleException("missing chars (=,;<&): " + Excerpt(), _i);
            }
            return new PatternEntry(newStrength, _newChars, _newExtension);
        }

        // An entry starts at a strength character; a second one ends it (and isn't consumed).
        private static bool Start(ref int newStrength, int strength)
        {
            if (newStrength != Unset)
            {
                return true;
            }
            newStrength = strength;
            return false;
        }

        private void Add(char ch, bool inChars)
        {
            if (_newChars.Length == 0 || inChars)
            {
                _newChars.Append(ch);
            }
            else
            {
                _newExtension.Append(ch);
            }
        }

        private string Excerpt() =>
            _pattern.Substring(_i, (_i + 10 < _pattern.Length ? _i + 10 : _pattern.Length) - _i);
    }
}
