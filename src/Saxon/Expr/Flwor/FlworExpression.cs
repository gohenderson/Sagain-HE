// Ported from net/sf/saxon/expr/flwor/FLWORExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Flwor;

/// <summary>
/// An XQuery FLWOR expression: a list of clauses (<c>for</c>, <c>let</c>, <c>where</c>,
/// <c>order by</c>, <c>group by</c>, <c>count</c>, windows) and a return clause. It is evaluated
/// as a pipeline of tuple streams, one for each clause (Java's <c>FLWORExpression</c>).
/// </summary>
/// <remarks>
/// Not ported: <c>process</c> (push evaluation goes through the elaborator, as for every
/// expression in the port), <c>returnPushEvaluator</c> and <c>getReturnPushEvaluator</c> (kept
/// for Saxon-EE's bytecode; the push elaborator holds the return clause's evaluator).
/// </remarks>
internal class FlworExpression : Expression
{
    private static readonly OperandRole SingleReturn = new(0, OperandUsage.Transmission, SequenceType.AnySequence);
    private static readonly OperandRole RepeatedReturn = new(OperandRole.HigherOrder, OperandUsage.Transmission, SequenceType.AnySequence);

    private List<Clause> _clauses = [];
    private Operand? _returnClauseOp;

    /// <summary>Sets the clauses and the return clause.</summary>
    /// <param name="clauses">The clauses, in order.</param>
    /// <param name="returnClause">The return clause.</param>
    public void Init(List<Clause> clauses, Expression returnClause)
    {
        _clauses = clauses ?? throw new ArgumentNullException(nameof(clauses));
        var looping = false;
        foreach (var c in clauses)
        {
            if (IsLoopingClause(c))
            {
                looping = true;
                break;
            }
        }
        _returnClauseOp = new Operand(this, returnClause, looping ? RepeatedReturn : SingleReturn);
    }

    /// <summary>The clauses, in order.</summary>
    public IList<Clause> ClauseList => _clauses;

    /// <summary>Whether a clause can give more tuples than it reads (for, group by and window clauses).</summary>
    /// <param name="c">The clause.</param>
    public static bool IsLoopingClause(Clause c) =>
        (c ?? throw new ArgumentNullException(nameof(c))).ClauseKey is Clause.ClauseName.For or Clause.ClauseName.GroupBy or Clause.ClauseName.Window;

    /// <summary>
    /// Adds a trace clause after each clause, from the code injector, and passes the return
    /// clause to it; does nothing if there are trace clauses already.
    /// </summary>
    /// <param name="injector">The code injector, or null.</param>
    public void InjectCode(ICodeInjector? injector)
    {
        if (injector is null)
        {
            return;
        }
        foreach (var clause in _clauses)
        {
            if (clause is TraceClause)
            {
                return;
            }
        }
        var expandedList = new List<Clause>(_clauses.Count * 2) { _clauses[0] };
        for (var i = 1; i < _clauses.Count; i++)
        {
            var extraClause = injector.InjectClause(this, _clauses[i - 1]);
            if (extraClause is not null)
            {
                expandedList.Add(extraClause);
            }
            expandedList.Add(_clauses[i]);
        }
        var extra = injector.InjectClause(this, _clauses[_clauses.Count - 1]);
        if (extra is not null)
        {
            expandedList.Add(extra);
        }
        _clauses = expandedList;
        ReturnClauseOp.ChildExpression = ExpressionTool.InjectCode(ReturnClauseOp.ChildExpression, injector);
    }

    /// <summary>The return clause.</summary>
    public Expression ReturnClause => ReturnClauseOp.ChildExpression;

    private Operand ReturnClauseOp => _returnClauseOp ?? throw new InvalidOperationException("The FLWOR expression has no return clause");

    /// <inheritdoc/>
    public override bool HasVariableBinding(IBinding binding)
    {
        foreach (var c in _clauses)
        {
            if (ClauseHasBinding(c, binding))
            {
                return true;
            }
        }
        return false;
    }

