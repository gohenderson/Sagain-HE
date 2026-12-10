// Ported from net/sf/saxon/expr/TryCatch.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Elab;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Pattern.QName;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Expr;

/// <summary>
/// A <c>try</c>/<c>catch</c> expression: a <c>try</c> expression, and a list of name tests, each
/// with a <c>catch</c> expression. If the <c>try</c> expression succeeds its result is returned;
/// otherwise the error code is matched against each name test in turn, and the first matching
/// <c>catch</c> expression is evaluated.
/// </summary>
/// <remarks>
/// <para>The <c>try</c> expression is always evaluated eagerly, by pulling, so that its errors are
/// flushed out inside the <c>try</c>. The Java's push evaluator writes the <c>try</c>
/// expression's result straight to the output, and when the error comes after some output, as
/// in <c>&lt;a&gt;{try {(1, error())} catch * {2}}&lt;/a&gt;</c>, it raises <c>XTDE3530</c>
/// instead of catching the error (SAXON-BUGS.md, 71). The port has no push evaluator for this
/// expression, so it pushes through its pull evaluator, which catches the error. That pull
/// evaluator also does what the Java's push evaluator does for a trace listener: it takes a
/// checkpoint before the <c>try</c> expression and recovers to it when an error is caught.</para>
/// <para>Not ported: XSLT's <c>rollback-output</c> (which only the push evaluator uses),
/// <c>xsl:break</c> inside <c>xsl:try</c>, the error reporter that filters out caught errors,
/// thread managers, and export.</para>
/// </remarks>
public class TryCatch : Expression
{
    private readonly Operand _tryOp;
    private Operand? _finallyOp;
    private readonly List<CatchClause> _catchClauses = [];

    /// <summary>Creates the expression with its <c>try</c> expression; add the catch clauses afterwards.</summary>
    /// <param name="tryExpr">The <c>try</c> expression.</param>
    public TryCatch(Expression tryExpr)
    {
        _tryOp = new Operand(this, tryExpr, OperandRole.SameFocusAction);
    }

    /// <summary>Adds a <c>catch</c> clause.</summary>
    /// <param name="test">The error codes it catches.</param>
    /// <param name="catchExpr">Its expression.</param>
    public void AddCatchExpression(IQNameTest test, Expression catchExpr) =>
        _catchClauses.Add(new CatchClause(new Operand(this, catchExpr, OperandRole.SameFocusAction), test));

    /// <summary>Sets the <c>finally</c> expression (XQuery 4.0).</summary>
    /// <param name="finallyExpr">The expression.</param>
    public void SetFinallyExpression(Expression finallyExpr) =>
        _finallyOp = new Operand(this, finallyExpr, OperandRole.SameFocusAction);

    /// <summary>Whether output is buffered so that it can be discarded when an error is caught (XSLT).</summary>
    public bool RollbackOutput { get; set; }

    /// <summary>The <c>try</c> operand.</summary>
    public Operand TryOperand => _tryOp;

    /// <summary>The <c>try</c> expression.</summary>
    public Expression TryExpr => _tryOp.ChildExpression;

    /// <summary>The <c>catch</c> clauses.</summary>
    public IReadOnlyList<CatchClause> CatchClauses => _catchClauses;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    public override bool AllowExtractingCommonSubexpressions => false;

    /// <inheritdoc/>
    protected override int ComputeCardinality()
    {
        var card = TryExpr.Cardinality;
        foreach (var catchClause in _catchClauses)
        {
            card = Value.Cardinality.Union(card, catchClause.CatchOp.ChildExpression.Cardinality);
        }
        return card;
    }

