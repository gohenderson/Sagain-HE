// Ported from net/sf/saxon/expr/sort/DocumentSorter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Elab;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Trace;
using Saxon.Type;
using Saxon.Type.GNode;
using Saxon.Value;

namespace Saxon.Expr.Sort;

/// <summary>Sorts a sequence of nodes into document order and removes duplicates.</summary>
/// <remarks>
/// <see cref="Optimize"/> leaves out two rewrites that only make evaluation faster: the one that
/// pushes the sort through a <c>ConditionalSorter</c> (which Saxon-HE never makes), and the one
/// that takes the first item of a path whose last step doesn't depend on the focus (it needs
/// <c>FirstItemExpression</c>, which comes with the optimizer). Not ported:
/// export and streaming.
/// </remarks>
public class DocumentSorter : UnaryExpression
{
    /// <summary>Creates a sorter, choosing the comparer from the operand's static properties.</summary>
    /// <param name="base">The expression whose result is sorted.</param>
    public DocumentSorter(Expression @base)
        : base(@base)
    {
        var props = @base.SpecialProperties;
        Comparer = (props & StaticProperty.ContextDocumentNodeset) != 0 || (props & StaticProperty.SingleDocumentNodeset) != 0
            ? LocalOrderComparer.Instance
            : GlobalOrderComparer.Instance;
    }

    /// <summary>Creates a sorter.</summary>
    /// <param name="base">The expression whose result is sorted.</param>
    /// <param name="intraDocument">Whether all the nodes are known to be in one tree.</param>
    public DocumentSorter(Expression @base, bool intraDocument)
        : base(@base)
    {
        Comparer = intraDocument ? LocalOrderComparer.Instance : GlobalOrderComparer.Instance;
    }

    /// <inheritdoc/>
    protected override OperandRole OperandRole => OperandRole.SameFocusAction;

    /// <inheritdoc/>
    public override string ExpressionName => "docOrder";

    /// <summary>The comparer used to sort.</summary>
    public IComparer<IGNode> Comparer { get; }

    /// <inheritdoc/>
    public override Expression Simplify()
    {
        var operand = BaseExpression.Simplify();
        if (operand.HasSpecialProperty(StaticProperty.OrderedNodeset))
        {
            return operand;
        }
        if (!ReferenceEquals(operand, BaseExpression))
        {
            BaseExpression = operand;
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
        var e2 = base.TypeCheck(visitor, contextInfo);
        if (!ReferenceEquals(e2, this))
        {
            return e2;
        }
        var th = visitor.Configuration.TypeHierarchy;
        if (th.Relationship(BaseExpression.ItemType, AnyGNodeType.Instance) == Affinity.Disjoint)
        {
            return BaseExpression;
        }
        var operand = visitor.Configuration.GetTypeChecker(false).StaticTypeCheck(
            BaseExpression, SequenceType.GNodeSequence,
            () => new RoleDiagnostic(RoleDiagnostic.Misc, "document-order sorter", 0), visitor);
        BaseExpression = operand;
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        Operand.Optimize(visitor, contextInfo);
        var sortable = BaseExpression;
        var tryHarder = sortable.IsStaticPropertiesKnown;
        while (true)
        {
            if (sortable.HasSpecialProperty(StaticProperty.OrderedNodeset))
            {
                // the operand returns nodes already in order
                return sortable;
            }
            if (!Value.Cardinality.AllowsMany(sortable.Cardinality))
            {
                // the operand returns at most one node
                return sortable;
            }
            if (sortable is SlashExpression slash &&
                slash.LhsExpression is DocumentSorter lhs &&
                slash.RhsExpression is AxisExpression rhs && rhs.Axis == AxisInfo.Child)
            {
                // (X)/child::Y can be sorted as a whole, without sorting X first.
                var s1 = new SlashExpression(lhs.BaseExpression, rhs);
                ExpressionTool.CopyLocationInfo(this, s1);
                return new DocumentSorter(s1).Optimize(visitor, contextInfo);
            }
            if (tryHarder)
            {
                // Try again once with the static properties recomputed: they might have changed.
                sortable.ResetLocalStaticProperties();
                tryHarder = false;
            }
            else
            {
                break;
            }
        }
        // Optimizer.makeConditionalDocumentSorter returns the sorter unchanged in Saxon-HE.
        return this;
    }

    /// <inheritdoc/>
    public override int NetCost => 30;

    /// <inheritdoc/>
    public override Expression Unordered(bool retainAllNodes, bool forStreaming)
    {
        var operand = BaseExpression.Unordered(retainAllNodes, forStreaming);
        if (operand.HasSpecialProperty(StaticProperty.OrderedNodeset))
        {
            return operand;
        }
        if (!retainAllNodes)
        {
            return operand;
        }
        if (operand is SlashExpression exp)
        {
            var a = ExpressionTool.UnfilteredExpression(exp.SelectExpression, false);
            var b = ExpressionTool.UnfilteredExpression(exp.ActionExpression, false);
            if (a is AxisExpression { Axis: AxisInfo.Descendant or AxisInfo.DescendantOrSelf } &&
                b is AxisExpression { Axis: AxisInfo.Child })
            {
                // e.g. for count(//x): there are no duplicates, so no need to sort
                return operand.Unordered(retainAllNodes, false);
            }
        }
        BaseExpression = operand;
        return this;
    }

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() =>
        BaseExpression.SpecialProperties | StaticProperty.OrderedNodeset;

    /// <inheritdoc/>
    public override Pattern.MatchPattern ToPattern(Configuration config, bool firstInPath) =>
        BaseExpression.ToPattern(config, firstInPath);

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var ds = new DocumentSorter(BaseExpression.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, ds);
        return ds;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod;

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) =>
        new DocumentOrderIterator(BaseExpression.Iterate(context), Comparer);

    /// <inheritdoc/>
    public override bool EffectiveBooleanValue(IXPathContext context) => BaseExpression.EffectiveBooleanValue(context);

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new DocumentSorterElaborator();

    /// <summary>Evaluates a document-order sort.</summary>
    internal class DocumentSorterElaborator : PullElaborator
    {
        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (DocumentSorter)Expression;
            var baseEval = expr.BaseExpression.MakeElaborator().ElaborateForPull();
            var comparer = expr.Comparer;
            return context => new DocumentOrderIterator(baseEval(context), comparer);
        }

        /// <inheritdoc/>
        public override BooleanEvaluator ElaborateForBoolean()
        {
            var expr = (DocumentSorter)Expression;
            return expr.BaseExpression.MakeElaborator().ElaborateForBoolean();
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("docOrder", this);
        output.EmitAttribute("intra", Comparer is LocalOrderComparer ? "1" : "0");
        BaseExpression.Export(output);
        output.EndElement();
    }
}
