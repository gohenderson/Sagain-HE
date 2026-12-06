// Ported from net/sf/saxon/expr/CompareToConstant.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Parser;

namespace Saxon.Expr;

/// <summary>
/// In part: a value comparison of an expression with a constant, made by the optimizer.
/// </summary>
/// <remarks>
/// Only the base class and its static helper <see cref="InterpretComparisonResult"/> are ported
/// so far; the subclasses and the rest come with the optimizer.
/// </remarks>
public abstract class CompareToConstant : UnaryExpression
{
    /// <summary>Creates the expression.</summary>
    /// <param name="p0">The expression compared with the constant.</param>
    protected CompareToConstant(Expression p0)
        : base(p0)
    {
    }

    /// <inheritdoc/>
    protected override OperandRole OperandRole => OperandRole.SingleAtomic;

    /// <summary>Turns the result of a comparison (negative, zero, positive) into the answer for an operator.</summary>
    /// <param name="op">A value-comparison operator, such as <see cref="OperatorSymbol.FEQ"/>.</param>
    /// <param name="c">The result of comparing the two values.</param>
    public static bool InterpretComparisonResult(OperatorSymbol op, int c) => op switch
    {
        OperatorSymbol.FEQ => c == 0,
        OperatorSymbol.FNE => c != 0,
        OperatorSymbol.FGT => c > 0,
        OperatorSymbol.FLT => c < 0,
        OperatorSymbol.FGE => c >= 0,
        OperatorSymbol.FLE => c <= 0,
        _ => throw new NotSupportedException("Unknown operator " + op),
    };
}
