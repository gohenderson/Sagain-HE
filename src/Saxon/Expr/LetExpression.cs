// Ported from net/sf/saxon/expr/LetExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Elab;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Expr;

/// <summary>
/// A <c>let</c> expression: binds a variable to a value and evaluates an action with it in scope.
/// (XPath's <c>for</c> and <c>let</c> expressions are compiled to <see cref="ForExpression"/> and
/// this; the parser makes a chain of these for a <c>let</c> with several variables.)
/// </summary>
/// <remarks>
/// <para>Not yet ported: <see cref="Optimize"/> (it optimizes the children only, as the
/// optimizer isn't ported yet: no variable inlining or elimination), push and update evaluation,
/// <c>checkPermittedContents</c>, <c>markTailFunctionCalls</c>, <c>gatherProperties</c> and
/// export.</para>
/// <para>The Java sets the "temporary output state" around evaluating the variable, for XSLT's
/// rules on <c>xsl:result-document</c>; that state isn't ported, as XSLT isn't.</para>
/// <para>Indexed variables (an optimization) use eager evaluation until indexing is ported.</para>
/// </remarks>
public class LetExpression : Assignation
{
    private ISequenceEvaluator? _evaluator;
    private bool _needsEagerEvaluation;
    private bool _needsLazyEvaluation;
    private bool _isInstruction;

    /// <summary>Creates a let expression; set its variable, sequence and action afterwards.</summary>
    public LetExpression()
    {
    }

    /// <summary>Marks the expression as an instruction (an <c>xsl:variable</c>).</summary>
    /// <param name="inst">Whether it is one.</param>
    public void SetInstruction(bool inst) => _isInstruction = inst;

    /// <inheritdoc/>
    public override bool IsInstruction => _isInstruction;

    /// <inheritdoc/>
    public override string ExpressionName => "let";

    /// <summary>Whether the variable must be evaluated eagerly (lazy evaluation, if also needed, wins).</summary>
    public bool NeedsEagerEvaluation
    {
        get => _needsEagerEvaluation;
        set => _needsEagerEvaluation = value;
    }

    /// <summary>Whether the variable must be evaluated lazily (setting it turns off eager evaluation).</summary>
    public bool NeedsLazyEvaluation
    {
        get => _needsLazyEvaluation;
        set
        {
            if (value && _needsEagerEvaluation)
            {
                _needsEagerEvaluation = false; // Bug 2903: lazy evaluation wins
            }
            _needsLazyEvaluation = value;
        }
    }

    /// <inheritdoc/>
    public override bool SupportsLazyEvaluation() => !_needsEagerEvaluation;

    /// <inheritdoc/>
    public override bool IsLiftable(bool forStreaming) => base.IsLiftable(forStreaming) && !_needsEagerEvaluation;

    /// <inheritdoc/>
    public override void ResetLocalStaticProperties()
    {
        base.ResetLocalStaticProperties();
        ReferenceList = []; // bug 3233
    }

    /// <summary>
    /// Type-checks the sequence against the variable's declared type, tells the references what
    /// is known about the value, then type-checks the action.
    /// </summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">What is known about the context item.</param>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        SequenceOp.TypeCheck(visitor, contextInfo);

        RoleDiagnostic Role() => new(RoleDiagnostic.Variable, VariableQName.DisplayName, 0);
        if (visitor.StaticContext.XPathVersion >= 40)
        {
            var tc = visitor.Configuration.GetTypeChecker(false);
            Sequence = tc.StaticTypeCheck(Sequence, RequiredType, Role, visitor);
        }
        else
        {
            Sequence = TypeChecker.StrictTypeCheck(Sequence, RequiredType, Role, visitor.StaticContext);
        }

        var actualItemType = Sequence.ItemType;
        RefineTypeInformation(actualItemType, Sequence.Cardinality,
                              Sequence is Literal literal ? literal.GroundedValue : null,
                              Sequence.SpecialProperties, this);

