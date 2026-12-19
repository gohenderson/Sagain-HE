// Ported from net/sf/saxon/expr/FirstItemExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;

namespace Sagain.Expr;

/// <summary>The first item of a sequence: <c>E[1]</c>.</summary>
/// <remarks>Streaming isn't ported.</remarks>
internal sealed class FirstItemExpression : SingleItemFilter
{
    private FirstItemExpression(Expression @base)
        : base(@base)
    {
    }

    /// <summary>An expression for the first item of <paramref name="base"/> (itself, if it is one already).</summary>
    /// <param name="base">The sequence.</param>
    public static Expression MakeFirstItemExpression(Expression @base) =>
        @base as FirstItemExpression ?? (Expression)new FirstItemExpression(@base);

    /// <inheritdoc/>
    protected override int ComputeCardinality() =>
        Value.Cardinality.AllowsZero(BaseExpression.Cardinality) ? StaticProperty.AllowsZeroOrOne : StaticProperty.AllowsOne;

    /// <inheritdoc/>
    public override Pattern.MatchPattern ToPattern(Configuration config, bool firstInPath)
    {
        var basePattern = BaseExpression.ToPattern(config, firstInPath);
        if (BaseExpression is AxisExpression ae && ae.Axis == AxisInfo.Child && basePattern is Pattern.NodeTestPattern ntp)
        {
            return new Pattern.SimplePositionalPattern(ntp.NodeTest, 1);
        }
        return new Pattern.GeneralNodePattern(this, basePattern.ItemType);
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var e2 = new FirstItemExpression(BaseExpression.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, e2);
        return e2;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => EvaluateMethod;

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context)
    {
        using var iter = BaseExpression.Iterate(context);
        return iter.Next();
    }

    /// <inheritdoc/>
    public override string ExpressionName => "first";

    /// <inheritdoc/>
    public override string ToShortString() => BaseExpression.ToShortString() + "[1]";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new FirstItemExprElaborator();

    /// <summary>Evaluates <c>E[1]</c>, reading only the first item.</summary>
    public class FirstItemExprElaborator : ItemElaborator
    {
        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (FirstItemExpression)Expression;
            var baseEval = expr.BaseExpression.MakeElaborator().ElaborateForPull();
            return context =>
            {
                using var iter = baseEval(context);
                return iter.Next();
            };
        }
    }
}
