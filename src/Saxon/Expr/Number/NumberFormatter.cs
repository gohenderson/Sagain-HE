// Ported from net/sf/saxon/expr/number/NumberFormatter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Regex.CharClass;

namespace Saxon.Expr.Number;

/// <summary>
/// In part: <c>xsl:number</c>'s formatter, which comes with XSLT; for now only its test for
/// letters and digits, which <c>format-integer()</c> uses.
/// </summary>
public static class NumberFormatter
{
    private static readonly Categories.Category Numbers = Categories.GetCategory("N")!;
    private static readonly Categories.Category Letters = Categories.GetCategory("L")!;

    /// <summary>Whether a code point is a letter (L) or a number (N).</summary>
    /// <param name="c">The code point.</param>
    public static bool IsLetterOrDigit(int c)
    {
        if (c <= 0x7F)
        {
            // Fast path for ASCII characters
            return c is (>= 0x30 and <= 0x39) or (>= 0x41 and <= 0x5A) or (>= 0x61 and <= 0x7A);
        }
        return Numbers.Test(c) || Letters.Test(c);
    }
}