    /// <inheritdoc/>
    public override IItemType ItemType
    {
        get
        {
            var type = TryExpr.ItemType;
            foreach (var catchClause in _catchClauses)
            {
                type = SaxonType.GetCommonSuperType(type, catchClause.CatchOp.ChildExpression.ItemType);
            }
            return type;
        }
    }

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands()
    {
        var list = new List<Operand> { _tryOp };
        foreach (var cc in _catchClauses)
        {
            list.Add(cc.CatchOp);
        }
        if (_finallyOp is not null)
        {
            list.Add(_finallyOp);
        }
        return list;
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        TypeCheckChildren(visitor, contextInfo);
        if (_finallyOp is not null)
        {
            var tc = visitor.Configuration.GetTypeChecker(false);
            var check = tc.StaticTypeCheck(
                _finallyOp.ChildExpression, SequenceType.EmptySequence,
                () => new RoleDiagnostic(RoleDiagnostic.Subexpression, "try/finally", 0), visitor);
            SetFinallyExpression(check);
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        OptimizeChildren(visitor, contextInfo);
        var e = ParentExpression;
        while (e is not null)
        {
            if (e is LetExpression let && ExpressionTool.DependsOnVariable(TryExpr, [let]))
            {
                let.NeedsEagerEvaluation = true;
            }
            e = e.ParentExpression;
        }
        return this;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod;

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is TryCatch t && t._tryOp.ChildExpression.IsEqual(_tryOp.ChildExpression) &&
        t._catchClauses.SequenceEqual(_catchClauses);

    /// <inheritdoc/>
    protected override int ComputeHashCode()
    {
        var h = 0x636b12a0;
        for (var i = 0; i < _catchClauses.Count; i++)
        {
            h ^= _catchClauses[i].GetHashCode() << i;
        }
        return h + _tryOp.ChildExpression.GetHashCode();
    }

    /// <inheritdoc/>
    /// <remarks>As in the Java, the copy has no <c>finally</c> expression.</remarks>
    public override Expression Copy(RebindingMap rebindings)
    {
        var t2 = new TryCatch(_tryOp.ChildExpression.Copy(rebindings));
        foreach (var clause in _catchClauses)
        {
            t2.AddCatchExpression(clause.NameTest, clause.CatchOp.ChildExpression.Copy(rebindings));
        }
        t2.RollbackOutput = RollbackOutput;
        ExpressionTool.CopyLocationInfo(this, t2);
        return t2;
    }

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => MakeElaborator().ElaborateForItem()(context);

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => MakeElaborator().ElaborateForPull()(context);

    /// <inheritdoc/>
    public override string ExpressionName => "tryCatch";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new TryCatchElaborator();

    /// <summary>A <c>catch</c> clause: the error codes it catches, and its expression.</summary>
    public sealed class CatchClause : IEquatable<CatchClause>
    {
        /// <summary>Creates the clause.</summary>
        /// <param name="catchOp">The operand holding the <c>catch</c> expression.</param>
        /// <param name="nameTest">The error codes it catches.</param>
        public CatchClause(Operand catchOp, IQNameTest nameTest)
        {
            CatchOp = catchOp;
            NameTest = nameTest;
        }

        /// <summary>The operand holding the <c>catch</c> expression.</summary>
        public Operand CatchOp { get; }

        /// <summary>The error codes it catches.</summary>
        public IQNameTest NameTest { get; }

        /// <inheritdoc/>
        public bool Equals(CatchClause? other) =>
            other is not null && ReferenceEquals(CatchOp, other.CatchOp) && Equals(NameTest, other.NameTest);

        /// <inheritdoc/>
        public override bool Equals(object? obj) => Equals(obj as CatchClause);

        /// <inheritdoc/>
        public override int GetHashCode() =>
            System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(CatchOp) * 31 + NameTest.GetHashCode();
    }

    // Finds the catch clause for an error, or null if it isn't caught. A global error (one in
    // evaluating a global variable) is never caught, and stops being global.
    private static CatchClause? FindCatchClause(TryCatch expr, XPathException err)
    {
        if (err.IsGlobalError)
        {
            err.IsGlobalError = false;
        }
        else if (err is not XPathException.StackOverflow)
        {
            var code = err.ErrorCodeQName ?? new StructuredQName("saxon", NamespaceUri.Saxon, "XXXX9999");
            foreach (var clause in expr._catchClauses)
            {
                if (clause.NameTest.Matches(code))
                {
                    return clause;
                }
            }
        }
        return null;
    }

    private static void EvaluateFinally(ISequenceEvaluator? finallyEval, IXPathContext context)
    {
        if (finallyEval is not null)
        {
            var f = finallyEval.Evaluate(context);
            if (f.Head() is not null)
            {
                throw new XPathException("The 'finally' expression must evaluate to ()", "XQTY0153");
            }
        }
    }

    private sealed class TryCatchElaborator : PullElaborator
    {
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (TryCatch)Expression;
            var tryEval = expr.TryExpr.MakeElaborator().Eagerly();
            var finallyEval = expr._finallyOp?.ChildExpression.MakeElaborator().Eagerly();
            return context =>
            {
                var c1 = context.NewContext();
                ISequence result;
                object? checkpoint = null;
                if (c1.Controller!.IsTracing)
                {
                    checkpoint = c1.Controller.TraceListener!.Checkpoint();
                }
                try
                {
                    try
                    {
                        // Evaluate the try expression eagerly, to flush out any errors.
                        result = tryEval.Evaluate(c1);
                        // check for xsl:break within xsl:try - test iterate-035
                        if (c1.GetTailCallInfo() is Instruct.BreakInstr breakInTry)
                        {
                            breakInTry.MarkContext(context);
                        }
                    }
                    catch (XPathException err)
                    {
                        var clause = FindCatchClause(expr, err);
                        if (clause is null)
                        {
                            err.HasBeenReported = false;
                            throw;
                        }
                        if (checkpoint is not null)
                        {
                            context.Controller!.TraceListener!.Recover(checkpoint, err);
                        }
                        var c2 = context.NewContext();
                        c2.SetCurrentException(err);
                        var v = ExpressionTool.EagerEvaluate(clause.CatchOp.ChildExpression, c2);
                        // check for xsl:break within xsl:catch - test iterate-036
                        if (c2.GetTailCallInfo() is Instruct.BreakInstr breakInCatch)
                        {
                            breakInCatch.MarkContext(context);
                        }
                        // As in the Java, the finally expression is evaluated here and again below.
                        finallyEval?.Evaluate(context);
                        return v.Iterate();
                    }
                }
                finally
                {
                    EvaluateFinally(finallyEval, context);
                }
                return result.Iterate();
            };
        }

        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (TryCatch)Expression;
            var tryEval = expr.TryExpr.MakeElaborator().Eagerly();
            var finallyEval = expr._finallyOp?.ChildExpression.MakeElaborator().Eagerly();
            return context =>
            {
                var c1 = context.NewMinorContext();
                IItem? result;
                try
                {
                    try
                    {
                        result = tryEval.Evaluate(c1).Head();
                    }
                    catch (XPathException err)
                    {
                        var clause = FindCatchClause(expr, err);
                        if (clause is null)
                        {
                            err.HasBeenReported = false;
                            throw;
                        }
                        var c2 = context.NewContext();
                        c2.SetCurrentException(err);
                        var resultItem = clause.CatchOp.ChildExpression.EvaluateItem(c2);
                        // As in the Java, the finally expression is evaluated here and again below.
                        finallyEval?.Evaluate(context);
                        return resultItem;
                    }
                }
                finally
                {
                    EvaluateFinally(finallyEval, context);
                }
                return result;
            };
        }
    }
}
