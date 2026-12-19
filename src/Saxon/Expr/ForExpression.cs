// Ported from net/sf/saxon/expr/ForExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Flwor;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// A <c>for</c> expression: evaluates its action once for each item of its sequence, with the
/// range variable bound to the item, and concatenates the results.
/// </summary>
/// <remarks>
/// Not ported: <c>process</c> (push evaluation goes through the elaborator, as for every
/// expression in the port), update evaluation (XQuery Update) and
/// <c>checkPermittedContents</c> (schema-aware).
/// </remarks>
internal class ForExpression : Assignation
{
    private int _actionCardinality = StaticProperty.AllowsMany;

    /// <summary>Creates a for expression; set its variable, sequence and action afterwards.</summary>
    public ForExpression()
    {
    }

    /// <inheritdoc/>
    public override string ExpressionName => "for";

    /// <summary>
    /// Marks tail calls in the action, which is possible only when the sequence has at most one
    /// item (as when XPath, which had no <c>let</c>, uses <c>for</c> for it).
    /// </summary>
    /// <param name="qName">The name of the function whose body this is.</param>
    /// <param name="arity">Its arity.</param>
    public override int MarkTailFunctionCalls(StructuredQName qName, int arity) =>
        !Value.Cardinality.AllowsMany(Sequence.Cardinality)
            ? Action.MarkTailFunctionCalls(qName, arity)
            : UserFunctionCall.NotTailCall;

    /// <summary>The position variable (<c>at $p</c>, XPath 4.0), or null.</summary>
    public LocalVariableBinding? PositionVariable { get; set; }

    /// <inheritdoc/>
    public override bool HasVariableBinding(IBinding binding) =>
        ReferenceEquals(this, binding) || ReferenceEquals(PositionVariable, binding);

    /// <inheritdoc/>
    public override int RequiredSlots => PositionVariable is null ? 1 : 2;

    /// <summary>The range variable's slot number (the position variable, if any, takes the next one).</summary>
    public override int SlotNumber
    {
        get => LocalSlotNumber;
        set
        {
            LocalSlotNumber = value;
            if (PositionVariable is not null)
            {
                PositionVariable.SlotNumber = value + 1;
            }
        }
    }

    /// <summary>
    /// Type-checks the sequence (against the variable's declared type, if any) and the action,
    /// returning the empty sequence if either is empty.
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
        if (Literal.IsEmptySequence(Sequence) && this is not Flwor.OuterForExpression)
        {
            return Sequence;
        }

        if (DeclaredType is not null)
        {
            // Check that the sequence is a sequence of items of the variable's type.
            var decl = DeclaredType;
            var sequenceType = SequenceType.MakeZeroOrMore(decl.PrimaryType);
            RoleDiagnostic Role() => new(RoleDiagnostic.Variable, VariableQName.DisplayName, 0);
            if (visitor.StaticContext.XPathVersion < 40)
            {
                Sequence = TypeChecker.StrictTypeCheck(Sequence, sequenceType, Role, visitor.StaticContext);
            }
            else
            {
                var tc = visitor.Configuration.GetTypeChecker(false);
                Sequence = tc.StaticTypeCheck(Sequence, sequenceType, Role, visitor);
            }
            var actualItemType = Sequence.ItemType;
            RefineTypeInformation(actualItemType, RangeVariableCardinality, null, Sequence.SpecialProperties, this);
        }

