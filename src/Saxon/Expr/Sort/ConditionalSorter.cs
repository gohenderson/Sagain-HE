// Ported from net/sf/saxon/expr/sort/ConditionalSorter.java (Saxon-HE 13.1).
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

namespace Sagain.Expr.Sort;

/// <summary>
/// Sorts a sequence of nodes into document order only when a condition is true, and otherwise
/// returns it as it is: made where the sort is needed only when an operand has more than one
/// item.
/// </summary>
/// <remarks>
/// Saxon-HE's own optimizer doesn't make one (<see cref="Optimizer.MakeConditionalDocumentSorter"/>
/// returns the sorter unchanged); a compiled (SEF) package made by Saxon-EE can hold one
/// (<c>conditionalSort</c>), and <see cref="DocumentSorter"/> rewrites a path whose first step
/// is one, as in the Java.
/// </remarks>
internal sealed class ConditionalSorter : Expression
{
    private static readonly OperandRole DocSorterRole =
        new(OperandRole.ConstrainedClass, OperandUsage.Transmission, SequenceType.AnySequence, expr => expr is DocumentSorter);

    private readonly Operand _conditionOp;
    private readonly Operand _sorterOp;

    private delegate Expression RewriteAction(Expression e);

    /// <summary>Makes the expression.</summary>
    /// <param name="condition">The condition: if true, the result is sorted.</param>
    /// <param name="sorter">The sorter, whose operand is returned unsorted when the condition is false.</param>
    public ConditionalSorter(Expression condition, DocumentSorter sorter)
    {
        _conditionOp = new Operand(this, condition, OperandRole.SingleAtomic);
        _sorterOp = new Operand(this, sorter, DocSorterRole);
        AdoptChildExpression(condition);
        AdoptChildExpression(sorter);
    }

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => OperandList(_conditionOp, _sorterOp);

    /// <summary>The condition: if true, the result is sorted.</summary>
    public Expression Condition
    {
        get => _conditionOp.ChildExpression;
        set => _conditionOp.ChildExpression = value;
    }

    /// <summary>The sorter.</summary>
    public DocumentSorter DocumentSorter
    {
        get => (DocumentSorter)_sorterOp.ChildExpression;
        set => _sorterOp.ChildExpression = value;
    }

    /// <inheritdoc/>
    public override Expression Simplify() => Rewrite(expression => expression.Simplify());

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo) =>
        Rewrite(exp => exp.TypeCheck(visitor, contextInfo));

    /// <inheritdoc/>
    public override int Cardinality => DocumentSorter.Cardinality;

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() =>
        Condition.SpecialProperties
        | (StaticProperty.OrderedNodeset & ~StaticProperty.ReverseDocumentOrder);

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod;

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo) =>
        Rewrite(exp => exp.Optimize(visitor, contextInfo));

    private Expression Rewrite(RewriteAction rewriter)
    {
        var @base = rewriter(DocumentSorter);
        if (@base is DocumentSorter)
        {
            _sorterOp.ChildExpression = @base;
        }
        else
        {
            return @base;
        }
        var cond = rewriter(Condition);
        if (cond is Literal literal)
        {
            var b = literal.GroundedValue.EffectiveBooleanValue();
            return b ? @base : ((DocumentSorter)@base).BaseExpression;
        }
        _conditionOp.ChildExpression = cond;
        return this;
    }

    /// <inheritdoc/>
    public override Expression Unordered(bool retainAllNodes, bool forStreaming)
    {
        var @base = DocumentSorter.Unordered(retainAllNodes, forStreaming);
        return @base is DocumentSorter ? this : @base;
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.AllowsZeroOrMore;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var cs = new ConditionalSorter(Condition.Copy(rebindings), (DocumentSorter)DocumentSorter.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, cs);
        return cs;
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("conditionalSort", this);
        Condition.Export(output);
        DocumentSorter.Export(output);
        output.EndElement();
    }

    /// <inheritdoc/>
    public override IItemType ItemType => DocumentSorter.ItemType;

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => MakeElaborator().ElaborateForPull()(context);

    /// <inheritdoc/>
    public override string ExpressionName => "conditionalSort";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new ConditionalSorterElaborator();

    /// <summary>Evaluates the expression: the condition, then the sorter or its operand.</summary>
    public sealed class ConditionalSorterElaborator : PullElaborator
    {
        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (ConditionalSorter)Expression;
            var condition = expr.Condition.MakeElaborator().ElaborateForBoolean();
            var docSorter = expr.DocumentSorter;
            var sorter = docSorter.MakeElaborator().ElaborateForPull();
            var nonSorter = docSorter.BaseExpression.MakeElaborator().ElaborateForPull();
            return context => condition(context) ? sorter(context) : nonSorter(context);
        }
    }
}
