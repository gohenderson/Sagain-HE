// Ported from net/sf/saxon/expr/Calculator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Numerics;
using Saxon.Trans;
using Saxon.Value;

namespace Saxon.Expr;

/// <summary>
/// Arithmetic on atomic values. Only decimal division is ported so far, which the integer values
/// need.
/// </summary>
/// <remarks>
/// Not yet ported: the calculators for each operator and pair of types, and their lookup table.
/// Java's <c>Calculator</c> is an abstract class; with only static members ported, it's a static
/// class here for now.
/// </remarks>
public static class Calculator
{
    /// <summary>Divides two decimals (or integers), giving a decimal with at least 18 decimal places of precision.</summary>
    /// <exception cref="XPathException">The divisor is zero (FOAR0001).</exception>
    public static BigDecimalValue DecimalDivide(NumericValue a, NumericValue b)
    {
        if (a is null)
        {
            throw new ArgumentNullException(nameof(a));
        }
        if (b is null)
        {
            throw new ArgumentNullException(nameof(b));
        }
        if (b.Signum == 0)
        {
            throw new XPathException("Decimal divide by zero", "FOAR0001");
        }
        var x = a.ToBigDecimal();
        var y = b.ToBigDecimal();
        var scale = Math.Max(BigDecimalValue.DividePrecision, x.Scale - y.Scale + BigDecimalValue.DividePrecision);
        return new BigDecimalValue(x.Divide(y, scale, RoundingMode.HalfDown));
    }
}
