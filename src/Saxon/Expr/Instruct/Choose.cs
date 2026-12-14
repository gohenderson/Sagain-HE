// Ported from net/sf/saxon/expr/instruct/Choose.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Elab;
using Saxon.Expr.Parser;
using Saxon.Functions;
using Saxon.Om;
using Saxon.Trace;
using Saxon.Trans;
using Saxon.Tree.Iter;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Expr.Instruct;

/// <summary>
/// A conditional: XPath's <c>if (c) then a else b</c>, or XSLT's <c>xsl:choose</c> and
/// <c>xsl:if</c>. The conditions are tested in turn, and the action of the first that's true is
/// evaluated; if none is, the result is empty. An <c>else</c> or <c>xsl:otherwise</c> is a
/// condition of <c>true()</c>.
/// </summary>
/// <remarks>
/// Not ported: update evaluation (the elaborator has no <c>elaborateForUpdate</c>), XQuery
/// Update's <c>checkForUpdatingSubexpressions</c>, schema checking of content, export and
/// streaming (Saxon-EE). Constant folding is controlled by the
/// static context's optimizer options. The Java's
/// <c>XmlProcessingException</c> wrapper for errors isn't needed:
/// <see cref="ErrorExpression"/> takes the error itself.
/// </remarks>
public class Choose : Instruction, IConditionalInstruction
{
    private readonly Operand[] _conditionOps;
    private readonly Operand[] _actionOps;
    private bool _isInstruction;

    /// <summary>The operand role of an action: transmitted, in a choice group.</summary>
    public static readonly OperandRole ChoiceAction =
        new(OperandRole.InChoiceGroup, OperandUsage.Transmission, SequenceType.AnySequence);

    /// <summary>Creates the conditional.</summary>
    /// <param name="conditions">The conditions.</param>
    /// <param name="actions">The corresponding actions (as many as the conditions).</param>
    public Choose(Expression[] conditions, Expression[] actions)
    {
        if (conditions is null)
        {
            throw new ArgumentNullException(nameof(conditions));
        }
        if (actions is null)
        {
            throw new ArgumentNullException(nameof(actions));
        }
        if (conditions.Length != actions.Length)
        {
            throw new ArgumentException("There must be as many actions as conditions", nameof(actions));
        }
        _conditionOps = new Operand[conditions.Length];
        for (var i = 0; i < conditions.Length; i++)
        {
            _conditionOps[i] = new Operand(this, conditions[i], OperandRole.Inspect);
        }
        _actionOps = new Operand[actions.Length];
        for (var i = 0; i < actions.Length; i++)
        {
            _actionOps[i] = new Operand(this, actions[i], ChoiceAction);
        }
    }

    /// <summary>Makes <c>if (condition) then thenExp else elseExp</c>.</summary>
    /// <param name="condition">The condition.</param>
    /// <param name="thenExp">The <c>then</c> branch.</param>
    /// <param name="elseExp">The <c>else</c> branch.</param>
    public static Expression MakeConditional(Expression condition, Expression thenExp, Expression elseExp)
    {
        if (Literal.IsEmptySequence(elseExp))
        {
            return new Choose([condition], [thenExp]);
        }
        return new Choose([condition, Literal.MakeLiteral(BooleanValue.True, condition)], [thenExp, elseExp]);
    }

    /// <summary>Makes <c>if (condition) then thenExp else ()</c>.</summary>
    /// <param name="condition">The condition.</param>
    /// <param name="thenExp">The <c>then</c> branch.</param>
    public static Expression MakeConditional(Expression condition, Expression thenExp) =>
        new Choose([condition], [thenExp]);

    /// <summary>Sets whether this is an XSLT instruction rather than an XPath expression.</summary>
    /// <param name="inst">True for an instruction.</param>
    public void SetInstruction(bool inst) => _isInstruction = inst;

    /// <inheritdoc/>
    public override bool IsInstruction => _isInstruction;

    /// <summary>The number of branches.</summary>
    public int Size => _conditionOps.Length;

    /// <summary>Whether an expression is a conditional with one branch.</summary>
    /// <param name="exp">The expression.</param>
    public static bool IsSingleBranchChoice(Expression exp) => exp is Choose { Size: 1 };

