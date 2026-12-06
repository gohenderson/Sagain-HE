// Ported from net/sf/saxon/expr/ForExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Elab;
using Saxon.Expr.Flwor;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Expr;

/// <summary>
/// A <c>for</c> expression: evaluates its action once for each item of its sequence, with the
/// range variable bound to the item, and concatenates the results.
/// </summary>
/// <remarks>
/// Not yet ported: most of <see cref="Optimize"/> (where-clause promotion, merging into a path,
/// conversion to a <c>let</c> for a singleton; it optimizes the children and drops an empty
/// action or sequence), push and update evaluation, <c>markTailFunctionCalls</c>,
/// <c>checkPermittedContents</c> and export.
/// </remarks>
public class ForExpression : Assignation
{
    private int _actionCardinality = StaticProperty.AllowsMany;

    /// <summary>Creates a for expression; set its variable, sequence and action afterwards.</summary>
    public ForExpression()
    {
    }

    /// <inheritdoc/>
    public override string ExpressionName => "for";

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
        if (Literal.IsEmptySequence(Sequence))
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

    /// <summary>Optimizes the sequence and action, returning the empty sequence if either is empty.</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">What is known about the context item.</param>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        var seq0 = Sequence;
        SequenceOp.Optimize(visitor, contextInfo);
        if (!ReferenceEquals(seq0, Sequence))
        {
            return Optimize(visitor, contextInfo);
        }
        if (Literal.IsEmptySequence(Sequence))
        {
            return Sequence;
        }
        var act0 = Action;
        ActionOp.Optimize(visitor, contextInfo);
        if (!ReferenceEquals(act0, Action))
        {
            return Optimize(visitor, contextInfo);
        }
        if (Literal.IsEmptySequence(Action))
        {
            return Action;
        }
        return this;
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
        forExp.ObjectName = ObjectName;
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
    }
}
