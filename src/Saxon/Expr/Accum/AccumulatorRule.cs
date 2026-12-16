// Ported from net/sf/saxon/expr/accum/AccumulatorRule.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Api;
using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans.Rules;

namespace Sagain.Expr.Accum;

/// <summary>The action of an accumulator rule: the expression that computes the new value.</summary>
/// <param name="newValueExpression">The expression, with <c>$value</c> in slot 0.</param>
/// <param name="stackFrameMap">The slots of its local variables.</param>
/// <param name="postDescent">Whether the rule applies at the end of a node (<c>phase="end"</c>).</param>
internal class AccumulatorRule(Expression newValueExpression, SlotManager stackFrameMap, bool postDescent) : IRuleTarget, Trace.ITraceableComponent
{
    /// <summary>The expression that computes the new value.</summary>
    public Expression NewValueExpression { get; set; } = newValueExpression;

    /// <summary>The slots of the expression's local variables.</summary>
    public SlotManager StackFrameMap { get; } = stackFrameMap;

    /// <inheritdoc/>
    public void RegisterRule(Rule rule)
    {
        // no action
    }

    /// <summary>Whether the rule captures the node (XSLT 4.0, streaming).</summary>
    public bool IsCapturing { get; set; }

    /// <summary>Whether the rule applies at the end of a node.</summary>
    public bool IsPostDescent { get; } = postDescent;

    /// <summary>The rule's location in the stylesheet.</summary>
    public ILocation? Location { get; set; }

    /// <summary>The name of the accumulator the rule belongs to.</summary>
    public StructuredQName? AccumulatorName { get; set; }

    ILocation Trace.ITraceable.Location => Location!;

    /// <summary>Null: the trace gives the accumulator's name as a property.</summary>
    public StructuredQName? ObjectName => null;

    Expression? Trace.ITraceableComponent.Body
    {
        get => NewValueExpression;
        set => NewValueExpression = value!;
    }

    /// <summary>"xsl:accumulator-rule", for traces.</summary>
    public string TracingTag => "xsl:accumulator-rule";

    /// <summary>Gives a trace listener the accumulator's name and the rule's phase.</summary>
    /// <param name="consumer">Takes each property.</param>
    public void GatherProperties(Action<string, object?> consumer)
    {
        if (consumer is null)
        {
            throw new ArgumentNullException(nameof(consumer));
        }
        if (AccumulatorName is not null)
        {
            consumer("name", AccumulatorName.DisplayName);
        }
        consumer("phase", IsPostDescent ? "end" : "start");
    }

    /// <inheritdoc/>
    public void Export(ExpressionPresenter output) => NewValueExpression.Export(output);
}