    private static bool ClauseHasBinding(Clause c, IBinding binding)
    {
        foreach (var b in c.RangeVariables)
        {
            if (ReferenceEquals(b, binding))
            {
                return true;
            }
        }
        return false;
    }

    /// <inheritdoc/>
    public override bool AllowExtractingCommonSubexpressions => false;

    /// <inheritdoc/>
    public override Expression Simplify()
    {
        foreach (var c in _clauses)
        {
            c.ProcessOperands(op => op.ChildExpression = op.ChildExpression.Simplify());
        }
        ReturnClauseOp.ChildExpression = ReturnClause.Simplify();
        return this;
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        for (var i = 0; i < _clauses.Count; i++)
        {
            _clauses[i].ProcessOperands(op => op.TypeCheck(visitor, contextInfo));
            _clauses[i].TypeCheck(visitor, contextInfo);
            foreach (var b in _clauses[i].RangeVariables)
            {
                var references = new List<VariableReference>();
                for (var j = i; j < _clauses.Count; j++)
                {
                    _clauses[j].GatherVariableReferences(visitor, b, references);
                }
                ExpressionTool.GatherVariableReferences(ReturnClause, b, references);
                _clauses[i].RefineVariableType(visitor, references, ReturnClause);
            }
        }
        ReturnClauseOp.TypeCheck(visitor, contextInfo);
        return this;
    }

    /// <inheritdoc/>
    public override bool ImplementsStaticTypeCheck
    {
        get
        {
            foreach (var c in _clauses)
            {
                switch (c.ClauseKey)
                {
                    case Clause.ClauseName.Let:
                    case Clause.ClauseName.Where:
                        continue;
                    default:
                        return false;
                }
            }
            return true;
        }
    }

    /// <inheritdoc/>
    public override Expression StaticTypeCheck(SequenceType req, bool backwardsCompatible,
        Func<RoleDiagnostic> roleSupplier, ExpressionVisitor visitor)
    {
        var tc = (visitor ?? throw new ArgumentNullException(nameof(visitor))).Configuration.GetTypeChecker(backwardsCompatible);
        ReturnClauseOp.ChildExpression = tc.StaticTypeCheck(ReturnClause, req, roleSupplier, visitor);
        return this;
    }

    /// <inheritdoc/>
    public override IItemType ItemType => ReturnClause.ItemType;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.AllowsZeroOrMore;

    /// <inheritdoc/>
    public override int ComputeDependencies() => base.ComputeDependencies() | StaticProperty.DependsOnOwnRangeVariables;

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands()
    {
        var list = new List<Operand>(5);
        foreach (var c in _clauses)
        {
            c.ProcessOperands(list.Add);
        }
        list.Add(ReturnClauseOp);
        return list;
    }

