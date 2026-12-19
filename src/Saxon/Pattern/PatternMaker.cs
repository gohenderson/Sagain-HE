// Ported from net/sf/saxon/pattern/PatternMaker.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Pattern;

/// <summary>Makes patterns from the expressions the pattern parser reads.</summary>
internal static class PatternMaker
{
    /// <summary>Converts an expression to a pattern.</summary>
    /// <param name="expression">The expression.</param>
    /// <param name="config">The configuration.</param>
    /// <param name="is30">Unused, as in the Java.</param>
    /// <returns>The pattern.</returns>
    /// <exception cref="XPathException">The expression can't be a pattern.</exception>
    public static MatchPattern FromExpression(Expression expression, Configuration config, bool is30)
    {
        var result = expression.ToPattern(config, true);
        ExpressionTool.CopyLocationInfo(expression, result);
        return result;
    }

    /// <summary>
    /// The axis to go up by from a step of a path in a pattern to the step before it: the
    /// inverse of the step's axis.
    /// </summary>
    /// <param name="step">The step.</param>
    /// <exception cref="XPathException">The step isn't a simple step.</exception>
    public static int GetAxisForPathStep(Expression step) => step switch
    {
        AxisExpression ae => AxisInfo.InverseAxis[ae.Axis],
        FilterExpression fe => GetAxisForPathStep(fe.SelectExpression),
        FirstItemExpression fie => GetAxisForPathStep(fie.BaseExpression),
        LastItemExpression lie => GetAxisForPathStep(lie.BaseExpression),
        TailExpression te => GetAxisForPathStep(te.BaseExpression),
        SubscriptExpression se => GetAxisForPathStep(se.BaseExpression),
        SlashExpression slash => GetAxisForPathStep(slash.FirstStep),
        ContextItemExpression => AxisInfo.Self,
        _ when Literal.IsEmptySequence(step) => AxisInfo.Self,
        SystemFunctionCall sfc when step.IsCallOn<Subsequence_2>() || step.IsCallOn<Subsequence_3>() =>
            GetAxisForPathStep(sfc.GetArg(0)),
        _ => throw new XPathException("The path in a pattern must contain simple steps"),
    };
}
