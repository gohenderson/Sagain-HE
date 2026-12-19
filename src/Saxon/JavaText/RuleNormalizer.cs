// New in the port: not a port of a Saxon file. What java.text.RuleBasedCollator does to its
// rules before reading them: it writes precomposed characters out as their decompositions.
// Copyright (c) the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;

namespace Sagain.JavaText;

/// <summary>
/// Decomposes collation rules as Java does before it builds a collator's tables from them, so
/// that the same rules give the same collator.
/// </summary>
/// <remarks>
/// <para>What Java does, which is not quite NFD:</para>
/// <list type="bullet">
/// <item>A character with a canonical decomposition is replaced by it, except a Hangul
/// syllable. Everything else is copied.</item>
/// <item>If the decomposition starts with a character that means something in rules (ASCII
/// white space or punctuation), that character is put in single quotes.</item>
/// <item>Combining marks are put in canonical order only among the decompositions written one
/// straight after another, and only when a decomposition starts with a mark of a lower
/// combining class than the one before ended with. Marks that were already in the rules are
/// never moved.</item>
/// <item>Java reads the rules by UTF-16 code unit but steps by the width of the last character
/// it looked up, and it looks up only code units from U+00C0. So after a character outside the
/// Basic Multilingual Plane, characters below U+00C0 are copied two at a time; if there is an
/// odd number of them, the second of a pair is a character that would have been decomposed, or
/// is past the end of the rules, where Java fails with an
/// <c>ArrayIndexOutOfBoundsException</c>.</item>
/// </list>
/// </remarks>
internal static class RuleNormalizer
{
    /// <summary>The rules with their precomposed characters decomposed.</summary>
    /// <exception cref="CollationRuleException">Java fails on these rules.</exception>
    public static string Decompose(string rules)
    {
        var result = new StringBuilder(rules.Length + 16);

        // The code points of the decompositions written since the last thing that marks can't
        // be reordered across, and the combining class the last of them left off with.
        var marks = new List<int>();
        var lastClass = 0;

        // The width, in code units, of the last character that was looked up.
        var step = 1;

        var at = 0;
        while (at < rules.Length)
        {
            string? decomposition = null;
            if (rules[at] >= 0xC0)
            {
                var codePoint = JavaNormalizer.CodePointAt(rules, at);
                step = codePoint >= 0x10000 ? 2 : 1;
                decomposition = JavaNormalizer.GetCanonicalDecomposition(codePoint);
            }

            if (decomposition is null)
            {
                if (at + step > rules.Length)
                {
                    throw new CollationRuleException(
                        "a character outside the Basic Multilingual Plane is followed by an odd number of characters below U+00C0",
                        at + step,
                        true);
                }
                Flush(result, marks);
                result.Append(rules, at, step);
                lastClass = 0;
                at += step;
                continue;
            }
            at += step;

            var parts = CodePoints(decomposition);
            if (IsRuleSyntax(parts[0]))
            {
                marks.Add('\'');
                marks.Add(parts[0]);
                marks.Add('\'');
                marks.AddRange(parts.GetRange(1, parts.Count - 1));
                lastClass = parts.Count == 1 ? 0 : JavaNormalizer.GetCombiningClass(parts[parts.Count - 1]);
            }
            else
            {
                var firstClass = JavaNormalizer.GetCombiningClass(parts[0]);
                if (firstClass != 0 && firstClass < lastClass)
                {
                    foreach (var part in parts)
                    {
                        lastClass = InsertInOrder(marks, part);
                    }
                }
                else
                {
                    marks.AddRange(parts);
                    lastClass = JavaNormalizer.GetCombiningClass(parts[parts.Count - 1]);
                }
            }
            if (lastClass == 0)
            {
                Flush(result, marks);
            }
        }
        Flush(result, marks);
        return result.ToString();
    }

    // The characters that have a meaning in collation rules unless quoted.
    private static bool IsRuleSyntax(int c) =>
        c is (>= 0x09 and <= 0x0D) or (>= 0x20 and <= 0x2F) or (>= 0x3A and <= 0x40)
            or (>= 0x5B and <= 0x60) or (>= 0x7B and <= 0x7E);

    private static List<int> CodePoints(string s)
    {
        var list = new List<int>(s.Length);
        for (var i = 0; i < s.Length;)
        {
            var c = JavaNormalizer.CodePointAt(s, i);
            list.Add(c);
            i += c >= 0x10000 ? 2 : 1;
        }
        return list;
    }

    private static void Flush(StringBuilder result, List<int> marks)
    {
        foreach (var c in marks)
        {
            JavaNormalizer.AppendCodePoint(result, c);
        }
        marks.Clear();
    }

    // Puts a code point after the last code point in the list whose combining class isn't
    // higher than its own (a starter goes at the end), and gives the combining class of the
    // code point that is then last.
    private static int InsertInOrder(List<int> marks, int codePoint)
    {
        var itsClass = JavaNormalizer.GetCombiningClass(codePoint);
        var place = marks.Count;
        if (itsClass != 0)
        {
            while (place > 0 && JavaNormalizer.GetCombiningClass(marks[place - 1]) > itsClass)
            {
                place--;
            }
        }
        marks.Insert(place, codePoint);
        return JavaNormalizer.GetCombiningClass(marks[marks.Count - 1]);
    }
}