        if (Literal.IsEmptySequence(Action))
        {
            return Action;
        }
        ActionOp.TypeCheck(visitor, contextInfo);
        _actionCardinality = Action.Cardinality;
        return this;
    }

    /// <summary>The cardinality of the range variable (one item).</summary>
    protected virtual int RangeVariableCardinality => StaticProperty.ExactlyOne;

    /// <summary>
    /// Optimizes the expression: promotes a where clause, merges <c>for $b in a/b return $b/c</c>
    /// into a path, drops <c>for $x in E return $x</c>, and makes a <c>let</c> of a singleton.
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

        // Try to promote any WHERE clause appearing immediately within the FOR expression
        if (Choose.IsSingleBranchChoice(Action))
        {
            ActionOp.Optimize(visitor, contextInfo);
        }

        var p = PromoteWhereClause();
        if (p is not null)
        {
            opt.Trace("Promoted where clause in for $" + VariableName, p);
            return p.Optimize(visitor, contextInfo);
        }

        var seq0 = Sequence;
        SequenceOp.Optimize(visitor, contextInfo);
        if (!ReferenceEquals(seq0, Sequence))
        {
            // if it changed, re-optimize
            return Optimize(visitor, contextInfo);
        }

        if (Literal.IsEmptySequence(Sequence) && this is not Flwor.OuterForExpression)
        {
            return Sequence;
        }

        var act0 = Action;
        ActionOp.Optimize(visitor, contextInfo);
        if (!ReferenceEquals(act0, Action))
        {
            // it's now worth re-attempting the "where" clause optimizations
            return Optimize(visitor, contextInfo);
        }

        if (Literal.IsEmptySequence(Action))
        {
            return Action;
        }

        // Simplify an expression of the form "for $b in a/b/c return $b/d".
        // (XQuery users seem to write these a lot!)
        if (Sequence is SlashExpression && Action is SlashExpression path2)
        {
            var start2 = path2.SelectExpression;
            var step2 = path2.ActionExpression;
            if (start2 is VariableReference svr && ReferenceEquals(svr.Binding, this) &&
                ExpressionTool.GetReferenceCount(Action, this, false) == 1 &&
                (step2.Dependencies & (StaticProperty.DependsOnPosition | StaticProperty.DependsOnLast)) == 0)
            {
                Expression newPath = new SlashExpression(Sequence, path2.ActionExpression);
                ExpressionTool.CopyLocationInfo(this, newPath);
                newPath = newPath.Simplify().TypeCheck(visitor, contextInfo);
                if (newPath is SlashExpression)
                {
                    // if not, it has been wrapped in a DocumentSorter or Reverser, which makes it ineligible.
                    // see test qxmp299, where this condition isn't satisfied
                    opt.Trace("Collapsed return clause of for $" + VariableName + " into path expression", newPath);
                    return newPath.Optimize(visitor, contextInfo);
                }
            }
        }

        // Simplify an expression of the form "for $x in EXPR return $x". These sometimes
        // arise as a result of previous optimization steps.
        if (Action is VariableReference avr && ReferenceEquals(avr.Binding, this))
        {
            opt.Trace("Collapsed redundant for expression $" + VariableName, Sequence);
            return Sequence;
        }

        // If the cardinality of the sequence is exactly one, rewrite as a LET expression
        if (Sequence.Cardinality == StaticProperty.ExactlyOne)
        {
            var let = new LetExpression
            {
                VariableQName = VariableQName,
                RequiredType = SequenceType.MakeOne(Sequence.ItemType),
                Sequence = Sequence,
                Action = Action,
                SlotNumber = LocalSlotNumber,
            };
            let.SetRetainedStaticContextLocally(RetainedStaticContext);
            ExpressionTool.RebindVariableReferences(Action, this, let);
            return let.TypeCheck(visitor, contextInfo).Optimize(visitor, contextInfo);
        }

        return this;
    }

    /// <summary>
    /// Promotes the terms of a where clause that don't depend on the variable: rewrites
    /// <c>for $i in SEQ return if (C) then R else ()</c> as
    /// <c>if (C) then (for $i in SEQ return R) else ()</c>.
    /// </summary>
    /// <returns>The rewritten expression, or null if nothing could be promoted.</returns>
    private Expression? PromoteWhereClause()
    {
        if (Choose.IsSingleBranchChoice(Action))
        {
            var choose = (Choose)Action;
            var condition = choose.GetCondition(0);
            IBinding[] bindingList = [this];
            var list = new List<Expression>(5);
            Expression? promotedCondition = null;
            BooleanExpression.ListAndComponents(condition, list);
            for (var i = list.Count - 1; i >= 0; i--)
            {
                var term = list[i];
                if (!ExpressionTool.DependsOnVariable(term, bindingList))
                {
                    promotedCondition = promotedCondition is null ? term : new AndExpression(term, promotedCondition);
                    list.RemoveAt(i);
                }
            }
            if (promotedCondition is not null)
            {
                if (list.Count == 0)
                {
                    // the whole if() condition has been promoted
                    var oldThen = choose.GetAction(0);
                    Action = oldThen;
                    return Choose.MakeConditional(promotedCondition, this);
                }
                // one or more terms of the if() condition have been promoted
                var retainedCondition = list[0];
                for (var i = 1; i < list.Count; i++)
                {
                    retainedCondition = new AndExpression(retainedCondition, list[i]);
                }
                choose.SetCondition(0, retainedCondition);
                var newIf = Choose.MakeConditional(promotedCondition, this, Literal.MakeEmptySequence());
                ExpressionTool.CopyLocationInfo(this, newIf);
                return newIf;
            }
        }
        return null;
    }

    /// <inheritdoc/>
    public override Expression Unordered(bool retainAllNodes, bool forStreaming)
    {
        Sequence = Sequence.Unordered(retainAllNodes, forStreaming);
        Action = Action.Unordered(retainAllNodes, forStreaming);
        return this;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        if (rebindings is null)
        {
            throw new ArgumentNullException(nameof(rebindings));
        }
        var forExp = new ForExpression();
        ExpressionTool.CopyLocationInfo(this, forExp);
        forExp.DeclaredType = DeclaredType;
        forExp.SetObjectName(ObjectName);
        forExp.Sequence = Sequence.Copy(rebindings);
        rebindings.Put(this, forExp);
        var newAction = Action.Copy(rebindings);
        forExp.Action = newAction;
        forExp.LocalSlotNumber = LocalSlotNumber;
        return forExp;
    }

    /// <inheritdoc/>
    public override bool IsVacuousExpression => Action.IsVacuousExpression;

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod | ProcessMethod;

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context)
    {
        var @base = Sequence.Iterate(context);
        var map = new MappingAction(context, LocalSlotNumber, Action);
        return _actionCardinality switch
        {
            StaticProperty.ExactlyOne => new ItemMappingIterator(@base, map.MapItem, true),
            StaticProperty.AllowsZeroOrOne => new ItemMappingIterator(@base, map.MapItem, false),
            _ => new MappingIterator(@base, map.Map),
        };
    }

    /// <inheritdoc/>
    public override IItemType ItemType => Action.ItemType;

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) => Action.GetStaticUType(contextItemType);

    /// <inheritdoc/>
    protected override int ComputeCardinality() => Value.Cardinality.Multiply(Sequence.Cardinality, Action.Cardinality);

    /// <inheritdoc/>
    public override string ToString() =>
        "for $" + VariableEQName + AllowingEmptyString + " in " + Sequence + " return " +
        ExpressionTool.Parenthesize(Action);

    /// <inheritdoc/>
    public override string ToShortString() =>
        "for $" + VariableQName.DisplayName + AllowingEmptyString + " in " + Sequence.ToShortString() +
        " return " + Action.ToShortString();

    /// <summary>Text shown after the variable name: "" here (" allowing empty" in XQuery's outer for).</summary>
    protected virtual string AllowingEmptyString => "";

    /// <summary>Binds the range variable to each item and evaluates the action.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="slotNumber">The range variable's slot.</param>
    /// <param name="action">The action.</param>
    public class MappingAction(IXPathContext context, int slotNumber, Expression action)
    {
        /// <summary>The dynamic context.</summary>
        protected IXPathContext Context { get; } = context;

        /// <summary>Binds the variable to the item and iterates over the action.</summary>
        /// <param name="item">The item.</param>
        public ISequenceIterator? Map(IItem item)
        {
            Context.SetLocalVariable(slotNumber, item);
            return action.Iterate(Context);
        }

        /// <summary>Binds the variable to the item and evaluates the action as one item.</summary>
        /// <param name="item">The item.</param>
        public IItem? MapItem(IItem item)
        {
            Context.SetLocalVariable(slotNumber, item);
            return action.EvaluateItem(Context);
        }
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new ForExprElaborator();

    /// <summary>Evaluates a for expression as a mapping iterator over its sequence.</summary>
    public class ForExprElaborator : PullElaborator
    {
        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (ForExpression)Expression;
            var selectEval = expr.Sequence.MakeElaborator().ElaborateForPull();
            var actionCardinality = expr.Action.Cardinality;
            var slot = expr.LocalSlotNumber;
            var positionSlot = expr.PositionVariable?.LocalSlotNumber ?? -1;
            if (Value.Cardinality.AllowsMany(actionCardinality))
            {
                var actionEval = expr.Action.MakeElaborator().ElaborateForPull();
                if (expr.PositionVariable is null)
                {
                    return context =>
                    {
                        var @base = selectEval(context);
                        return new MappingIterator(@base, item =>
                        {
                            context.SetLocalVariable(slot, item);
                            return actionEval(context);
                        });
                    };
                }
                return context =>
                {
                    var @base = selectEval(context);
                    var fti = new FocusTrackingIterator(@base);
                    return new MappingIterator(fti, item =>
                    {
                        context.SetLocalVariable(slot, item);
                        context.SetLocalVariable(positionSlot, new Int64Value(fti.Position));
                        return actionEval(context);
                    });
                };
            }
            var itemEval = expr.Action.MakeElaborator().ElaborateForItem();
            if (expr.PositionVariable is null)
            {
                return context =>
                {
                    var @base = selectEval(context);
                    return new ItemMappingIterator(@base, item =>
                    {
                        context.SetLocalVariable(slot, item);
                        return itemEval(context);
                    });
                };
            }
            return context =>
            {
                var @base = selectEval(context);
                var fti = new FocusTrackingIterator(@base);
                return new ItemMappingIterator(fti, item =>
                {
                    context.SetLocalVariable(slot, item);
                    context.SetLocalVariable(positionSlot, new Int64Value(fti.Position));
                    return itemEval(context);
                });
            };
        }

        /// <inheritdoc/>
        /// <remarks>Binds the variable to each item in turn and sends the action's result
        /// straight to the output, so that nodes the action constructs aren't first built as
        /// trees of their own.</remarks>
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (ForExpression)Expression;
            var selectEval = expr.Sequence.MakeElaborator().ElaborateForPull();
            var actionEval = expr.Action.MakeElaborator().ElaborateForPush();
            var slot = expr.LocalSlotNumber;
            if (expr.PositionVariable is null)
            {
                return (output, context) =>
                {
                    var @base = selectEval(context);
                    for (var item = @base.Next(); item is not null; item = @base.Next())
                    {
                        context.SetLocalVariable(slot, item);
                        DispatchTailCall(actionEval(output, context));
                    }
                    return null;
                };
            }
            var positionSlot = expr.PositionVariable.LocalSlotNumber;
            var label = BuiltInAtomicType.PositiveInteger;
            return (output, context) =>
            {
                var @base = selectEval(context);
                var fti = new FocusTrackingIterator(@base);
                for (var item = fti.Next(); item is not null; item = fti.Next())
                {
                    context.SetLocalVariable(slot, item);
                    context.SetLocalVariable(positionSlot, new Int64Value(fti.Position, label));
                    DispatchTailCall(actionEval(output, context));
                }
                return null;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("for", this);
        ExplainSpecializedAttributes(output);
        output.EmitAttribute("var", VariableQName);
        var varType = Sequence.ItemType;
        if (!ReferenceEquals(varType, AnyItemType.Instance))
        {
            output.EmitAttribute("as", AlphaCode.FromItemType(varType));
        }
        output.EmitAttribute("slot", LocalSlotNumber);
        if (PositionVariable is not null)
        {
            output.EmitAttribute("pos", PositionVariable.VariableQName);
            output.EmitAttribute("posSlot", PositionVariable.LocalSlotNumber);
        }
        output.SetChildRole("in");
        Sequence.Export(output);
        output.SetChildRole("return");
        Action.Export(output);
        output.EndElement();
    }

    /// <summary>Writes any attributes a subclass adds to the exported element.</summary>
    /// <param name="output">The presenter.</param>
    protected virtual void ExplainSpecializedAttributes(ExpressionPresenter output)
    {
    }
}
