// Ported from net/sf/saxon/expr/LetExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// A <c>let</c> expression: binds a variable to a value and evaluates an action with it in scope.
/// (XPath's <c>for</c> and <c>let</c> expressions are compiled to <see cref="ForExpression"/> and
/// this; the parser makes a chain of these for a <c>let</c> with several variables.)
/// </summary>
/// <remarks>
/// <para>Not ported yet: push evaluation. Not ported: update evaluation (XQuery Update) and
/// <c>checkPermittedContents</c> (schema-aware).</para>
/// <para>Indexed variables (an optimization) use eager evaluation until indexing is ported.</para>
/// </remarks>
internal class LetExpression : Assignation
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

    /// <inheritdoc/>
    public override int MarkTailFunctionCalls(StructuredQName qName, int arity) => Action.MarkTailFunctionCalls(qName, arity);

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

    /// <summary>
    /// Optimizes the expression: removes the variable if it isn't used, inlines it if it's a
    /// constant or used once outside a loop, and optimizes the sequence and the action.
    /// </summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">What is known about the context item.</param>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var opt = visitor.ObtainOptimizer();

        // if this is a construct of the form "let $j := EXP return $j" replace it with EXP
        // Remarkably, people do write this, and it can also be produced by previous rewrites
        // Note that type checks will already have been added to the sequence expression
        if (Action is VariableReference avr && ReferenceEquals(avr.Binding, this) &&
            !ExpressionTool.ChangesXsltContext(Sequence))
        {
            SequenceOp.Optimize(visitor, contextInfo);
            opt.Trace("Eliminated trivial variable " + VariableName, Sequence);
            return Sequence;
        }

        if (Sequence is Literal && opt.IsOptionSet(OptimizerOptions.InlineVariables))
        {
            // inline the variable: replace all references by the constant value
            // This relies on the fact that optimizing the action part will cause any references to be inlined
            opt.Trace("Inlined constant variable " + VariableName, Sequence);
            ReplaceVariable(Sequence);
            return Action.Optimize(visitor, contextInfo);
        }

        // if this is an XSLT construct of the form <xsl:variable>text</xsl:variable>, try to replace
        // it by <xsl:variable select="..."/>. This can be done if all the references to the variable use
        // its value as a string (rather than, say, as a node or as a boolean)
        if (Sequence is Instruct.DocumentInstr { IsTextOnly: true } doc)
        {
            // Ensure the list of references is accurate
            VerifyReferences();
            // Check whether all uses of the variable are atomized or stringified
            if (AllReferencesAreFlattened())
            {
                var stringValueExpression = doc.GetStringValueExpression();
                stringValueExpression = stringValueExpression.TypeCheck(visitor, contextInfo);
                Sequence = stringValueExpression;
                RequiredType = SequenceType.SingleUntypedAtomic;
                AdoptChildExpression(Sequence);
                RefineTypeInformation(RequiredType.PrimaryType, RequiredType.Cardinality, null, 0, this);
            }
        }

        // If the initializing expression has (potential) side-effects, prevent optimizations such as elimination
        // of unused variables
        if (Sequence.HasSpecialProperty(StaticProperty.HasSideEffects))
        {
            _needsEagerEvaluation = true;
        }

        // Removal of redundant variables, and inlining of variables that are only used once, depends on accurate
        // knowledge of all references to the variable. The problem is that obtaining this knowledge can be expensive:
        // see bug 2707. On the other hand, failing to do these optimizations is not fatal. So the general approach
        // is that we limit the time spent discovering the information, and we don't do the optimization unless
        // it is safe.

        // Typically on entry to optimize(), the typeCheck() method has already been called, and this has set up
        // a list of references. First we examine this list of references and remove any that are "dead", that is
        // they no longer have this LetExpression as an ancestor in the expression tree. This function also checks
        // whether any of these references are known to be in a loop, and returns true if so.
        HasLoopingReference |= RemoveDeadReferences();

        if (!_needsEagerEvaluation)
        {
            // If there are less than two references, and none is in a loop, then there is potential
            // for optimization. But we now need to be absolutely sure that we have an accurate list
            // of references.
            var considerRemoval = (ReferenceList is { Count: < 2 } || Sequence is VariableReference) &&
                                  !IsIndexedVariable && !HasLoopingReference && !_needsEagerEvaluation;
            if (considerRemoval)
            {
                VerifyReferences();
                // At this point the list of references is either accurate, or null
                considerRemoval = ReferenceList is not null;
            }
            var references = ReferenceList;

            if (considerRemoval && references!.Count == 0)
            {
                // variable is not used - no need to evaluate it
                ActionOp.Optimize(visitor, contextInfo);
                opt.Trace("Eliminated unused variable " + VariableName, Action);
                return Action;
            }

            // Don't inline context-dependent variables in a streamable template. See strmode011.
            // The reason for this is that a variable <xsl:variable><xsl:copy-of select="."/></xsl:variable>
            // can be evaluated in streaming mode, but an arbitrary expression using copy() inline can't (e.g.
            // if it appears in a path expression or as an operand of an arithmetic expression)
            if (considerRemoval && references!.Count == 1 && ExpressionTool.DependsOnFocus(Sequence))
            {
                if (visitor.IsOptimizeForStreaming)
                {
                    considerRemoval = false;
                }
                // Disallow inlining if the focus of the variable reference differs from the containing binding.
                Expression child = references[0];
                var parent = child.ParentExpression;
                while (parent is not null && parent != this)
                {
                    var operand = ExpressionTool.FindOperand(parent, child)!;
                    if (!operand.HasSameFocus)
                    {
                        considerRemoval = false;
                        break;
                    }
                    child = parent;
                    parent = child.ParentExpression;
                }
            }

            if (considerRemoval && references!.Count == 1)
            {
                if (ExpressionTool.ChangesXsltContext(Sequence))
                {
                    // Don't inline variables whose initializer might contain a call to xsl:result-document
                    considerRemoval = false;
                }
                else if ((Sequence.Dependencies & StaticProperty.DependsOnCurrentGroup) != 0)
                {
                    // Don't inline variables that depend on current-group() or current-grouping-key()
                    considerRemoval = false;
                }
                else if (references[0].IsInLoop)
                {
                    // Don't inline variables where the variable reference is evaluated repeatedly
                    considerRemoval = false;
                }
            }

            if (considerRemoval && (references!.Count == 1 || Sequence is Literal || Sequence is VariableReference) &&
                opt.IsOptionSet(OptimizerOptions.InlineVariables))
            {
                InlineReferences();
                opt.Trace("Inlined references to $" + VariableName, Action);
                ReferenceList = null;
                return Action.Optimize(visitor, contextInfo);
            }
        }

        var tries = 0;
        while (tries++ < 5)
        {
            var seq0 = Sequence;
            SequenceOp.Optimize(visitor, contextInfo);
            if (Sequence is Literal && !IsIndexedVariable && opt.IsOptionSet(OptimizerOptions.InlineVariables))
            {
                return Optimize(visitor, contextInfo);
            }
            if (seq0 == Sequence)
            {
                break;
            }
        }

        tries = 0;
        while (tries++ < 5)
        {
            var act0 = Action;
            ActionOp.Optimize(visitor, contextInfo);
            if (act0 == Action)
            {
                break;
            }
            if (!IsIndexedVariable && !_needsEagerEvaluation)
            {
                VerifyReferences();
                var references = ReferenceList;
                if (references is { Count: < 2 })
                {
                    if (references.Count == 0)
                    {
                        // We may have removed references to the variable; try again at eliminating this expression.
                        HasLoopingReference = false;
                        return Optimize(visitor, contextInfo);
                    }
                    // there is one remaining reference; try again at inlining if it's not in a loop
                    if (!references[0].IsInLoop)
                    {
                        return Optimize(visitor, contextInfo);
                    }
                }
            }
        }

        // Don't use lazy evaluation for a variable that is referenced inside the "try" part of a contained try catch (XSLT3 test try-031)
        return this;
    }

    private void InlineReferences()
    {
        // Note that the list of references might include references that are no longer reachable on the tree.
        // We therefore take no action if (a) the parent of the reference is null, or (b) the reference is
        // not found among the children of its parent.
        foreach (var reference in ReferenceList!)
        {
            var parent = reference.ParentExpression;
            if (parent is not null)
            {
                var o = ExpressionTool.FindOperand(parent, reference);
                if (o is not null)
                {
                    o.ChildExpression = Sequence.Copy(new RebindingMap());
                }
                ExpressionTool.ResetStaticProperties(parent);
            }
        }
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

    /// <summary>Gives a trace listener the variable's name.</summary>
    /// <param name="consumer">Takes each property.</param>
    public override void GatherProperties(Action<string, object?> consumer) =>
        (consumer ?? throw new ArgumentNullException(nameof(consumer)))("name", VariableQName);

    /// <summary>Sets how the variable is evaluated.</summary>
    /// <param name="evaluator">The evaluator.</param>
    public void SetEvaluator(ISequenceEvaluator evaluator) => _evaluator = evaluator;

    /// <inheritdoc/>
    public override double Cost => Sequence.Cost + Action.Cost;

    // Whether every reference to the variable uses its value by atomizing it or taking its string
    // value (not, say, by testing whether a node exists or taking its effective boolean value).
    // False may mean "not known".
    private bool AllReferencesAreFlattened()
    {
        if (ReferenceList is { } references)
        {
            foreach (var r in references)
            {
                if (!r.IsFlattened)
                {
                    return false;
                }
            }
            return true;
        }
        return false;
    }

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
        var savedOutputState = context.TemporaryOutputState;
        context.TemporaryOutputState = StandardNames.XslVariable;
        var result = _evaluator.Evaluate(context);
        context.TemporaryOutputState = savedOutputState;
        return result;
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
        let.SetObjectName(ObjectName);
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
                var savedOutputState = context.TemporaryOutputState;
                context.TemporaryOutputState = StandardNames.XslVariable;
                setter(context);
                context.TemporaryOutputState = savedOutputState;
                return actionPull(context);
            };
        }

        /// <inheritdoc/>
        /// <remarks>
        /// The action is pushed, not pulled, so that what it writes keeps its options, such as
        /// disabled output escaping.
        /// </remarks>
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (LetExpression)Expression;
            var setter = SetAllVariables(expr, out var finalAction);
            var actionPush = finalAction.MakeElaborator().ElaborateForPush();
            return (output, context) =>
            {
                var savedOutputState = context.TemporaryOutputState;
                context.TemporaryOutputState = StandardNames.XslVariable;
                setter(context);
                context.TemporaryOutputState = savedOutputState;
                return actionPush(output, context);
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
                var savedOutputState = context.TemporaryOutputState;
                context.TemporaryOutputState = StandardNames.XslVariable;
                setter(context);
                context.TemporaryOutputState = savedOutputState;
                return actionEval(context);
            };
        }
    }

    private sealed class EagerLocalVariableEvaluator(int slot, ISequenceEvaluator selectEval, ISequenceEvaluator actionEval)
        : ISequenceEvaluator
    {
        public ISequence Evaluate(IXPathContext context)
        {
            var savedOutputState = context.TemporaryOutputState;
            context.TemporaryOutputState = StandardNames.XslVariable;
            var value = selectEval.Evaluate(context);
            context.SetLocalVariable(slot, value);
            context.TemporaryOutputState = savedOutputState;
            return actionEval.Evaluate(context).Materialize();
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("let", this);
        output.EmitAttribute("var", VariableQName);
        if (!ReferenceEquals(RequiredType, SequenceType.AnySequence))
        {
            output.EmitAttribute("as", RequiredType.ToAlphaCode());
        }
        if (IsIndexedVariable)
        {
            output.EmitAttribute("indexable", "true");
        }
        output.EmitAttribute("slot", LocalSlotNumber);
        if (_needsEagerEvaluation || _needsLazyEvaluation)
        {
            output.EmitAttribute("flags", (_needsEagerEvaluation ? "e" : "") + (_needsLazyEvaluation ? "l" : ""));
        }
        Sequence.Export(output);
        Action.Export(output);
        output.EndElement();
    }
}
