// Ported from net/sf/saxon/type/StringToDouble.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Numerics;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Type;

/// <summary>
/// Converts a string to an xs:double by the rules of XML Schema 1.0, where "+INF" isn't allowed.
/// <see cref="StringToDouble11"/> has the XSD 1.1 rules.
/// </summary>
internal class StringToDouble : StringConverter
{
    private static readonly double[] Powers = [1, 10, 100, 1000, 10000, 100000, 1000000, 10000000, 100000000];

    /// <summary>The instance.</summary>
    public static StringToDouble Instance { get; } = new();

    /// <summary>Creates the converter.</summary>
    protected StringToDouble()
    {
    }

    /// <summary>Converts a string to a double.</summary>
    /// <exception cref="FormatException">The string isn't a valid xs:double.</exception>
    public double StringToNumber(UnicodeString s)
    {
        if (s is null)
        {
            throw new ArgumentNullException(nameof(s));
        }
        // Simple numbers are parsed here, which is cheaper.
        var len = s.Length32;
        var containsDisallowedChars = false;
        var containsWhitespace = false;
        if (len < 9)
        {
            var useJava = false;
            long num = 0;
            var dot = -1;
            var lastDigit = -1;
            var onlySpaceAllowed = false;
            for (var i = 0; i < len; i++)
            {
                var c = s.CodePointAt(i);
                var breakLoop = false;
                switch (c)
                {
                    case ' ' or '\n' or '\t' or '\r':
                        containsWhitespace = true;
                        if (lastDigit != -1)
                        {
                            onlySpaceAllowed = true;
                        }
                        break;
                    case >= '0' and <= '9':
                        if (onlySpaceAllowed)
                        {
                            throw new FormatException("Numeric value contains embedded whitespace");
                        }
                        lastDigit = i;
                        num = (num * 10) + (c - '0');
                        break;
                    case '.':
                        if (onlySpaceAllowed)
                        {
                            throw new FormatException("Numeric value contains embedded whitespace");
                        }
                        if (dot != -1)
                        {
                            throw new FormatException("Only one decimal point allowed");
                        }
                        dot = i;
                        break;
                    case 'x' or 'X' or 'f' or 'F' or 'd' or 'D' or 'n' or 'N':
                        containsDisallowedChars = true;
                        useJava = true;
                        breakLoop = true;
                        break;
                    default:
                        // A sign or an exponent: take the slow path, but keep looking for
                        // disallowed characters (Saxon bug 3495).
                        useJava = true;
                        break;
                }
                if (breakLoop)
                {
                    break;
                }
            }
            if (!useJava)
            {
                if (lastDigit == -1)
                {
                    throw new FormatException("String to double conversion: no digits found");
                }
                if (dot == -1 || dot > lastDigit)
                {
                    return num;
                }
                var afterPoint = lastDigit - dot;
                return num / Powers[afterPoint];
            }
        }
        else
        {
            for (var i = 0; i < len; i++)
            {
                var c = s.CodePointAt(i);
                if (c is ' ' or '\n' or '\t' or '\r')
                {
                    containsWhitespace = true;
                }
                else if (c is not ((>= '0' and <= '9') or '.' or 'e' or 'E' or '+' or '-'))
                {
                    containsDisallowedChars = true;
                    break;
                }
            }
        }
        var n = containsWhitespace ? Whitespace.Trim(s).ToString() : s.ToString();
        switch (n)
        {
            case "INF":
                return double.PositiveInfinity;
            case "+INF":
                // Allowed in XSD 1.1 but not 1.0.
                return SignedPositiveInfinity();
            case "-INF":
                return double.NegativeInfinity;
            case "NaN":
                return double.NaN;
        }
        // Reject characters (x, f, d) that Java's parser allows but XPath doesn't, and other
        // spellings of NaN and infinity such as "Infinity".
        if (containsDisallowedChars)
        {
            throw new FormatException("invalid floating point value: " + s);
        }
        return JavaNumbers.ParseDouble(n);
    }

    /// <summary>The value of "+INF": an error in XSD 1.0.</summary>
    /// <exception cref="FormatException">Always, in XSD 1.0.</exception>
    protected virtual double SignedPositiveInfinity() =>
        throw new FormatException("the float/double value '+INF' is not allowed under XSD 1.0");

    /// <inheritdoc/>
    public override IConversionResult ConvertString(UnicodeString input)
    {
        try
        {
            return new DoubleValue(StringToNumber(input));
        }
        catch (FormatException)
        {
            return new ValidationFailure("Cannot convert string " + Err.Wrap(input, Err.Value) + " to double");
        }
    }
}
