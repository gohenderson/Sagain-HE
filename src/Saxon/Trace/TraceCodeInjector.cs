// Ported from net/sf/saxon/trace/TraceCodeInjector.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Flwor;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;

namespace Sagain.Trace;

/// <summary>
/// A code injector that wraps expressions in <see cref="TraceExpression"/>s and component bodies
/// in <see cref="ComponentTracer"/>s, so that a trace listener hears of them; which expressions
/// are wrapped is up to the subclasses (<see cref="IsApplicable"/>).
/// </summary>
internal class TraceCodeInjector : ICodeInjector
{
    /// <summary>How much detail: a <see cref="Trace.TraceLevel"/> constant, normal by default.</summary>
    protected int TraceLevel { get; private set; } = Trace.TraceLevel.Normal;

    /// <summary>Sets how much detail is traced.</summary>
    /// <param name="traceLevel">A <see cref="Trace.TraceLevel"/> constant.</param>
    public void SetTraceLevel(int traceLevel) => TraceLevel = traceLevel;

    /// <summary>The trace level a name stands for: none, low, normal or high.</summary>
    /// <param name="level">The name.</param>
    /// <exception cref="ArgumentException">It isn't one of those.</exception>
    public static int LevelValue(string level) => level switch
    {
        "none" => Trace.TraceLevel.None,
        "low" => Trace.TraceLevel.Low,
        "normal" => Trace.TraceLevel.Normal,
        "high" => Trace.TraceLevel.High,
        _ => throw new ArgumentException("Trace level " + level),
    };

    /// <inheritdoc/>
    public virtual Expression Inject(Expression exp)
    {
        if (exp is FlworExpression flwor)
        {
            flwor.InjectCode(this);
            return exp;
        }
        if (exp is not TraceExpression && IsApplicable(exp))
        {
            return new TraceExpression(exp);
        }
        return exp;
    }

    /// <summary>Whether an expression is wrapped: never, here.</summary>
    /// <param name="exp">The expression.</param>
    protected virtual bool IsApplicable(Expression exp) => false;

    /// <inheritdoc/>
    public virtual void Process(ITraceableComponent component)
    {
        if (component is null)
        {
            throw new ArgumentNullException(nameof(component));
        }
        if (component.Body is not ComponentTracer)
        {
            var newBody = ExpressionTool.InjectCode(component.Body!, this);
            component.Body = newBody;
            var trace = new ComponentTracer(component);
            component.Body = trace;
        }
    }

    /// <inheritdoc/>
    public virtual Clause InjectClause(FlworExpression expression, Clause clause)
    {
        if (clause is null)
        {
            throw new ArgumentNullException(nameof(clause));
        }
        // Bug 109: the Java injects code into every operand of the clause, so an injector that
        // wraps every expression (XQueryCoverageCodeInjector) wraps the tuple expression of an
        // "order by" or "group by" clause, which must stay a TupleExpression, and fails with an
        // AssertionError. The port leaves operands of a constrained class alone, as
        // ExpressionTool.InjectCode does.
        clause.ProcessOperands(operand =>
        {
            if (!operand.OperandRole.IsConstrainedClass)
            {
                operand.ChildExpression = ExpressionTool.InjectCode(operand.ChildExpression, this);
            }
        });
        return new TraceClause(expression, clause);
    }
}
