// Ported from net/sf/saxon/expr/parser/OperatorInfo.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Expr.Parser;

/// <summary>Facts about operators: their precedence, inverse and negation.</summary>
public static class OperatorInfo
{
    /// <summary>The operator's precedence: higher binds tighter; -1 if it isn't a binary operator.</summary>
    /// <param name="symbol">The operator.</param>
    public static int OperatorPrecedence(OperatorSymbol symbol) => symbol switch
    {
        OperatorSymbol.Or => 4,
        OperatorSymbol.And => 5,
        OperatorSymbol.FEQ or OperatorSymbol.FNE or OperatorSymbol.FLT or OperatorSymbol.FGT
            or OperatorSymbol.FLE or OperatorSymbol.FGE or OperatorSymbol.EqualsSymbol or OperatorSymbol.NE
            or OperatorSymbol.LT or OperatorSymbol.LE or OperatorSymbol.GT or OperatorSymbol.GE
            or OperatorSymbol.Is or OperatorSymbol.IsNot or OperatorSymbol.Precedes or OperatorSymbol.Follows
            or OperatorSymbol.PrecedesOrIs or OperatorSymbol.FollowsOrIs => 6,
        OperatorSymbol.Otherwise => 7,
        OperatorSymbol.Concat => 8,
        OperatorSymbol.To => 9,
        OperatorSymbol.Plus or OperatorSymbol.Minus => 10,
        OperatorSymbol.Times or OperatorSymbol.Div or OperatorSymbol.IDiv or OperatorSymbol.Mod => 11,
        OperatorSymbol.Union => 13,
        OperatorSymbol.Intersect or OperatorSymbol.Except => 14,
        OperatorSymbol.InstanceOf => 15,
        OperatorSymbol.TreatAs => 16,
        OperatorSymbol.CastableAs => 17,
        OperatorSymbol.CastAs => 18,
        OperatorSymbol.ThinArrow => 19,
        OperatorSymbol.FatArrow => 20,
        OperatorSymbol.MappingArrow => 21,
        _ => -1,
    };

    /// <summary>The operator with its operands swapped: <c>&lt;</c> for <c>&gt;</c>, and so on.</summary>
    /// <param name="op">The operator.</param>
    public static OperatorSymbol Inverse(OperatorSymbol op) => op switch
    {
        OperatorSymbol.LT => OperatorSymbol.GT,
        OperatorSymbol.LE => OperatorSymbol.GE,
        OperatorSymbol.GT => OperatorSymbol.LT,
        OperatorSymbol.GE => OperatorSymbol.LE,
        OperatorSymbol.FLT => OperatorSymbol.FGT,
        OperatorSymbol.FLE => OperatorSymbol.FGE,
        OperatorSymbol.FGT => OperatorSymbol.FLT,
        OperatorSymbol.FGE => OperatorSymbol.FLE,
        _ => op,
    };

    /// <summary>The value comparison operator that gives the opposite result: <c>ne</c> for <c>eq</c>, and so on.</summary>
    /// <param name="op">A value comparison operator.</param>
    /// <exception cref="ArgumentException">The operator isn't a value comparison.</exception>
    public static OperatorSymbol Negate(OperatorSymbol op) => op switch
    {
        OperatorSymbol.FEQ => OperatorSymbol.FNE,
        OperatorSymbol.FNE => OperatorSymbol.FEQ,
        OperatorSymbol.FLT => OperatorSymbol.FGE,
        OperatorSymbol.FLE => OperatorSymbol.FGT,
        OperatorSymbol.FGT => OperatorSymbol.FLE,
        OperatorSymbol.FGE => OperatorSymbol.FLT,
        _ => throw new ArgumentException("Invalid operator for negate()", nameof(op)),
    };

    /// <summary>Whether the operator compares order (anything but <c>eq</c> and <c>ne</c>).</summary>
    /// <param name="op">The operator.</param>
    public static bool IsOrderedOperator(OperatorSymbol op) => op != OperatorSymbol.FEQ && op != OperatorSymbol.FNE;
}
