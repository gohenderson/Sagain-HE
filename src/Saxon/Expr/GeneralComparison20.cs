// Ported from net/sf/saxon/expr/GeneralComparison20.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;

namespace Sagain.Expr;

/// <summary>A general comparison with the XPath 2.0 (and later) rules, rather than XPath 1.0 compatibility.</summary>
internal class GeneralComparison20 : GeneralComparison
{
    /// <summary>Creates the comparison.</summary>
    /// <param name="p0">The first operand.</param>
    /// <param name="op">The operator, such as <see cref="OperatorSymbol.EqualsSymbol"/>.</param>
    /// <param name="p1">The second operand.</param>
    public GeneralComparison20(Expression p0, OperatorSymbol op, Expression p1)
        : base(p0, op, p1)
    {
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var gc = new GeneralComparison20(LhsExpression.Copy(rebindings), Operator, RhsExpression.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, gc);
        gc.SetRetainedStaticContext(RetainedStaticContext);
        gc.AtomicComparer = AtomicComparer;
        gc.SingletonOperator = SingletonOperator;
        gc.NeedsRuntimeCheck = NeedsRuntimeCheck;
        gc.CardinalityKind = CardinalityKind;
        return gc;
    }

    /// <inheritdoc/>
    protected override GeneralComparison GetInverseComparison()
    {
        var gc = new GeneralComparison20(RhsExpression, OperatorInfo.Inverse(Operator), LhsExpression);
        gc.SetRetainedStaticContext(RetainedStaticContext);
        return gc;
    }
}