    /// <summary>Whether an expression is one of the actions.</summary>
    /// <param name="child">The expression.</param>
    public bool IsActionOperand(Expression child)
    {
        foreach (var actionOp in _actionOps)
        {
            if (ReferenceEquals(actionOp.ChildExpression, child))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>A condition.</summary>
    /// <param name="i">The branch, from 0.</param>
    public Expression GetCondition(int i) => _conditionOps[i].ChildExpression;

    /// <summary>Replaces a condition.</summary>
    /// <param name="i">The branch, from 0.</param>
    /// <param name="condition">The new condition.</param>
    public void SetCondition(int i, Expression condition) => _conditionOps[i].ChildExpression = condition;

    /// <summary>The condition operands.</summary>
    public IEnumerable<Operand> Conditions() => _conditionOps;

    /// <summary>An action operand.</summary>
    /// <param name="i">The branch, from 0.</param>
    public Operand GetActionOperand(int i) => _actionOps[i];

    /// <summary>An action.</summary>
    /// <param name="i">The branch, from 0.</param>
    public Expression GetAction(int i) => _actionOps[i].ChildExpression;

    /// <summary>Replaces an action.</summary>
    /// <param name="i">The branch, from 0.</param>
    /// <param name="action">The new action.</param>
    public void SetAction(int i, Expression action) => _actionOps[i].ChildExpression = action;

    /// <summary>The action operands.</summary>
    public IEnumerable<Operand> Actions() => _actionOps;

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands()
    {
        // The Java's ConcatenatingIterable over the conditions, then the actions.
        foreach (var o in _conditionOps)
        {
            yield return o;
        }
        foreach (var o in _actionOps)
        {
            yield return o;
        }
    }

    /// <inheritdoc/>
    public override bool AllowExtractingCommonSubexpressions => false;

    /// <summary>Wraps each action in an atomizer.</summary>
    public void AtomizeActions()
    {
        for (var i = 0; i < Size; i++)
        {
            SetAction(i, Atomizer.MakeAtomizer(GetAction(i), null));
        }
    }

    /// <inheritdoc/>
    public override int InstructionNameCode => Size == 1 ? StandardNames.XslIf : StandardNames.XslChoose;

    /// <inheritdoc/>
    public override Expression Simplify()
    {
        for (var i = 0; i < Size; i++)
        {
            SetCondition(i, GetCondition(i).Simplify());
            try
            {
                SetAction(i, GetAction(i).Simplify());
            }
            catch (XPathException err)
            {
                // mustn't throw the error unless the branch is actually selected, unless it's a type error
                if (err.IsTypeError)
                {
                    throw;
                }
                SetAction(i, new ErrorExpression(err));
            }
        }
        return this;
    }

    private Expression RemoveRedundantBranches(ExpressionVisitor visitor)
    {
        var result = RemoveRedundantBranches0(visitor);
        if (result != this)
        {
            ExpressionTool.CopyLocationInfo(this, result);
        }
        return result;
    }

    private Expression RemoveRedundantBranches0(ExpressionVisitor visitor)
    {
        // Eliminate a redundant if (false)
        var compress = false;
        for (var i = 0; i < Size; i++)
        {
            if (GetCondition(i) is Literal)
            {
                compress = true;
                break;
            }
        }
        var count = Size;
        if (compress)
        {
            var conditions = new List<Expression>(count);
            var actions = new List<Expression>(count);
            for (var i = 0; i < count; i++)
            {
                var condition = GetCondition(i);
                if (!Literal.HasEffectiveBooleanValue(condition, false))
                {
                    conditions.Add(condition);
                    actions.Add(GetAction(i));
                }
                if (Literal.HasEffectiveBooleanValue(condition, true))
                {
                    break;
                }
            }
            if (conditions.Count == 0)
            {
                var lit = Literal.MakeEmptySequence();
                ExpressionTool.CopyLocationInfo(this, lit);
                return lit;
            }
            if (conditions.Count == 1 && Literal.HasEffectiveBooleanValue(conditions[0], true))
            {
                return actions[0];
            }
            if (conditions.Count != count)
            {
                var result = new Choose(conditions.ToArray(), actions.ToArray());
                result.SetRetainedStaticContext(RetainedStaticContext);
                return result;
            }
        }
        // See if the only condition left is: if (true) then x else ()
        if (Size == 1 && Literal.HasEffectiveBooleanValue(GetCondition(0), true))
        {
            return GetAction(0);
        }
        // Eliminate a redundant <xsl:otherwise/> or "when (test) then ()"
        if (Literal.IsEmptySequence(GetAction(Size - 1)))
        {
            if (Size == 1)
            {
                var lit = Literal.MakeEmptySequence();
                ExpressionTool.CopyLocationInfo(this, lit);
                return lit;
            }
            var conditions = new Expression[count - 1];
            var actions = new Expression[count - 1];
            for (var i = 0; i < count - 1; i++)
            {
                conditions[i] = GetCondition(i);
                actions[i] = GetAction(i);
            }
            return new Choose(conditions, actions);
        }
        // Flatten an "else if"
        if (Literal.HasEffectiveBooleanValue(GetCondition(count - 1), true) && GetAction(count - 1) is Choose choose2)
        {
            var newLen = count + choose2.Size - 1;
            var c2 = new Expression[newLen];
            var a2 = new Expression[newLen];
            for (var i = 0; i < count - 1; i++)
            {
                c2[i] = GetCondition(i);
                a2[i] = GetAction(i);
            }
            for (var i = 0; i < choose2.Size; i++)
            {
                c2[i + count - 1] = choose2.GetCondition(i);
                a2[i + count - 1] = choose2.GetAction(i);
            }
            return new Choose(c2, a2);
        }
        // Rewrite "if (EXP) then true() else false()" as boolean(EXP)
        if (count == 2 &&
            Literal.IsConstantBoolean(GetAction(0), true) &&
            Literal.IsConstantBoolean(GetAction(1), false) &&
            Literal.HasEffectiveBooleanValue(GetCondition(1), true))
        {
            var th = visitor.Configuration.TypeHierarchy;
            if (th.IsSubType(GetCondition(0).ItemType, BuiltInAtomicType.Boolean) &&
                GetCondition(0).Cardinality == StaticProperty.ExactlyOne)
            {
                return GetCondition(0);
            }
            return SystemFunction.MakeCall("boolean", RetainedStaticContext!, GetCondition(0));
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        for (var i = 0; i < Size; i++)
        {
            _conditionOps[i].TypeCheck(visitor, contextInfo);
            TypeChecker.EbvTypeCheck(GetCondition(i), visitor);
        }
        // Check each action branch against the expected type: it matters with tail recursion not
        // to wrap a tail call in a type check just because another branch needs one.
        for (var i = 0; i < Size; i++)
        {
            if (Literal.HasEffectiveBooleanValue(GetCondition(i), false))
            {
                // No checking if the condition is statically false: it could give spurious warnings (bug 4537)
                continue;
            }
            try
            {
                _actionOps[i].TypeCheck(visitor, contextInfo);
            }
            catch (XPathException err)
            {
                var e2 = err.MaybeWithLocation(Location).MaybeWithFailingExpression(GetAction(i));
                // mustn't throw the error unless the branch is selected, unless it's a static or type error
                if (e2.IsStaticError)
                {
                    throw e2;
                }
                if (e2.IsTypeError)
                {
                    // Be lenient with an "empty" else branch, or one that will never be executed
                    // (as with a typeswitch whose condition tests the type).
                    if (Literal.IsEmptySequence(GetAction(i)) || Literal.HasEffectiveBooleanValue(GetCondition(i), false))
                    {
                        SetAction(i, new ErrorExpression(e2));
                    }
                    else
                    {
                        throw e2;
                    }
                }
                else
                {
                    SetAction(i, new ErrorExpression(e2));
                }
            }
            if (Literal.HasEffectiveBooleanValue(GetCondition(i), true))
            {
                break;
            }
        }
        if (visitor.StaticContext.OptimizerOptions.IsSet(OptimizerOptions.ConstantFolding))
        {
            var reduced = RemoveRedundantBranches(visitor);
            return reduced != this ? reduced.TypeCheck(visitor, contextInfo) : reduced;
        }
        return this;
    }

    /// <inheritdoc/>
    public override bool ImplementsStaticTypeCheck => true;

    /// <inheritdoc/>
    public override Expression StaticTypeCheck(SequenceType req, bool backwardsCompatible,
                                               Func<RoleDiagnostic> roleSupplier, ExpressionVisitor visitor)
    {
        if (req is null)
        {
            throw new ArgumentNullException(nameof(req));
        }
        if (roleSupplier is null)
        {
            throw new ArgumentNullException(nameof(roleSupplier));
        }
        var count = Size;
        var tc = Configuration.GetTypeChecker(backwardsCompatible);
        for (var i = 0; i < count; i++)
        {
            try
            {
                SetAction(i, tc.StaticTypeCheck(GetAction(i), req, roleSupplier, visitor));
            }
            catch (XPathException err)
            {
                if (err.IsStaticError)
                {
                    throw;
                }
                var ee = new ErrorExpression(err);
                ExpressionTool.CopyLocationInfo(GetAction(i), ee);
                SetAction(i, ee);
            }
        }
        // If the last condition isn't true(), consider the fall-through case, which returns an empty sequence
        if (!Literal.HasEffectiveBooleanValue(GetCondition(count - 1), true) &&
            !Value.Cardinality.AllowsZero(req.Cardinality))
        {
            var c = new Expression[count + 1];
            var a = new Expression[count + 1];
            for (var i = 0; i < count; i++)
            {
                c[i] = GetCondition(i);
                a[i] = GetAction(i);
            }
            c[count] = Literal.MakeLiteral(BooleanValue.True, this);
            var cond = count == 1 ? "The condition is not" : "None of the conditions is";
            var role = roleSupplier();
            var message = "Conditional expression: " + cond + " satisfied, so an empty sequence is returned, " +
                          "but this is not allowed as the " + role.Message;
            var errExp = new ErrorExpression(message, role.ErrorCode, true);
            ExpressionTool.CopyLocationInfo(this, errExp);
            a[count] = errExp;
            return new Choose(c, a);
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var count = Size;
        for (var i = 0; i < count; i++)
        {
            _conditionOps[i].Optimize(visitor, contextInfo);
            var ebv = BooleanFn.RewriteEffectiveBooleanValue(GetCondition(i), visitor, contextInfo);
            if (ebv is not null && ebv != GetCondition(i))
            {
                SetCondition(i, ebv);
            }
            if (GetCondition(i) is Literal { GroundedValue: not BooleanValue } lit)
            {
                bool b;
                try
                {
                    b = lit.GroundedValue.EffectiveBooleanValue();
                }
                catch (XPathException err)
                {
                    throw err.WithLocation(Location);
                }
                SetCondition(i, Literal.MakeLiteral(BooleanValue.Get(b), this));
            }
        }
        for (var i = 0; i < count; i++)
        {
            if (Literal.HasEffectiveBooleanValue(GetCondition(i), false))
            {
                // Don't optimize code that won't be executed (bug 4537)
                continue;
            }
            try
            {
                _actionOps[i].Optimize(visitor, contextInfo);
            }
            catch (XPathException err)
            {
                // mustn't throw the error unless the branch is selected, unless it's a type error
                if (err.IsTypeError && !visitor.IsInliningFunctions)
                {
                    throw;
                }
                var ee = new ErrorExpression(err);
                ExpressionTool.CopyLocationInfo(_actionOps[i].ChildExpression, ee);
                SetAction(i, ee);
            }
            if (GetAction(i) is ErrorExpression { IsTypeError: true } errorAction &&
                !Literal.IsConstantBoolean(GetCondition(i), false) &&
                !Literal.IsConstantBoolean(GetCondition(i), true))
            {
                // Bug 3933: avoid the warning for an implicit xsl:otherwise branch (constant condition = true)
                visitor.IssueWarning("Branch " + (i + 1) + " of conditional will fail with a type error if executed. " +
                                     errorAction.Message, "SXWN9027", GetAction(i).Location);
            }
            if (Literal.HasEffectiveBooleanValue(GetCondition(i), true))
            {
                // Don't optimize later branches that won't be executed (bug 4537)
                break;
            }
        }
        if (count == 0)
        {
            return Literal.MakeEmptySequence();
        }
        if (visitor.StaticContext.OptimizerOptions.IsSet(OptimizerOptions.ConstantFolding))
        {
            var e = RemoveRedundantBranches(visitor);
            return e is Choose c ? visitor.ObtainOptimizer().TrySwitch(c, visitor) : e;
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var count = Size;
        var c2 = new Expression[count];
        var a2 = new Expression[count];
        for (var c = 0; c < count; c++)
        {
            c2[c] = GetCondition(c).Copy(rebindings);
            a2[c] = GetAction(c).Copy(rebindings);
        }
        var ch2 = new Choose(c2, a2);
        ExpressionTool.CopyLocationInfo(this, ch2);
        ch2.SetInstruction(IsInstruction);
        return ch2;
    }

    /// <inheritdoc/>
    public override bool IsUpdatingExpression
    {
        get
        {
            foreach (var o in _actionOps)
            {
                if (o.ChildExpression.IsUpdatingExpression)
                {
                    return true;
                }
            }
            return false;
        }
    }

    /// <inheritdoc/>
    public override bool IsVacuousExpression
    {
        get
        {
            // The Choose is vacuous if all branches are vacuous
            foreach (var action in _actionOps)
            {
                if (!action.ChildExpression.IsVacuousExpression)
                {
                    return false;
                }
            }
            return true;
        }
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod()
    {
        var m = ProcessMethod | IterateMethod | WatchMethod;
        if (!Value.Cardinality.AllowsMany(Cardinality))
        {
            m |= EvaluateMethod;
        }
        return m;
    }

    /// <inheritdoc/>
    public override IItemType ItemType
    {
        get
        {
            var th = Configuration.TypeHierarchy;
            var type = GetAction(0).ItemType;
            for (var i = 1; i < Size; i++)
            {
                type = SaxonType.GetCommonSuperType(type, GetAction(i).ItemType, th);
            }
            return type;
        }
    }

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType)
    {
        if (IsInstruction)
        {
            return base.GetStaticUType(contextItemType);
        }
        var type = GetAction(0).GetStaticUType(contextItemType);
        for (var i = 1; i < Size; i++)
        {
            type = type.Union(GetAction(i).GetStaticUType(contextItemType));
        }
        return type;
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality()
    {
        var card = 0;
        var includesTrue = false;
        for (var i = 0; i < Size; i++)
        {
            card = Value.Cardinality.Union(card, GetAction(i).Cardinality);
            if (Literal.HasEffectiveBooleanValue(GetCondition(i), true))
            {
                includesTrue = true;
            }
        }
        if (!includesTrue)
        {
            card = Value.Cardinality.Union(card, StaticProperty.AllowsZero);
        }
        return card;
    }

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties()
    {
        var props = GetAction(0).SpecialProperties;
        for (var i = 1; i < Size; i++)
        {
            props &= GetAction(i).SpecialProperties;
        }
        return props;
    }

    /// <inheritdoc/>
    public sealed override bool MayCreateNewNodes
    {
        get
        {
            foreach (var action in _actionOps)
            {
                var props = action.ChildExpression.SpecialProperties;
                if ((props & StaticProperty.NoNodesNewlyCreated) == 0)
                {
                    return true;
                }
            }
            return false;
        }
    }

    /// <inheritdoc/>
    public override Expression Unordered(bool retainAllNodes, bool forStreaming)
    {
        for (var i = 0; i < Size; i++)
        {
            SetAction(i, GetAction(i).Unordered(retainAllNodes, forStreaming));
        }
        return this;
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        var sb = new System.Text.StringBuilder(64);
        sb.Append("if (");
        for (var i = 0; i < Size; i++)
        {
            sb.Append(GetCondition(i)).Append(") then (").Append(GetAction(i));
            sb.Append(i == Size - 1 ? ")" : ") else if (");
        }
        return sb.ToString();
    }

    /// <inheritdoc/>
    public override string ToShortString() => "if(" + GetCondition(0).ToShortString() + ") then ... else ...";

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => MakeElaborator().ElaborateForItem()(context);

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => MakeElaborator().ElaborateForPull()(context);

    /// <inheritdoc/>
    public override string ExpressionName => "choose";

    /// <inheritdoc/>
    public override int MarkTailFunctionCalls(StructuredQName qName, int arity)
    {
        var result = UserFunctionCall.NotTailCall;
        foreach (var action in _actionOps)
        {
            result = Math.Max(result, action.ChildExpression.MarkTailFunctionCalls(qName, arity));
        }
        return result;
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new ChooseExprElaborator();

    /// <summary>The evaluators of the conditions.</summary>
    public BooleanEvaluator[] GetConditionEvaluators() => ((ChooseExprElaborator)MakeElaborator()).MakeConditionEvaluators(this);

    /// <summary>The elaborator for a <see cref="Choose"/>.</summary>
    /// <remarks>
    /// The Java has unrolled cases for up to four branches; the port uses the general loop, which
    /// behaves the same.
    /// </remarks>
    internal class ChooseExprElaborator : PullElaborator
    {
        private readonly object _lock = new();
        private BooleanEvaluator[]? _conditions;

        /// <summary>The condition evaluators, if made.</summary>
        public BooleanEvaluator[]? ConditionEvaluators => _conditions;

        /// <summary>Makes the condition evaluators, once.</summary>
        /// <param name="expr">The conditional.</param>
        public BooleanEvaluator[] MakeConditionEvaluators(Choose expr)
        {
            if (expr is null)
            {
                throw new ArgumentNullException(nameof(expr));
            }
            lock (_lock)
            {
                if (_conditions is null)
                {
                    var conditions = new BooleanEvaluator[expr.Size];
                    for (var i = 0; i < expr.Size; i++)
                    {
                        conditions[i] = expr.GetCondition(i).MakeElaborator().ElaborateForBoolean();
                    }
                    _conditions = conditions;
                }
                return _conditions;
            }
        }

        /// <inheritdoc/>
        public override ISequenceEvaluator Eagerly()
        {
            var expr = (Choose)Expression;
            var count = expr.Size;
            var conditions = MakeConditionEvaluators(expr);
            var actions = new ISequenceEvaluator[count];
            for (var i = 0; i < count; i++)
            {
                actions[i] = expr.GetAction(i).MakeElaborator().Eagerly();
            }
            return new EagerChooseEvaluator(conditions, actions);
        }

        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (Choose)Expression;
            var count = expr.Size;
            var actions = new PullEvaluator[count];
            var conditions = MakeConditionEvaluators(expr);
            for (var i = 0; i < count; i++)
            {
                actions[i] = expr.GetAction(i).MakeElaborator().ElaborateForPull();
            }
            return context =>
            {
                for (var i = 0; i < count; i++)
                {
                    if (conditions[i](context))
                    {
                        return actions[i](context);
                    }
                }
                return EmptyIterator.Instance;
            };
        }

        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (Choose)Expression;
            var count = expr.Size;
            var actions = new ItemEvaluator[count];
            var conditions = MakeConditionEvaluators(expr);
            for (var i = 0; i < count; i++)
            {
                actions[i] = expr.GetAction(i).MakeElaborator().ElaborateForItem();
            }
            return context =>
            {
                for (var i = 0; i < count; i++)
                {
                    if (conditions[i](context))
                    {
                        return actions[i](context);
                    }
                }
                return null;
            };
        }

        /// <inheritdoc/>
        /// <remarks>The chosen action's tail call, if any, is returned to the caller.</remarks>
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (Choose)Expression;
            var count = expr.Size;
            var conditions = MakeConditionEvaluators(expr);
            var actions = new PushEvaluator[count];
            for (var i = 0; i < count; i++)
            {
                actions[i] = expr.GetAction(i).MakeElaborator().ElaborateForPush();
            }
            return (output, context) =>
            {
                for (var i = 0; i < count; i++)
                {
                    if (conditions[i](context))
                    {
                        return actions[i](output, context);
                    }
                }
                return null;
            };
        }
    }

    private sealed class EagerChooseEvaluator : ISequenceEvaluator
    {
        private readonly BooleanEvaluator[] _conditions;
        private readonly ISequenceEvaluator[] _actions;

        public EagerChooseEvaluator(BooleanEvaluator[] conditions, ISequenceEvaluator[] actions)
        {
            _conditions = conditions;
            _actions = actions;
        }

        public ISequence Evaluate(IXPathContext context)
        {
            for (var i = 0; i < _conditions.Length; i++)
            {
                if (_conditions[i](context))
                {
                    return _actions[i].Evaluate(context);
                }
            }
            return EmptySequence.Instance;
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("choose", this);
        for (var i = 0; i < Size; i++)
        {
            GetCondition(i).Export(output);
            GetAction(i).Export(output);
        }
        output.EndElement();
    }
}
