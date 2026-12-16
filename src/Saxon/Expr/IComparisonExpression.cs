// Ported from net/sf/saxon/expr/ComparisonExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Lib;

namespace Sagain.Expr;

/// <summary>A comparison: a value comparison or a general comparison (Java <c>ComparisonExpression</c>).</summary>
internal interface IComparisonExpression
{
    /// <summary>The comparer used for the atomic values.</summary>
    IAtomicComparer? AtomicComparer { get; }

    /// <summary>The collator used for strings.</summary>
    IStringCollator? StringCollator { get; }

    /// <summary>The value-comparison operator, such as <see cref="OperatorSymbol.FEQ"/>.</summary>
    OperatorSymbol SingletonOperator { get; }

    /// <summary>The left operand.</summary>
    Operand Lhs { get; }

    /// <summary>The right operand.</summary>
    Operand Rhs { get; }

    /// <summary>The left operand's expression.</summary>
    Expression LhsExpression { get; }

    /// <summary>The right operand's expression.</summary>
    Expression RhsExpression { get; }

    /// <summary>
    /// Whether an untyped value compared with a typed value is converted to the other's type
    /// (true for general comparisons) rather than to a string.
    /// </summary>
    bool ConvertsUntypedToOther { get; }
}
