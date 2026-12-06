// Ported from net/sf/saxon/expr/parser/Optimizer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using Saxon.Expr.Instruct;
using Saxon.Expr.Sort;
using Saxon.Om;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Expr.Parser;

/// <summary>
/// Saxon-HE's optimizer: the rewrites the expressions ask for while they're optimized. Most of
/// its methods do nothing in Saxon-HE; Saxon-EE's optimizer overrides them.
/// </summary>
/// <remarks>
/// Not yet ported: the methods only XSLT, XQuery or streaming call
/// (<c>optimizeSaxonStreamFunction</c>, <c>optimizeNodeSetPattern</c>,
/// <c>prepareForStreaming</c>, <c>evaluateStreamingArgument</c>, <c>tryInlineFunctionCall</c>,
/// <c>promoteExpressionsToGlobal</c>, <c>makeInversion</c>, <c>makeCopyOperationsExplicit</c>,
/// <c>checkStreamability</c>, <c>optimizeQuantifiedExpressionForStreaming</c>,
/// <c>generateMultithreadedInstruction</c>, <c>optimizeNumberInstruction</c>,
/// <c>assessFunctionStreamability</c> and <c>makeIndexedValue</c>). Trace messages go to
/// <see cref="Configuration.Logger"/>.
/// </remarks>
public class Optimizer
{
    /// <summary>Creates an optimizer.</summary>
    /// <param name="config">The configuration.</param>
    public Optimizer(Configuration config)
    {
        Configuration = config ?? throw new ArgumentNullException(nameof(config));
        IsTracing = config.TraceOptimizerDecisions;
    }

    /// <summary>The configuration.</summary>
    public Configuration Configuration { get; }

    /// <summary>The optimizations to do (by default, all of Saxon-EE's; the configuration limits them).</summary>
    public OptimizerOptions OptimizerOptions { get; set; } = OptimizerOptions.FullEeOptimization;

    /// <summary>Whether optimizer decisions are traced.</summary>
    protected bool IsTracing { get; }

    /// <summary>Whether an optimization is enabled.</summary>
    /// <param name="option">One of the <see cref="OptimizerOptions"/> constants.</param>
    public bool IsOptionSet(int option) => OptimizerOptions.IsSet(option);

    /// <summary>Simplifies a value comparison.</summary>
    /// <param name="vc">The comparison.</param>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">What is known about the context item.</param>
    /// <returns>The comparison, or an equivalent expression.</returns>
    public virtual Expression OptimizeValueComparison(ValueComparison vc, ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (vc is null)
        {
            throw new ArgumentNullException(nameof(vc));
        }
        var lhs = vc.LhsExpression;
        var rhs = vc.RhsExpression;
        var e2 = OptimizePositionVsLast(lhs, rhs, vc.Operator);
        if (e2 is not null)
        {
            Trace("Rewrote position() ~= last()", e2);
            return e2;
        }
        e2 = OptimizePositionVsLast(rhs, lhs, OperatorInfo.Inverse(vc.Operator));
        if (e2 is not null)
        {
            Trace("Rewrote last() ~= position()", e2);
            return e2;
        }
        return vc;
    }

    // Optimizes [position() = last()] and the like.
    private static Expression? OptimizePositionVsLast(Expression lhs, Expression rhs, OperatorSymbol op)
    {
        if (lhs.IsCallOn<Functions.PositionAndLast.Position>() && rhs.IsCallOn<Functions.PositionAndLast.Last>())
        {
            switch (op)
            {
                case OperatorSymbol.FEQ:
                case OperatorSymbol.FGE:
                    var iletrue = new IsLastExpression(true);
                    ExpressionTool.CopyLocationInfo(lhs, iletrue);
                    return iletrue;
                case OperatorSymbol.FNE:
                case OperatorSymbol.FLT:
                    var ilefalse = new IsLastExpression(false);
                    ExpressionTool.CopyLocationInfo(lhs, ilefalse);
                    return ilefalse;
                case OperatorSymbol.FGT:
                    return Literal.MakeLiteral(BooleanValue.False, lhs);
                case OperatorSymbol.FLE:
                    return Literal.MakeLiteral(BooleanValue.True, lhs);
            }
        }
        return null;
    }

    /// <summary>Checks an axis step against the schema: nothing to do in Saxon-HE.</summary>
    /// <param name="expr">The axis step.</param>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">What is known about the context item.</param>
    /// <param name="warnings">Whether to warn.</param>
    /// <returns>The axis step.</returns>
    public virtual Expression CheckAxisExprAgainstSchema(AxisExpression expr, ExpressionVisitor visitor,
        ContextItemStaticInfo contextInfo, bool warnings) => expr;

