// Ported from net/sf/saxon/expr/instruct/ForEach.java (Saxon-HE 13.1).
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
/// The simple mapping operator <c>A ! B</c>, which is also XSLT's <c>xsl:for-each</c>: evaluates
/// the action once for each item of the select expression, with that item as the focus.
/// </summary>
/// <remarks>
/// Not ported: XSLT 4.0's <c>separator</c> attribute (<c>setSeparatorExpression</c>,
/// <c>getSeparatorExpression</c>, <c>makeSeparator</c>), which needs Saxon-PE; multi-threading
/// (<c>getThreads</c>, <c>setThreads</c>, <c>getNumberOfThreadsExpression</c>,
/// <c>explainThreads</c>), which is Saxon-EE's; XQuery Update (<c>checkForUpdatingSubexpressions</c>,
/// <c>elaborateForUpdate</c>); checking content against a schema type
/// (<c>checkPermittedContents</c>, Saxon-EE); streaming (<c>getStreamerName</c>); and
/// <c>export</c>.
/// </remarks>
internal class ForEach : Instruction, IContextSwitchingExpression
{
    private readonly Operand _selectOp;
    private readonly Operand _actionOp;

    /// <summary>Creates the expression.</summary>
    /// <param name="select">The expression supplying the items.</param>
    /// <param name="action">The expression evaluated for each item.</param>
    public ForEach(Expression select, Expression action)
    {
        _selectOp = new Operand(this, select, OperandRole.FocusControllingSelect);
        _actionOp = new Operand(this, action, OperandRole.FocusControlledAction);
    }

    /// <summary>Whether this is the XSLT instruction <c>xsl:for-each</c> rather than the <c>!</c> operator.</summary>
    public bool IsXsltInstruction { get; set; }

    /// <summary>
    /// Whether the action contains a template call in a tail position: set for an
    /// <c>xsl:for-each</c> whose <c>select</c> gives at most one item, so that the call is
    /// returned to the caller as a tail call.
    /// </summary>
    public bool ContainsTailCall { get; set; }

    /// <inheritdoc/>
    public override bool IsInstruction => IsXsltInstruction;

    /// <summary>The expression supplying the items.</summary>
    public Expression Select
    {
        get => _selectOp.ChildExpression;
        set => _selectOp.ChildExpression = value;
    }

    /// <summary>The expression evaluated for each item.</summary>
    public Expression Action
    {
        get => _actionOp.ChildExpression;
        set => _actionOp.ChildExpression = value;
    }

    /// <inheritdoc/>
    public Expression SelectExpression => Select;

    /// <inheritdoc/>
    public Expression ActionExpression => Action;

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => OperandSparseList(_selectOp, _actionOp);

    /// <inheritdoc/>
    public override int InstructionNameCode => StandardNames.XslForEach;