        ActionOp.TypeCheck(visitor, contextInfo);
        return this;
    }

    /// <inheritdoc/>
    public override bool ImplementsStaticTypeCheck => true;

    /// <summary>Checks the action (whose value is the result) against a required type.</summary>
    /// <param name="req">The required type.</param>
    /// <param name="backwardsCompatible">Whether XPath 1.0 compatibility mode is on.</param>
    /// <param name="roleSupplier">Describes the expression's role.</param>
    /// <param name="visitor">The expression visitor.</param>
    public override Expression StaticTypeCheck(SequenceType req, bool backwardsCompatible,
                                               Func<RoleDiagnostic> roleSupplier, ExpressionVisitor visitor)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var tc = visitor.Configuration.GetTypeChecker(backwardsCompatible);
        Action = tc.StaticTypeCheck(Action, req, roleSupplier, visitor);
        return this;
    }

    /// <summary>Optimizes the sequence and the action (the Java's variable inlining and elimination aren't ported yet).</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">What is known about the context item.</param>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (Sequence.HasSpecialProperty(StaticProperty.HasSideEffects))
        {
            _needsEagerEvaluation = true;
        }
        HasLoopingReference |= RemoveDeadReferences();
        SequenceOp.Optimize(visitor, contextInfo);
        ActionOp.Optimize(visitor, contextInfo);
        return this;
    }

    /// <summary>Chooses how the variable is evaluated: eagerly, lazily, or by learning which is better.</summary>
    public void SetEvaluator()
    {
        if (IsIndexedVariable || _needsEagerEvaluation || !Sequence.SupportsLazyEvaluation())
        {
            _evaluator = Sequence.MakeElaborator().Eagerly();
        }
        else if (_needsLazyEvaluation)
        {
            _evaluator = Sequence.MakeElaborator().Lazily(NominalReferenceCount > 1, _needsLazyEvaluation);
        }
        else if (_evaluator is null)
        {
            _evaluator = LearningEvaluator.MakeLearningEvaluator(
                Sequence, Sequence.MakeElaborator().Lazily(NominalReferenceCount > 1, false));
        }
    }

    /// <inheritdoc/>
    public override double Cost => Sequence.Cost + Action.Cost;

    /// <inheritdoc/>
    public override bool IsVacuousExpression => Action.IsVacuousExpression;

    /// <inheritdoc/>
    public override int GetImplementationMethod() => Action.GetImplementationMethod();

    /// <summary>Binds the variable (and those of any directly nested lets), then iterates over the action.</summary>
    /// <param name="context">The dynamic context.</param>
    public override ISequenceIterator Iterate(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var let = this;
        while (true)
        {
            var val = let.Eval(context);
            context.SetLocalVariable(let.LocalSlotNumber, val);
            if (let.Action is LetExpression next)
            {
                let = next;
            }
            else
            {
                break;
            }
        }
        return let.Action.Iterate(context);
    }

    /// <summary>Evaluates the variable's value.</summary>
    /// <param name="context">The dynamic context.</param>
    public ISequence Eval(IXPathContext context)
    {
        if (_evaluator is null)
        {
            _evaluator = _needsEagerEvaluation
                ? Sequence.MakeElaborator().Eagerly()
                : LearningEvaluator.MakeLearningEvaluator(
                    Sequence, Sequence.MakeElaborator().Lazily(NominalReferenceCount > 1, false));
        }
        return _evaluator.Evaluate(context);
    }

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => MakeElaborator().ElaborateForItem()(context);

    /// <summary>Binds the variable (and those of any directly nested lets), then gets the action's effective boolean value.</summary>
    /// <param name="context">The dynamic context.</param>
    public override bool EffectiveBooleanValue(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var let = this;
        while (true)
        {
            var val = let.Eval(context);
            context.SetLocalVariable(let.LocalSlotNumber, val);
            if (let.Action is LetExpression next)
            {
                let = next;
            }
            else
            {
                break;
            }
        }
        return let.Action.EffectiveBooleanValue(context);
    }

    /// <inheritdoc/>
    public override IItemType ItemType => Action.ItemType;

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) =>
        IsInstruction ? UType.Any : Action.GetStaticUType(contextItemType);

    /// <inheritdoc/>
    protected override int ComputeCardinality() => Action.Cardinality;

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties()
    {
        var props = Action.SpecialProperties;
        var seqProps = Sequence.SpecialProperties;
        if ((seqProps & StaticProperty.NoNodesNewlyCreated) == 0)
        {
            props &= ~StaticProperty.NoNodesNewlyCreated;
        }
        return props;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        if (rebindings is null)
        {
            throw new ArgumentNullException(nameof(rebindings));
        }
        var let = new LetExpression();
        rebindings.Put(this, let);
        let.IsIndexedVariable = IsIndexedVariable;
        let.HasLoopingReference = HasLoopingReference;
        let.NeedsEagerEvaluation = _needsEagerEvaluation;
        let.NeedsLazyEvaluation = _needsLazyEvaluation;
        let.ObjectName = ObjectName;
        let.DeclaredType = DeclaredType;
        let.Sequence = Sequence.Copy(rebindings);
        let.SetInstruction(IsInstruction);
        ExpressionTool.CopyLocationInfo(this, let);
        var newAction = Action.Copy(rebindings);
        let.Action = newAction;
        return let;
    }

    /// <inheritdoc/>
    public override string ToString() =>
        "let $" + VariableEQName + " := " + Sequence + " return " + ExpressionTool.Parenthesize(Action);

    /// <inheritdoc/>
    public override string ToShortString() => "let $" + VariableName + " := ...";

    /// <summary>The evaluator for the variable's value, once chosen.</summary>
    public ISequenceEvaluator? Evaluator
    {
        get => _evaluator;
        set => _evaluator = value;
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new LetExprElaborator();

    /// <summary>
    /// Evaluates a let expression: sets the variables of the let and of any directly nested lets,
    /// then evaluates the innermost action.
    /// </summary>
    public class LetExprElaborator : PullElaborator
    {
        private static ISequenceEvaluator MakeSequenceEvaluator(LetExpression let)
        {
            if (let._evaluator is not null)
            {
                return let._evaluator;
            }
            let.SetEvaluator();
            return let._evaluator!;
        }

        private static Action<IXPathContext> SetAllVariables(LetExpression start, out Expression finalAction)
        {
            var setters = new List<LetExpression> { start };
            var next = start.Action;
            while (next is LetExpression nextLet)
            {
                setters.Add(nextLet);
                next = nextLet.Action;
            }
            finalAction = next;
            var evaluators = new ISequenceEvaluator[setters.Count];
            var slots = new int[setters.Count];
            for (var i = 0; i < setters.Count; i++)
            {
                evaluators[i] = MakeSequenceEvaluator(setters[i]);
                slots[i] = setters[i].LocalSlotNumber;
            }
            // The Java unrolls this for one to four variables; a loop does the same.
            return context =>
            {
                for (var i = 0; i < slots.Length; i++)
                {
                    context.SetLocalVariable(slots[i], evaluators[i].Evaluate(context));
                }
            };
        }

        /// <inheritdoc/>
        public override ISequenceEvaluator Eagerly()
        {
            var expr = (LetExpression)Expression;
            if (expr._needsLazyEvaluation)
            {
                return Lazily(true, true);
            }
            var selectEval = expr.Sequence.MakeElaborator().Eagerly();
            var actionEval = expr.Action.MakeElaborator().Eagerly();
            var slot = expr.LocalSlotNumber;
            return new EagerLocalVariableEvaluator(slot, selectEval, actionEval);
        }

        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (LetExpression)Expression;
            var setter = SetAllVariables(expr, out var finalAction);
            var actionPull = finalAction.MakeElaborator().ElaborateForPull();
            return context =>
            {
                setter(context);
                return actionPull(context);
            };
        }

        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (LetExpression)Expression;
            var setter = SetAllVariables(expr, out var finalAction);
            var actionEval = finalAction.MakeElaborator().ElaborateForItem();
            return context =>
            {
                setter(context);
                return actionEval(context);
            };
        }
    }

    private sealed class EagerLocalVariableEvaluator(int slot, ISequenceEvaluator selectEval, ISequenceEvaluator actionEval)
        : ISequenceEvaluator
    {
        public ISequence Evaluate(IXPathContext context)
        {
            var value = selectEval.Evaluate(context);
            context.SetLocalVariable(slot, value);
            return actionEval.Evaluate(context).Materialize();
        }
    }
}