    /// <summary>Simplifies a general comparison: nothing to do in Saxon-HE.</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="gc">The comparison.</param>
    /// <param name="backwardsCompatible">Whether XPath 1.0 compatibility mode is on.</param>
    /// <param name="contextItemType">What is known about the context item.</param>
    /// <returns>The comparison.</returns>
    public virtual Expression OptimizeGeneralComparison(ExpressionVisitor visitor, GeneralComparison gc,
        bool backwardsCompatible, ContextItemStaticInfo contextItemType) => gc;

    /// <summary>Turns a path into a call on <c>key()</c>: not done in Saxon-HE.</summary>
    /// <param name="pathExp">The path.</param>
    /// <param name="visitor">The expression visitor.</param>
    /// <returns>Null.</returns>
    public virtual Expression? ConvertPathExpressionToKey(SlashExpression pathExp, ExpressionVisitor visitor) => null;

    /// <summary>Uses an index for a filter: not done in Saxon-HE.</summary>
    /// <param name="f">The filter.</param>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="indexFirstOperand">Whether to index the first operand.</param>
    /// <param name="contextIsDoc">Whether the context item is a document node.</param>
    /// <returns>The filter.</returns>
    public virtual Expression TryIndexedFilter(FilterExpression f, ExpressionVisitor visitor, bool indexFirstOperand, bool contextIsDoc) => f;

    /// <summary>Reorders the predicates of a filter: not done in Saxon-HE.</summary>
    /// <param name="f">The filter.</param>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="cisi">What is known about the context item.</param>
    /// <returns>The filter.</returns>
    public virtual FilterExpression ReorderPredicates(FilterExpression f, ExpressionVisitor visitor, ContextItemStaticInfo cisi) => f;

    /// <summary>
    /// Turns a path such as <c>a/b/c[p]</c> into a filter <c>(a/b/c)[p]</c>: not done in Saxon-HE.
    /// </summary>
    /// <param name="pathExp">The path.</param>
    /// <param name="th">The type hierarchy.</param>
    /// <returns>Null.</returns>
    public virtual FilterExpression? ConvertToFilterExpression(SlashExpression pathExp, TypeHierarchy th) => null;

    /// <summary>Whether a predicate can use an index: never in Saxon-HE.</summary>
    /// <param name="filter">The predicate.</param>
    /// <returns>0.</returns>
    public virtual int IsIndexableFilter(Expression filter) => 0;

