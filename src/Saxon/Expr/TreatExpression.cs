// Ported from net/sf/saxon/expr/TreatExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// Makes the expression for <c>treat as</c>: a cardinality checker inside an item checker, with
/// the error code XPDY0050. There is no class for the expression itself.
/// </summary>
internal static class TreatExpression
{
    /// <summary>Makes a <c>treat as</c> expression.</summary>
    /// <param name="sequence">The expression whose value is checked.</param>
    /// <param name="type">The type it must have.</param>
    /// <returns>The checking expression.</returns>
    public static Expression Make(Expression sequence, SequenceType type) => Make(sequence, type, "XPDY0050");

    /// <summary>Makes a <c>treat as</c> expression with a given error code.</summary>
    /// <param name="sequence">The expression whose value is checked.</param>
    /// <param name="type">The type it must have.</param>
    /// <param name="errorCode">The error code for a value of the wrong type.</param>
    /// <returns>The checking expression.</returns>
    public static Expression Make(Expression sequence, SequenceType type, string errorCode)
    {
        if (type is null)
        {
            throw new ArgumentNullException(nameof(type));
        }
        RoleDiagnostic Role() => new(RoleDiagnostic.TypeOp, "treat as", 0, errorCode);
        var e = CardinalityChecker.MakeCardinalityChecker(sequence, type.Cardinality, Role);
        return new ItemChecker(e, type.PrimaryType, Role);
    }
}