    /// <inheritdoc/>
    public override IItemType ItemType => Action.ItemType;

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) =>
        IsInstruction ? base.GetStaticUType(contextItemType) : Action.GetStaticUType(Select.GetStaticUType(contextItemType));

    /// <inheritdoc/>
    public override bool MayCreateNewNodes => (Action.SpecialProperties & StaticProperty.NoNodesNewlyCreated) == 0;

    /// <inheritdoc/>
    public override bool AlwaysCreatesNewNodes => Action is Instruction i && i.AlwaysCreatesNewNodes;

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        _selectOp.TypeCheck(visitor, contextInfo);
        var selectType = Select.ItemType;
        // SAXON-BUGS.md 80: the Java returns an empty sequence whenever the select's item type is
        // ErrorType, which is also the type of an expression that always fails (fn:error(), or
        // one the optimizer has found will fail): the error is lost. Only an empty select is
        // dropped here.
        if (selectType == ErrorType.Instance && Select.Cardinality == StaticProperty.Empty)
        {
            return Literal.MakeEmptySequence();
        }
        var cit = visitor.Configuration.MakeContextItemStaticInfo(selectType).WithContextSetter(Select);
        _actionOp.TypeCheck(visitor, cit);
        if (!Value.Cardinality.AllowsMany(Select.Cardinality))
        {
            _actionOp.OperandRole = _actionOp.OperandRole.ModifyProperty(OperandRole.Singleton, true);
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
        var cit = visitor.Configuration.MakeContextItemStaticInfo(Select.ItemType).WithContextSetter(Select);
        _actionOp.Optimize(visitor, cit);
        if (!visitor.IsOptimizeForStreaming)
        {
            // A void for-each isn't removed when streaming, because it can consume the stream.
            if (Literal.IsEmptySequence(Select))
            {
                return Select;
            }
            if (Literal.IsEmptySequence(Action))
            {
                return Action;
            }
        }
        if (Select.Cardinality == StaticProperty.ExactlyOne && Action is AxisExpression)
        {
            return new SimpleStepExpression(Select, Action);
        }

        // (1 to $N) ! (. + $M) becomes (1 + $M to $N + $M).
        if (Select is RangeExpression range && IsSimpleArithmeticShift(Action))
        {
            var arith = (ArithmeticExpression)Action;
            return new RangeExpression(
                    new ArithmeticExpression(range.StartExpression.Copy(new RebindingMap()), arith.Operator,
                        arith.RhsExpression.Copy(new RebindingMap())),
                    new ArithmeticExpression(range.EndExpression.Copy(new RebindingMap()), arith.Operator,
                        arith.RhsExpression.Copy(new RebindingMap())))
                .TypeCheck(visitor, contextInfo)
                .Optimize(visitor, contextInfo);
        }

        // (1 to 1000) ! (. + $N) becomes (1 + $N to 1000 + $N).
        if (Select is Literal lit && lit.GroundedValue is IntegerRange intRange && IsSimpleArithmeticShift(Action))
        {
            var arith = (ArithmeticExpression)Action;
            var shift = arith.RhsExpression;
            var newStart = new ArithmeticExpression(
                Literal.MakeLiteral(new Int64Value(intRange.Start), this), arith.Operator, shift.Copy(new RebindingMap()));
            var newEnd = new ArithmeticExpression(
                Literal.MakeLiteral(new Int64Value(intRange.End), this), arith.Operator, shift.Copy(new RebindingMap()));
            return new RangeExpression(newStart, newEnd)
                .TypeCheck(visitor, contextInfo)
                .Optimize(visitor, contextInfo);
        }
        return this;
    }

    private static bool IsSimpleArithmeticShift(Expression exp) =>
        exp is ArithmeticExpression arith &&
        arith.LhsExpression is ContextItemExpression &&
        arith.Operator is OperatorSymbol.Plus or OperatorSymbol.Minus &&
        arith.RhsExpression is Literal or VariableReference &&
        // bug 7191
        arith.RhsExpression.ItemType == BuiltInAtomicType.Integer;

    /// <inheritdoc/>
    public override Expression Unordered(bool retainAllNodes, bool forStreaming)
    {
        Select = Select.Unordered(retainAllNodes, forStreaming);
        Action = Action.Unordered(retainAllNodes, forStreaming);
        return this;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var f2 = new ForEach(Select.Copy(rebindings), Action.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, f2);
        f2.IsXsltInstruction = IsXsltInstruction;
        f2.ContainsTailCall = ContainsTailCall;
        return f2;
    }

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties()
    {
        var p = base.ComputeSpecialProperties();
        if (Select.Cardinality == StaticProperty.ExactlyOne)
        {
            p |= Action.SpecialProperties;
        }
        else
        {
            p |= Action.SpecialProperties & StaticProperty.AllNodesUntyped;
        }
        return p;
    }

    /// <inheritdoc/>
    public override bool IsUpdatingExpression => Action.IsUpdatingExpression;

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod | ProcessMethod;

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var c2 = context.NewMinorContext();
        c2.TrackFocus(Select.Iterate(context));
        var action = Action;
        return new ContextMappingIterator(action.Iterate, c2);
    }

    /// <inheritdoc/>
    public override string ToString() => ExpressionTool.Parenthesize(Select) + " ! " + ExpressionTool.Parenthesize(Action);

    /// <inheritdoc/>
    public override string ToShortString() => Select.ToShortString() + "!" + Action.ToShortString();

    /// <inheritdoc/>
    public override string ExpressionName => "forEach";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new ForEachElaborator();

    /// <summary>Evaluates <c>A ! B</c>.</summary>
    public class ForEachElaborator : PullElaborator
    {
        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var forEach = (ForEach)Expression;
            var select = forEach.SelectExpression.MakeElaborator().ElaborateForPull();
            var action = forEach.ActionExpression.MakeElaborator().ElaborateForPull();
            ContextMappingFunction mapper = cxt => action(cxt);
            return context =>
            {
                var c2 = context.NewMinorContext();
                c2.TrackFocus(select(context));
                return new ContextMappingIterator(mapper, c2);
            };
        }

        /// <inheritdoc/>
        public override PushEvaluator ElaborateForPush()
        {
            var forEach = (ForEach)Expression;
            var select = forEach.SelectExpression.MakeElaborator().ElaborateForPull();
            var action = forEach.ActionExpression.MakeElaborator().ElaborateForPush();
            if (forEach.ContainsTailCall)
            {
                // The select gives at most one item, and the action contains a template call
                // in a tail position. The iterator deliberately doesn't move past the first
                // (and only) item (the Java's bug 5845).
                return (output, context) =>
                {
                    var c2 = context.NewMinorContext();
                    var iter = c2.TrackFocus(select(context));
                    return iter.Next() is not null ? action(output, c2) : null;
                };
            }
            return (output, context) =>
            {
                var c2 = context.NewMinorContext();
                var iter = c2.TrackFocus(select(context));
                ITailCall? tc = null;
                while (iter.Next() is not null)
                {
                    DispatchTailCall(tc);
                    tc = action(output, c2);
                }
                return tc;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("forEach", this);
        if (ContainsTailCall)
        {
            output.EmitAttribute("flags", "t");
        }
        Select.Export(output);
        Action.Export(output);
        ExplainThreads(output);
        output.EndElement();
    }

    /// <summary>Writes the threads of a multi-threaded <c>xsl:for-each</c> (Saxon-EE); nothing
    /// here.</summary>
    /// <param name="output">The presenter.</param>
    protected virtual void ExplainThreads(ExpressionPresenter output)
    {
    }
}
