// Ported from net/sf/saxon/expr/sort/AlphanumericCollator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Numerics;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Numerics;
using Sagain.Regex;
using Sagain.Str;
using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>
/// A collation that compares runs of digits as numbers and the rest of each string with a base
/// collation, so that "a9" comes before "a10".
/// </summary>
internal sealed class AlphanumericCollator : IStringCollator
{
    private readonly IStringCollator _baseCollator;
    private static readonly ARegularExpression Pattern = ARegularExpression.Compile("\\d+", "");

    /// <summary>The start of the collation's URI; the base collation's URI follows it.</summary>
    public const string Prefix = "http://saxon.sf.net/collation/alphaNumeric?base=";

    /// <summary>The collation over a base collation.</summary>
    /// <param name="baseCollator">The collation for the parts that aren't digits.</param>
    public AlphanumericCollator(IStringCollator baseCollator) =>
        _baseCollator = baseCollator ?? throw new ArgumentNullException(nameof(baseCollator));

    /// <summary>
    /// <see cref="Prefix"/> followed by the base collation's URI (not documented outside
    /// Saxon: it's there so the collation can be made again).
    /// </summary>
    public string CollationUri => Prefix + _baseCollator.CollationUri;

    /// <inheritdoc/>
    public int CompareStrings(UnicodeString o1, UnicodeString o2)
    {
        var iter1 = Pattern.Analyze(o1);
        var iter2 = Pattern.Analyze(o2);
        while (true)
        {
            // find the next numeric or non-numeric substring in each string
            var sv1 = (StringValue?)iter1.Next();
            var sv2 = (StringValue?)iter2.Next();
            if (sv1 is null)
            {
                return sv2 is null ? 0 : -1;
            }
            if (sv2 is null)
            {
                return +1;
            }
            var numeric1 = iter1.IsMatching;
            var numeric2 = iter2.IsMatching;
            if (numeric1 && numeric2)
            {
                var n1 = ParseDigits(sv1.StringValue);
                var n2 = ParseDigits(sv2.StringValue);
                var c = n1.CompareTo(n2);
                if (c != 0)
                {
                    return c;
                }
            }
            else
            {
                var u1 = numeric1 ? EmptyUnicodeString.Instance : sv1.UnicodeStringValue;
                var u2 = numeric2 ? EmptyUnicodeString.Instance : sv2.UnicodeStringValue;
                var c = _baseCollator.CompareStrings(u1, u2);
                if (c != 0)
                {
                    return c;
                }
            }
            // otherwise, the substrings are equal: move on to the next part of the string
        }
    }

    // Java's new BigInteger(String), which reads any Unicode decimal digits of the Basic
    // Multilingual Plane (as the pattern \d+ matches them), not only ASCII ones.
    private static BigInteger ParseDigits(string digits)
    {
        var ascii = new char[digits.Length];
        for (var i = 0; i < digits.Length; i++)
        {
            var value = CharUnicodeInfo.GetDecimalDigitValue(digits[i]);
            if (value < 0)
            {
                throw new FormatException("For input string: \"" + digits + "\"");
            }
            ascii[i] = (char)('0' + value);
        }
        return BigInteger.Parse(new string(ascii), CultureInfo.InvariantCulture);
    }

    /// <inheritdoc/>
    public bool ComparesEqual(UnicodeString s1, UnicodeString s2) => CompareStrings(s1, s2) == 0;

    /// <inheritdoc/>
    public bool IsEqualToEmpty(UnicodeString s1) => ComparesEqual(s1, EmptyUnicodeString.Instance);

    /// <summary>
    /// A key whose bytes are, for each run of digits, a zero byte, the number's length and its
    /// bytes (Java <c>BigInteger.toByteArray()</c>), and for the rest, the base collation's key.
    /// </summary>
    /// <param name="s">The string.</param>
    public IAtomicMatchKey GetCollationKey(UnicodeString s)
    {
        // See bug 5049
        using var baos = new MemoryStream();
        var iter = Pattern.Analyze(s);
        for (StringValue? sv; (sv = (StringValue?)iter.Next()) is not null;)
        {
            if (iter.IsMatching)
            {
                // numeric part
                var n = ParseDigits(sv.StringValue);
                var bin = JavaNumbers.ToByteArray(n);
                // Assume max length of numeric part 255
                baos.WriteByte(0); // separator from previous alpha part
                baos.WriteByte((byte)bin.Length);
                baos.Write(bin, 0, bin.Length);
            }
            else
            {
                var b64 = CollationKeyFn.GetCollationKey(sv.UnicodeStringValue, _baseCollator);
                var bin = b64.Bytes.ToArray();
                baos.Write(bin, 0, bin.Length);
            }
        }
        return new Base64BinaryValue(baos.ToArray());
    }
}