    /// <summary>
    /// Whether references to range variables in an expression can be replaced by the context
    /// item: true unless one appears where the focus is different (in a predicate, or on the
    /// right of <c>/</c>).
    /// </summary>
    /// <param name="exp">The expression.</param>
    /// <param name="binding">The range variables.</param>
    public virtual bool IsVariableReplaceableByDot(Expression exp, IReadOnlyList<IBinding> binding)
    {
        if (exp is null)
        {
            throw new ArgumentNullException(nameof(exp));
        }
        foreach (var o in exp.Operands())
        {
            if (o.HasSameFocus)
            {
                if (!IsVariableReplaceableByDot(o.ChildExpression, binding))
                {
                    return false;
                }
            }
            else if (ExpressionTool.DependsOnVariable(o.ChildExpression, binding))
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>Makes a sort that's only done when needed: not done in Saxon-HE.</summary>
    /// <param name="sorter">The sort.</param>
    /// <param name="path">The path it sorts.</param>
    /// <returns>The sort.</returns>
    public virtual Expression MakeConditionalDocumentSorter(DocumentSorter sorter, SlashExpression path) => sorter;

    /// <summary>Removes common subexpressions: not done in Saxon-HE.</summary>
    /// <param name="input">The expression.</param>
    /// <returns>The expression.</returns>
    public virtual Expression EliminateCommonSubexpressions(Expression input) => input;

    /// <summary>Turns a conditional into a switch: not done in Saxon-HE.</summary>
    /// <param name="choose">The conditional.</param>
    /// <param name="visitor">The expression visitor.</param>
    /// <returns>The conditional.</returns>
    public virtual Expression TrySwitch(Choose choose, ExpressionVisitor visitor) => choose;

    /// <summary>Turns <c>a = 1 or a = 2</c> into <c>a = (1, 2)</c>: not done in Saxon-HE.</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextItemType">What is known about the context item.</param>
    /// <param name="orExpr">The <c>or</c> expression.</param>
    /// <returns>The <c>or</c> expression.</returns>
    public virtual Expression TryGeneralComparison(ExpressionVisitor visitor, ContextItemStaticInfo contextItemType, OrExpression orExpr) => orExpr;

    /// <summary>
    /// Binds the context item to a variable and replaces references to it with references to
    /// the variable.
    /// </summary>
    /// <param name="exp">The expression.</param>
    /// <param name="contextItemType">The type of the context item.</param>
    /// <returns>The rewritten expression, or null if nothing changed.</returns>
    public virtual Expression? TryToFactorOutDot(Expression exp, IItemType contextItemType)
    {
        if (exp is null)
        {
            throw new ArgumentNullException(nameof(exp));
        }
        if (exp is ContextItemExpression)
        {
            return null;
        }
        if (exp is LetExpression let0 && let0.Sequence is ContextItemExpression)
        {
            var action = let0.Action;
            var changed = FactorOutDot(action, let0);
            if (changed)
            {
                Trace("Factored out context item expression", exp);
                exp.ResetLocalStaticProperties();
            }
            return exp;
        }
        if ((exp.Dependencies & (StaticProperty.DependsOnContextItem | StaticProperty.DependsOnContextDocument)) != 0)
        {
            var let = new LetExpression
            {
                VariableQName = new StructuredQName("saxon", NamespaceUri.Saxon,
                    "dot" + exp.GetHashCode().ToString(CultureInfo.InvariantCulture)),
                RequiredType = SequenceType.MakeOne(contextItemType),
                Sequence = new ContextItemExpression(),
            };
            var actionCopy = exp.Copy(new RebindingMap());
            let.Action = actionCopy;
            var changed = FactorOutDot(actionCopy, let);
            if (changed)
            {
                Trace("Factored out context item", let);
                exp.ResetLocalStaticProperties();
                return let;
            }
            return exp;
        }
        return null;
    }

    /// <summary>Replaces references to the context item with references to a variable.</summary>
    /// <param name="exp">The expression.</param>
    /// <param name="variable">The variable.</param>
    /// <returns>Whether anything was replaced.</returns>
    public static bool FactorOutDot(Expression exp, IBinding variable)
    {
        if (exp is null)
        {
            throw new ArgumentNullException(nameof(exp));
        }
        var changed = false;
        if ((exp.Dependencies & (StaticProperty.DependsOnContextItem | StaticProperty.DependsOnContextDocument)) != 0)
        {
            foreach (var info in exp.Operands())
            {
                if (info.HasSameFocus)
                {
                    var child = info.ChildExpression;
                    if (child is ContextItemExpression)
                    {
                        var reference = MakeReference(variable);
                        ExpressionTool.CopyLocationInfo(child, reference);
                        info.ChildExpression = reference;
                        changed = true;
                    }
                    else if (child is AxisExpression or RootExpression)
                    {
                        var reference = MakeReference(variable);
                        ExpressionTool.CopyLocationInfo(child, reference);
                        var path = ExpressionTool.MakePathExpression(reference, child);
                        info.ChildExpression = path;
                        changed = true;
                    }
                    else
                    {
                        changed |= FactorOutDot(child, variable);
                    }
                }
            }
        }
        if (changed)
        {
            exp.ResetLocalStaticProperties();
        }
        return changed;
    }

    // Global variables aren't ported yet (they come with XSLT and XQuery).
    private static LocalVariableReference MakeReference(IBinding variable) =>
        variable is ILocalBinding local
            ? new LocalVariableReference(local)
            : throw new NotSupportedException("Global variables aren't ported yet");

    /// <summary>Traces an optimizer decision, if tracing is on.</summary>
    /// <param name="message">What was done.</param>
    /// <param name="exp">The expression after the rewrite.</param>
    public void Trace(string message, Expression exp)
    {
        if (IsTracing)
        {
            WriteTrace(Configuration, message, exp);
        }
    }

    /// <summary>Traces an optimizer decision, if the configuration traces them.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="message">What was done.</param>
    /// <param name="exp">The expression after the rewrite.</param>
    public static void Trace(Configuration config, string message, Expression exp)
    {
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        if (config.TraceOptimizerDecisions)
        {
            WriteTrace(config, message, exp);
        }
    }

    private static void WriteTrace(Configuration config, string message, Expression exp)
    {
        if (exp is null)
        {
            throw new ArgumentNullException(nameof(exp));
        }
        var err = config.Logger;
        err.WriteLine("OPT : At line " + exp.Location.LineNumber.ToString(CultureInfo.InvariantCulture) + " of " + exp.Location.SystemId);
        err.WriteLine("OPT : " + message);
        err.WriteLine("OPT : Expression after rewrite: " + exp);
        exp.VerifyParentPointers();
    }
}
