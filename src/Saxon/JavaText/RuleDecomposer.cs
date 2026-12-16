// New in the port: stands in for Java's own library, which Saxon-HE 13.1 relies on. Ported from
// OpenJDK 21: java.base/jdk/internal/icu/impl/NormalizerImpl.java.
// C# port by the Sagain-HE contributors.
//
// Copyright (c) 2009, 2022, Oracle and/or its affiliates. All rights reserved.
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
// Copyright (C) 2009-2015, International Business Machines Corporation and
// others. All Rights Reserved.
//
// The LICENSE file is LICENSE-OpenJDK.txt in this directory.

using System.Text;

namespace Sagain.JavaText;

/// <summary>
/// The canonical decomposition Java's collation table builder applies to rules before parsing
/// them (<c>NormalizerImpl.canonicalDecomposeWithSingleQuotation</c>).
/// </summary>
internal static class RuleDecomposer
{
    private static bool NeedSingleQuotation(int c) =>
        (c >= 0x0009 && c <= 0x000D) ||
        (c >= 0x0020 && c <= 0x002F) ||
        (c >= 0x003A && c <= 0x0040) ||
        (c >= 0x005B && c <= 0x0060) ||
        (c >= 0x007B && c <= 0x007E);

    /// <summary>
    /// Decomposes the characters of a rule string that have canonical decompositions (Hangul
    /// syllables apart), putting a decomposition's combining characters in canonical order
    /// with those of the decomposition before it, and quoting a decomposition's first
    /// character if it's one that rules give a meaning to.
    /// </summary>
    public static string CanonicalDecomposeWithSingleQuotation(string s)
    {
        // The Java works in UTF-16 arrays; this builds a list of code points, to the same result.
        var dest = new List<int>(s.Length + 16);
        var reorderStartIndex = 0;
        var prevCC = 0;
        var srcIndex = 0;
        var cp = 0;
        while (true)
        {
            // count code units below the minimum or with irrelevant data for the quick check
            var prevSrc = srcIndex;
            string? norm = null;
            while (srcIndex != s.Length)
            {
                if (srcIndex > s.Length)
                {
                    // The Java fails here with an ArrayIndexOutOfBoundsException (below).
                    throw new CollationRuleException(
                        "a character outside the Basic Multilingual Plane is followed by an odd number of characters below U+00C0", srcIndex, true);
                }
                var c1 = s[srcIndex];
                if (!(c1 < 0x00c0 || (norm = JavaNormalizer.GetCanonicalDecomposition(cp = JavaNormalizer.CodePointAt(s, srcIndex))) is null ||
                      (c1 >= '\uac00' && c1 <= '\ud7a3')))
                {
                    break;
                }
                prevCC = 0;

                // As in the Java, "cp" is the last code point that was looked up, which isn't
                // this one if this one is below U+00C0: after a code point outside the Basic
                // Multilingual Plane, such characters are stepped over two at a time, the
                // second unseen (it is copied, never decomposed), and past the end of the rules
                // if there's an odd number of them.
                srcIndex += cp < 0x10000 ? 1 : 2;
            }

            // copy these code units all at once
            if (srcIndex != prevSrc)
            {
                for (var i = prevSrc; i < srcIndex;)
                {
                    var c = JavaNormalizer.CodePointAt(s, i);
                    i += c < 0x10000 ? 1 : 2;
                    dest.Add(c);
                }
                reorderStartIndex = dest.Count;
            }

            // end of source reached?
            if (srcIndex == s.Length)
            {
                break;
            }
            srcIndex += cp < 0x10000 ? 1 : 2;

            // cp decomposes
            var p = new List<int>(4);
            for (var i = 0; i < norm!.Length;)
            {
                var c = JavaNormalizer.CodePointAt(norm, i);
                i += c < 0x10000 ? 1 : 2;
                p.Add(c);
            }
            var cc = JavaNormalizer.GetCombiningClass(p[0]);
            var trailCC = JavaNormalizer.GetCombiningClass(p[p.Count - 1]);

            // append the decomposition to the destination buffer
            if (NeedSingleQuotation(p[0]))
            {
                // if we need single quotation, no need to consider "prevCC"
                dest.Add('\'');
                dest.Add(p[0]);
                dest.Add('\'');
                if (norm.Length == 1)
                {
                    trailCC = 0;
                }
                for (var i = 1; i < p.Count; i++)
                {
                    dest.Add(p[i]);
                }
            }
            else if (cc != 0 && cc < prevCC)
            {
                // the decomposition is out of order with respect to the preceding text
                foreach (var c in p)
                {
                    trailCC = InsertOrdered(dest, reorderStartIndex, c, JavaNormalizer.GetCombiningClass(c));
                }
            }
            else
            {
                // just append the decomposition
                dest.AddRange(p);
            }
            prevCC = trailCC;
            if (prevCC == 0)
            {
                reorderStartIndex = dest.Count;
            }
        }

        var sb = new StringBuilder(dest.Count + 16);
        foreach (var c in dest)
        {
            JavaNormalizer.AppendCodePoint(sb, c);
        }
        return sb.ToString();
    }

    // Inserts a code point into the end of a list that's canonically ordered from "start",
    // keeping it so; returns the combining class of the list's last code point.
    private static int InsertOrdered(List<int> dest, int start, int c, int cc)
    {
        var position = dest.Count;
        var trailCC = cc;
        if (start < position && cc != 0)
        {
            var prevCC = JavaNormalizer.GetCombiningClass(dest[position - 1]);
            if (cc < prevCC)
            {
                // this will be the last code point, so keep its cc
                trailCC = prevCC;
                position--;
                while (start < position && cc < JavaNormalizer.GetCombiningClass(dest[position - 1]))
                {
                    position--;
                }
            }
        }
        dest.Insert(position, c);
        return trailCC;
    }
}
