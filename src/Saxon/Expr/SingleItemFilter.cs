// Ported from net/sf/saxon/expr/SingleItemFilter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;

namespace Sagain.Expr;

/// <summary>A filter that selects at most one item of its operand, such as <c>E[1]</c>.</summary>
internal abstract class SingleItemFilter : UnaryExpression
{
    /// <summary>Creates the filter.</summary>
    /// <param name="base">The sequence to select from.</param>
    protected SingleItemFilter(Expression @base)
        : base(@base)
    {
    }

    /// <inheritdoc/>
    protected override OperandRole OperandRole => OperandRole.SameFocusAction;

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        Operand.Optimize(visitor, contextInfo);
        var @base = BaseExpression;
        if (!Value.Cardinality.AllowsMany(@base.Cardinality))
        {
            return @base;
        }
        return base.Optimize(visitor, contextInfo);
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.AllowsZeroOrOne;
}
