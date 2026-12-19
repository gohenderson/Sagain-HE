// Ported from net/sf/saxon/expr/instruct/IterateInstr.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>
/// The instruction <c>xsl:iterate</c>: it evaluates its action for each selected item in turn,
/// with parameters that <c>xsl:next-iteration</c> sets for the next item, until the items run
/// out (then <c>xsl:on-completion</c> is evaluated) or <c>xsl:break</c> stops it.
/// </summary>
/// <remarks>Tracing, streaming and bytecode compilation aren't ported.</remarks>
internal sealed class IterateInstr : Instruction, IContextSwitchingExpression
{
    private readonly Operand _selectOp;
    private readonly Operand _actionOp;
    private readonly Operand _initiallyOp;
    private readonly Operand _onCompletionOp;

    /// <summary>Makes the instruction.</summary>
    /// <param name="select">The items to iterate over.</param>
    /// <param name="initiallyExp">The parameters, with their initial values.</param>
    /// <param name="action">The action for each item.</param>
    /// <param name="onCompletion">What to evaluate when the items run out, or null.</param>
    public IterateInstr(Expression select, LocalParamBlock initiallyExp, Expression action, Expression? onCompletion)
    {
        onCompletion ??= Literal.MakeEmptySequence();
        _selectOp = new Operand(this, select, OperandRole.FocusControllingSelect);
        _actionOp = new Operand(this, action, OperandRole.FocusControlledAction);
        _initiallyOp = new Operand(this, initiallyExp,
                                   new OperandRole(OperandRole.ConstrainedClass, OperandUsage.Navigation,
                                                   SequenceType.AnySequence, expr => expr is LocalParamBlock));
        _onCompletionOp = new Operand(this, onCompletion, new OperandRole(OperandRole.UsesNewFocus, OperandUsage.Transmission));
    }

    /// <inheritdoc/>
    public Expression SelectExpression
    {
        get => _selectOp.ChildExpression;
        set => _selectOp.ChildExpression = value;
    }

    /// <summary>The parameters, with their initial values.</summary>
    public LocalParamBlock InitiallyExp
    {
        get => (LocalParamBlock)_initiallyOp.ChildExpression;
        set => _initiallyOp.ChildExpression = value;
    }

    /// <inheritdoc/>
    public Expression ActionExpression
    {
        get => _actionOp.ChildExpression;
        set => _actionOp.ChildExpression = value;
    }

    /// <summary>What to evaluate when the items run out.</summary>
    public Expression OnCompletion
    {
        get => _onCompletionOp.ChildExpression;
        set => _onCompletionOp.ChildExpression = value;
    }

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => [_selectOp, _actionOp, _initiallyOp, _onCompletionOp];

    /// <inheritdoc/>
    public override int InstructionNameCode => StandardNames.XslIterate;

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        _selectOp.TypeCheck(visitor, contextInfo);
        _initiallyOp.TypeCheck(visitor, contextInfo);
        var selectType = SelectExpression.ItemType;
        if (selectType == ErrorType.Instance)
        {
            selectType = AnyItemType.Instance;
        }
        var cit = visitor.Configuration.MakeContextItemStaticInfo(selectType).WithContextSetter(SelectExpression);
        _actionOp.TypeCheck(visitor, cit);
        _onCompletionOp.TypeCheck(visitor, ContextItemStaticInfo.Absent);
        if (Literal.IsEmptySequence(OnCompletion) &&
            (Literal.IsEmptySequence(SelectExpression) || Literal.IsEmptySequence(ActionExpression)))
        {
            return OnCompletion;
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
        _selectOp.Optimize(visitor, contextInfo);
        _initiallyOp.Optimize(visitor, contextInfo);
        var cit2 = visitor.Configuration.MakeContextItemStaticInfo(SelectExpression.ItemType).WithContextSetter(SelectExpression);
        _actionOp.Optimize(visitor, cit2);
        _onCompletionOp.Optimize(visitor, ContextItemStaticInfo.Absent);
        if (Literal.IsEmptySequence(OnCompletion) &&
            (Literal.IsEmptySequence(SelectExpression) || Literal.IsEmptySequence(ActionExpression)))
        {
            return OnCompletion;
        }
        return this;
    }

    /// <inheritdoc/>
    public override IItemType ItemType =>
        Literal.IsEmptySequence(OnCompletion)
            ? ActionExpression.ItemType
            : SaxonType.GetCommonSuperType(ActionExpression.ItemType, OnCompletion.ItemType, Configuration.TypeHierarchy);

    /// <inheritdoc/>
    public override bool MayCreateNewNodes =>
        (ActionExpression.SpecialProperties & OnCompletion.SpecialProperties & StaticProperty.NoNodesNewlyCreated) == 0;

    /// <inheritdoc/>
    public override bool HasVariableBinding(IBinding binding)
    {
        foreach (var o in InitiallyExp.Operands())
        {
            if (o.ChildExpression == binding)
            {
                return true;
            }
        }
        return false;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => ProcessMethod;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new IterateInstr(
            SelectExpression.Copy(rebindings),
            (LocalParamBlock)InitiallyExp.Copy(rebindings),
            ActionExpression.Copy(rebindings),
            OnCompletion.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, exp);
        return exp;
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new IterateElaborator();

    /// <summary>The elaborator for <see cref="IterateInstr"/>.</summary>
    public class IterateElaborator : PushElaborator
    {
        /// <inheritdoc/>
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (IterateInstr)Expression;
            var select = expr.SelectExpression.MakeElaborator().ElaborateForPull();
            var initial = expr.InitiallyExp.MakeElaborator().ElaborateForPush();
            var action = expr.ActionExpression.MakeElaborator().ElaborateForPush();
            var completion = expr.OnCompletion.MakeElaborator().ElaborateForPush();
            return (output, context) =>
            {
                var c2 = context.NewContext();
                c2.Origin = expr;
                var iter = c2.TrackFocus(select(context));
                c2.SetCurrentTemplateRule(null);
                var pipe = output.PipelineConfiguration;
                pipe.XPathContext = c2;
                var tracing = context.Controller!.IsTracing;
                var listener = tracing ? context.Controller.TraceListener : null;
                Expression.DispatchTailCall(initial(output, context));
                while (true)
                {
                    var item = iter.Next();
                    if (item is not null)
                    {
                        listener?.StartCurrentItem(item);
                        Expression.DispatchTailCall(action(output, c2));
                        listener?.EndCurrentItem(item);
                        if (c2.GetTailCallInfo() is BreakInstr)
                        {
                            iter.Dispose();
                            // As in the Java, the pipeline's context isn't restored after xsl:break.
                            return null;
                        }
                    }
                    else
                    {
                        var c3 = context.NewMinorContext();
                        c3.CurrentIterator = null;
                        Expression.DispatchTailCall(completion(output, c3));
                        break;
                    }
                }
                pipe.XPathContext = context;
                return null;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("iterate", this);
        output.SetChildRole("select");
        SelectExpression.Export(output);
        output.SetChildRole("params");
        InitiallyExp.Export(output);
        if (!Literal.IsEmptySequence(OnCompletion))
        {
            output.SetChildRole("on-completion");
            OnCompletion.Export(output);
        }
        output.SetChildRole("action");
        ActionExpression.Export(output);
        output.EndElement();
    }
}
