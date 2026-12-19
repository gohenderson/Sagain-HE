// Ported from net/sf/saxon/expr/flwor/OuterForExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Trace;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Expr.Flwor;

/// <summary>
/// A <c>for ... allowing empty</c> clause as an expression: as a for expression, except that
/// an empty sequence runs the action once with the variable empty.
/// </summary>
/// <remarks>
/// Not ported: <c>process</c> (push evaluation goes through the elaborator, as for every
/// expression in the port).
/// </remarks>
internal class OuterForExpression : ForExpression
{
    /// <inheritdoc/>
    protected override int RangeVariableCardinality => StaticProperty.AllowsZeroOrOne;

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        var sequence0 = Sequence;
        SequenceOp.Optimize(visitor, contextInfo);
        var action0 = Action;
        ActionOp.Optimize(visitor, contextInfo);
        if (!ReferenceEquals(sequence0, Sequence) || !ReferenceEquals(action0, Action))
        {
            return Optimize(visitor, contextInfo);
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        if (rebindings is null)
        {
            throw new ArgumentNullException(nameof(rebindings));
        }
        var forExp = new OuterForExpression();
        ExpressionTool.CopyLocationInfo(this, forExp);
        forExp.RequiredType = RequiredType;
        forExp.VariableQName = VariableQName;
        forExp.Sequence = Sequence.Copy(rebindings);
        rebindings.Put(this, forExp);
        forExp.Action = Action.Copy(rebindings);
        return forExp;
    }

    /// <inheritdoc/>
    public override Om.ISequenceIterator Iterate(IXPathContext context) => MakeElaborator().ElaborateForPull()(context);

    /// <inheritdoc/>
    public override string ExpressionName => "outerFor";

    /// <inheritdoc/>
    protected override string AllowingEmptyString => " allowing empty";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new OuterForExprElaborator();

    /// <summary>Evaluates the expression: the action for each item, or once with the variable empty.</summary>
    public class OuterForExprElaborator : PullElaborator
    {
        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (ForExpression)Expression;
            var selectEval = expr.Sequence.MakeElaborator().ElaborateForPull();
            var slot = expr.LocalSlotNumber;
            var actionEval = expr.Action.MakeElaborator().ElaborateForPull();
            return context =>
            {
                var ahead = LookaheadIteratorImpl.MakeLookaheadIterator(selectEval(context));
                if (ahead.HasNext)
                {
                    return new MappingIterator(ahead, item =>
                    {
                        context.SetLocalVariable(slot, item);
                        return actionEval(context);
                    });
                }
                context.SetLocalVariable(slot, EmptySequence.Instance);
                return actionEval(context);
            };
        }

        /// <inheritdoc/>
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (ForExpression)Expression;
            var selectEval = expr.Sequence.MakeElaborator().ElaborateForPull();
            var actionEval = expr.Action.MakeElaborator().ElaborateForPush();
            var slot = expr.LocalSlotNumber;
            return (output, context) =>
            {
                var ahead = LookaheadIteratorImpl.MakeLookaheadIterator(selectEval(context));
                if (ahead.HasNext)
                {
                    for (var item = ahead.Next(); item is not null; item = ahead.Next())
                    {
                        context.SetLocalVariable(slot, item);
                        DispatchTailCall(actionEval(output, context));
                    }
                }
                else
                {
                    context.SetLocalVariable(slot, EmptySequence.Instance);
                    DispatchTailCall(actionEval(output, context));
                }
                return null;
            };
        }
    }

    /// <inheritdoc/>
    protected override void ExplainSpecializedAttributes(ExpressionPresenter output) => output.EmitAttribute("outer", "true");
}