    /// <inheritdoc/>
    public override bool IsUpdatingExpression => ReturnClause.IsUpdatingExpression;

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod | ProcessMethod;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        if (rebindings is null)
        {
            throw new ArgumentNullException(nameof(rebindings));
        }
        var newClauses = new List<Clause>();
        var f2 = new FlworExpression();
        foreach (var c in _clauses)
        {
            var c2 = c.Copy(f2, rebindings);
            c2.Location = c.Location;
            c2.IsRepeated = c.IsRepeated;
            var oldBindings = c.RangeVariables;
            var newBindings = c2.RangeVariables;
            for (var i = 0; i < oldBindings.Length; i++)
            {
                rebindings.Put(oldBindings[i], newBindings[i]);
            }
            newClauses.Add(c2);
        }
        f2.Init(newClauses, ReturnClause.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, f2);
        return f2;
    }

    /// <inheritdoc/>
    public override Expression Unordered(bool retainAllNodes, bool forStreaming)
    {
        foreach (var c in _clauses)
        {
            if (c is ForClause fc && fc.PositionVariable is null)
            {
                fc.Sequence = fc.Sequence.Unordered(retainAllNodes, forStreaming);
            }
        }
        ReturnClauseOp.ChildExpression = ReturnClause.Unordered(retainAllNodes, forStreaming);
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var opt = visitor.ObtainOptimizer();
        var options = opt.OptimizerOptions;
        foreach (var c in _clauses)
        {
            c.ProcessOperands(op => op.Optimize(visitor, contextInfo));
            c.Optimize(visitor, contextInfo);
        }
        ReturnClauseOp.ChildExpression = ReturnClause.Optimize(visitor, contextInfo);

        if (_clauses.Count == 1)
        {
            var c = _clauses[0];
            if (c is LetClause || (c is ForClause fc && fc.PositionVariable is null))
            {
                return RewriteForOrLet(visitor, contextInfo);
            }
        }

        if (options.IsSet(OptimizerOptions.InlineVariables))
        {
            bool tryAgain;
            var changed = false;
            do
            {
                tryAgain = false;
                foreach (var c in _clauses)
                {
                    if (c.ClauseKey == Clause.ClauseName.Let && ((LetClause)c).Sequence is not Instruct.TraceExpression)
                    {
                        var lc = (LetClause)c;
                        if (!ExpressionTool.DependsOnVariable(this, [lc.RangeVariable]))
                        {
                            _clauses.Remove(c);
                            opt.Trace("Removed unused variable " + lc.RangeVariable.VariableQName.DisplayName, this);
                            tryAgain = true;
                            break;
                        }
                        var suppressInlining = false;
                        foreach (var c2 in _clauses)
                        {
                            if (c2.ContainsNonInlineableVariableReference(lc.RangeVariable))
                            {
                                suppressInlining = true;
                                break;
                            }
                        }
                        if (!suppressInlining)
                        {
                            var oneRef = lc.RangeVariable.NominalReferenceCount == 1;
                            var simpleSeq = lc.Sequence is VariableReference or Literal;
                            if (oneRef || simpleSeq)
                            {
                                ExpressionTool.ReplaceVariableReferences(this, lc.RangeVariable, lc.Sequence, true);
                                _clauses.Remove(c);
                                opt.Trace("Inlined variable " + lc.RangeVariable.VariableQName.DisplayName, this);
                                if (_clauses.Count == 0)
                                {
                                    return ReturnClause;
                                }
                                tryAgain = true;
                                break;
                            }
                        }
                    }
                }
                changed |= tryAgain;
            }
            while (tryAgain);

            // If changed, removes any trace clauses left next to each other.
            if (changed)
            {
                for (var i = _clauses.Count - 1; i >= 1; i--)
                {
                    if (_clauses[i].ClauseKey == Clause.ClauseName.Trace && _clauses[i - 1].ClauseKey == Clause.ClauseName.Trace)
                    {
                        _clauses.RemoveAt(i);
                    }
                }
            }
        }

        var depends = false;
        foreach (var w in _clauses)
        {
            if (w is WhereClause wc && w.IsRepeated && ExpressionTool.DependsOnFocus(wc.Predicate))
            {
                depends = true;
                break;
            }
        }
        if (depends && contextInfo is not null)
        {
            var expr1 = opt.TryToFactorOutDot(this, contextInfo.ItemType);
            if (expr1 is null || ReferenceEquals(expr1, this))
            {
                return this;
            }
            ResetLocalStaticProperties();
            return expr1.Optimize(visitor, contextInfo);
        }

        var expr2 = RewriteWhereClause(visitor, contextInfo);
        if (expr2 is not null && !ReferenceEquals(expr2, this))
        {
            return expr2.Optimize(visitor, contextInfo!);
        }

        var allForOrLetExpr = true;
        foreach (var c in _clauses)
        {
            if (c is ForClause fc)
            {
                if (fc.PositionVariable is not null)
                {
                    allForOrLetExpr = false;
                    break;
                }
            }
            else if (c is not LetClause)
            {
                allForOrLetExpr = false;
                break;
            }
        }
        if (allForOrLetExpr)
        {
            return RewriteForOrLet(visitor, contextInfo!);
        }
        return this;
    }

    // Moves each term of each where clause to just after the clause that binds the last
    // variable it depends on, or into a for clause's sequence as a predicate.
    private FlworExpression? RewriteWhereClause(ExpressionVisitor visitor, ContextItemStaticInfo? contextItemType)
    {
        var whereIndex = 0;
        var whereList = new List<(WhereClause WhereClause, int WhereIndex)>();
        foreach (var c in _clauses)
        {
            if (c is WhereClause wc)
            {
                whereList.Add((wc, _clauses.Count - whereIndex));
            }
            whereIndex++;
        }
        if (whereList.Count == 0)
        {
            return null;
        }
        while (whereList.Count > 0)
        {
            var whereClause = whereList[0].WhereClause;
            whereIndex = whereList[0].WhereIndex;
            var condition = whereClause.Predicate;
            var list = new List<Expression>(5);
            BooleanExpression.ListAndComponents(condition, list);
            for (var i = list.Count - 1; i >= 0; i--)
            {
                var term = list[i];
                for (var c = _clauses.Count - whereIndex - 1; c >= 0; c--)
                {
                    var clause = _clauses[c];
                    IBinding[] bindingList = clause.RangeVariables;
                    if (ExpressionTool.DependsOnVariable(term, bindingList) || clause.ClauseKey == Clause.ClauseName.Count)
                    {
                        var removedExpr = list[i];
                        list.RemoveAt(i);
                        if (list.Count == 0)
                        {
                            _clauses.RemoveAt(_clauses.Count - whereIndex);
                        }
                        else
                        {
                            whereClause.Predicate = MakeAndCondition(list);
                        }
                        if (clause is ForClause fc && !fc.IsAllowingEmpty)
                        {
                            var added = fc.AddPredicate(this, visitor, contextItemType, term);
                            if (!added)
                            {
                                _clauses.Insert(c + 1, new WhereClause(this, removedExpr) { Location = clause.Location });
                            }
                        }
                        else
                        {
                            _clauses.Insert(c + 1, new WhereClause(this, term) { Location = clause.Location });
                        }
                        break;
                    }
                }
                if (list.Count - 1 == i)
                {
                    list.RemoveAt(i);
                    if (list.Count == 0)
                    {
                        _clauses.RemoveAt(_clauses.Count - whereIndex);
                    }
                    else
                    {
                        whereClause.Predicate = MakeAndCondition(list);
                    }
                    _clauses.Insert(0, new WhereClause(this, term) { Location = condition.Location });
                }
            }
            whereList.RemoveAt(0);
        }
        return this;
    }

    private static Expression MakeAndCondition(List<Expression> list) =>
        list.Count == 1 ? list[0] : new AndExpression(list[0], MakeAndCondition(list.GetRange(1, list.Count - 1)));

    // Rewrites a FLWOR expression of for clauses (without position variables) and let clauses
    // as nested for and let expressions.
    private Expression RewriteForOrLet(ExpressionVisitor visitor, ContextItemStaticInfo contextItemType)
    {
        var action = ReturnClause;
        // (The Java finds the module's code injector here, but no longer uses it.)
        for (var i = _clauses.Count - 1; i >= 0; i--)
        {
            if (_clauses[i] is ForClause forClause)
            {
                ForExpression forExpr = forClause.IsAllowingEmpty ? new OuterForExpression() : new ForExpression();
                forExpr.SetLocation(forClause.Location);
                forExpr.SetRetainedStaticContext(RetainedStaticContext);
                forExpr.Action = action;
                forExpr.Sequence = forClause.Sequence;
                forExpr.VariableQName = forClause.RangeVariable.VariableQName;
                forExpr.RequiredType = forClause.RangeVariable.RequiredType;
                ExpressionTool.RebindVariableReferences(action, forClause.RangeVariable, forExpr);
                action = forExpr;
            }
            else
            {
                var letClause = (LetClause)_clauses[i];
                var letExpr = new LetExpression();
                letExpr.SetLocation(letClause.Location);
                letExpr.SetRetainedStaticContext(RetainedStaticContext);
                letExpr.Action = action;
                letExpr.Sequence = letClause.Sequence;
                letExpr.VariableQName = letClause.RangeVariable.VariableQName;
                letExpr.RequiredType = letClause.RangeVariable.RequiredType;
                if (letClause.RangeVariable.IsIndexedVariable)
                {
                    letExpr.SetIndexedVariable();
                }
                ExpressionTool.RebindVariableReferences(action, letClause.RangeVariable, letExpr);
                action = letExpr;
            }
        }
        action = action.TypeCheck(visitor, contextItemType);
        action = action.Optimize(visitor, contextItemType);
        return action;
    }

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => MakeElaborator().ElaborateForPull()(context);

    /// <inheritdoc/>
    public override string ExpressionName => "FLWOR";

    /// <inheritdoc/>
    public override string ToShortString() => _clauses[0].ToShortString() + " ... return " + ReturnClause.ToShortString();

    /// <inheritdoc/>
    public override string ToString()
    {
        var sb = new StringBuilder(64);
        foreach (var c in _clauses)
        {
            sb.Append(c).Append(' ');
        }
        sb.Append(" return ").Append(ReturnClause);
        return sb.ToString();
    }

    /// <summary>
    /// Whether a variable is referenced inside a loop: whether a looping clause comes between
    /// the clause that binds it (or the start, for a variable bound outside) and the last
    /// clause that refers to it.
    /// </summary>
    /// <param name="binding">The variable.</param>
    public bool HasLoopingVariableReference(IBinding binding)
    {
        var bindingClause = -1;
        for (var i = 0; i < _clauses.Count; i++)
        {
            if (ClauseHasBinding(_clauses[i], binding))
            {
                bindingClause = i;
                break;
            }
        }
        if (bindingClause < 0)
        {
            bindingClause = 0;
        }
        var lastReferencingClause = _clauses.Count; // the return clause
        if (!ExpressionTool.DependsOnVariable(ReturnClause, [binding]))
        {
            var found = false;
            for (var i = _clauses.Count - 1; i >= 0; i--)
            {
                _clauses[i].ProcessOperands(op =>
                {
                    if (!found && ExpressionTool.DependsOnVariable(op.ChildExpression, [binding]))
                    {
                        found = true;
                    }
                });
                if (found)
                {
                    lastReferencingClause = i;
                    break;
                }
            }
        }
        for (var i = lastReferencingClause - 1; i >= bindingClause; i--)
        {
            if (IsLoopingClause(_clauses[i]))
            {
                return true;
            }
        }
        return false;
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new FlworElaborator();

    // Evaluates the expression by chaining the clauses' tuple streams and running the return
    // clause for each tuple: in pull mode from the first clause, in push mode from the last.
    private sealed class FlworElaborator : PullElaborator
    {
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (FlworExpression)Expression;
            var returnPush = expr.ReturnClause.MakeElaborator().ElaborateForPush();
            return (output, context) =>
            {
                TuplePush destination = new ReturnClausePush(output, returnPush);
                for (var i = expr._clauses.Count - 1; i >= 0; i--)
                {
                    destination = expr._clauses[i].GetPushStream(destination, output, context);
                }
                destination.ProcessTuple(context);
                destination.Close();
                return null;
            };
        }

        public override PullEvaluator ElaborateForPull()
        {
            var expr = (FlworExpression)Expression;
            var returnPull = expr.ReturnClause.MakeElaborator().ElaborateForPull();
            return context =>
            {
                TuplePull stream = new SingularityPull();
                foreach (var c in expr._clauses)
                {
                    stream = c.GetPullStream(stream, context);
                }
                return new ReturnClauseIterator(stream, returnPull, context);
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("FLWOR", this);
        foreach (var c in _clauses)
        {
            c.Explain(output);
        }
        output.StartSubsidiaryElement("return");
        ReturnClause.Export(output);
        output.EndSubsidiaryElement();
        output.EndElement();
    }
}
