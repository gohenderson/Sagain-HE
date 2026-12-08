// Ported from net/sf/saxon/serialize/jcs/NumberToJSON.java (in part) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;

namespace Saxon.Serialize.Jcs;

/// <summary>
/// Writes a double as ECMAScript's <c>Number.prototype.toString()</c> does (ECMA-262,
/// Number::toString), as JSON canonicalization (RFC 8785) asks.
/// </summary>
/// <remarks>
/// The Java finds the shortest digits with a port of V8's FastDtoa, falling back to Mozilla's
/// DToA (<c>NumberFastDtoa</c>, <c>NumberDToA</c> and their helpers, about two thousand lines).
/// Here they are the shortest correctly rounded digits that read back as the same double, found
/// with .NET's own formatting, read back with the port's correctly rounded parser (.NET
/// Framework's <c>double.Parse</c> isn't always correctly rounded, and throws for a
/// value that rounds past the largest double); the result is the same.
/// </remarks>
public static class NumberToJson
{
    /// <summary>The number as ECMAScript writes it.</summary>
    /// <param name="value">The number, which mustn't be NaN or infinite.</param>
    /// <returns>For example <c>0</c>, <c>-1.5</c>, <c>1e+21</c> or <c>1.2e-7</c>.</returns>
    /// <exception cref="ArgumentException">The number is NaN or infinite.</exception>
    public static string SerializeNumber(double value)
    {
        // 1. Check for JSON compatibility.
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            throw new ArgumentException("NaN/Infinity are not permitted in JSON", nameof(value));
        }
        // 2. Deal with zero separately (this includes -0.0).
        if (value == 0.0)
        {
            return "0";
        }
        // 3. The shortest digits, and the decimal exponent n: the value is 0.digits × 10^n.
        var (digits, n) = ShortestDigits(Math.Abs(value));
        var k = digits.Length;
        var sb = new StringBuilder();
        if (value < 0)
        {
            sb.Append('-');
        }
        if (k <= n && n <= 21)
        {
            sb.Append(digits).Append('0', n - k);
        }
        else if (0 < n && n <= 21)
        {
            sb.Append(digits, 0, n).Append('.').Append(digits, n, k - n);
        }
        else if (-6 < n && n <= 0)
        {
            sb.Append("0.").Append('0', -n).Append(digits);
        }
        else
        {
            sb.Append(digits[0]);
            if (k > 1)
            {
                sb.Append('.').Append(digits, 1, k - 1);
            }
            var e = n - 1;
            sb.Append('e').Append(e < 0 ? '-' : '+').Append(Math.Abs(e).ToString(CultureInfo.InvariantCulture));
        }
        return sb.ToString();
    }

    // The fewest significant digits (without trailing zeros) that read back as the value, rounded
    // correctly, and the exponent n such that the value is 0.digits × 10^n.
    private static (string Digits, int N) ShortestDigits(double abs)
    {
        for (var precision = 1; ; precision++)
        {
            var s = abs.ToString("E" + (precision - 1).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
            if (precision < 17 && Numerics.JavaNumbers.ParseDouble(s) != abs)
            {
                continue;
            }
            var ePos = s.IndexOf('E');
            var mantissa = s.Substring(0, ePos).Replace(".", "").TrimEnd('0');
            var exponent = int.Parse(s.Substring(ePos + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
            return (mantissa.Length == 0 ? "0" : mantissa, exponent + 1);
        }
    }
}
