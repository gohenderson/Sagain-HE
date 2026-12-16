// Ported from net/sf/saxon/expr/sort/SortExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>A sorted sequence: the expression made by <c>xsl:sort</c> in <c>xsl:for-each</c> and <c>xsl:apply-templates</c>.</summary>
internal class SortExpression : Expression, ISortKeyEvaluator
{
    private readonly Operand _selectOp;
    private readonly Operand _sortOp;
    private IAtomicComparer[]? _comparators;
    private ItemEvaluator[]? _sortKeyEvaluators;
    private readonly object _lock = new();

    /// <summary>Makes the expression.</summary>
    /// <param name="select">The sequence to sort.</param>
    /// <param name="sortKeys">The sort keys.</param>
    public SortExpression(Expression select, SortKeyDefinitionList sortKeys)
    {
        _selectOp = new Operand(this, select, OperandRole.FocusControllingSelect);
        _sortOp = new Operand(this, sortKeys, OperandRole.ConstrainedAtomicSequence);
        AdoptChildExpression(select);
        AdoptChildExpression(sortKeys);
    }

    /// <inheritdoc/>
    public override string ExpressionName => "sort";

    /// <summary>The operand holding the sequence to sort.</summary>
    public Operand BaseOperand => _selectOp;

    /// <summary>The sequence to sort.</summary>
    public Expression BaseExpression => Select;

    /// <summary>The comparers, if they are all known statically; otherwise null.</summary>
#pragma warning disable CA1819 // The Java's own array
    public IAtomicComparer[]? Comparators => _comparators;
#pragma warning restore CA1819

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => OperandList(_selectOp, _sortOp);

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        _selectOp.TypeCheck(visitor, contextInfo);
        var select2 = Select;
        if (!Value.Cardinality.AllowsMany(select2.Cardinality))
        {
            return select2;
        }
        var sortedItemType = Select.ItemType;
        var allKeysFixed = true;
        foreach (var sortKeyDefinition in SortKeyDefinitionList)
        {
            if (!sortKeyDefinition.IsFixed)
            {
                allKeysFixed = false;
                break;
            }
        }
        if (allKeysFixed)
        {
            _comparators = new IAtomicComparer[SortKeyDefinitionList.Size];
        }
        var tc = visitor.Configuration.GetTypeChecker(false);
        for (var i = 0; i < SortKeyDefinitionList.Size; i++)
        {
            var sortKeyDef = GetSortKeyDefinition(i);
            var sortKey = sortKeyDef.SortKey;
            if (sortKeyDef.IsSetContextForSortKey)
            {
                var cit = visitor.Configuration.MakeContextItemStaticInfo(sortedItemType);
                sortKey = sortKey.TypeCheck(visitor, cit);
            }
            else
            {
                sortKey = sortKey.TypeCheck(visitor, contextInfo);
            }
            if (sortKeyDef.IsBackwardsCompatible)
            {
                sortKey = FirstItemExpression.MakeFirstItemExpression(sortKey);
            }
            else
            {
                sortKey = tc.StaticTypeCheck(sortKey, SequenceType.OptionalAtomic,
                    () => new RoleDiagnostic(RoleDiagnostic.Instruction, "xsl:sort/select", 0, "XTTE1020"), visitor);
            }
            sortKeyDef.SetSortKey(sortKey, sortKeyDef.IsSetContextForSortKey);
            sortKeyDef.TypeCheck(visitor, contextInfo);
            if (sortKeyDef.IsFixed)
            {
                var comp = sortKeyDef.MakeComparator(visitor.StaticContext.MakeEarlyEvaluationContext());
                sortKeyDef.FinalComparator = comp;
                if (allKeysFixed)
                {
                    _comparators![i] = comp;
                }
            }
            if (sortKeyDef.IsSetContextForSortKey && !ExpressionTool.DependsOnFocus(sortKey))
            {
                visitor.StaticContext.IssueWarning(
                    "Sort key will have no effect because its value does not depend on the context item",
                    SaxonErrorCode.SXWN9033, sortKey.Location);
            }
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
        var cit = GetSortKeyDefinition(0).IsSetContextForSortKey
            ? visitor.Configuration.MakeContextItemStaticInfo(Select.ItemType)
            : contextInfo;
        foreach (var sortKeyDefinition in SortKeyDefinitionList)
        {
            var sortKey = sortKeyDefinition.SortKey.Optimize(visitor, cit);
            sortKeyDefinition.SetSortKey(sortKey, true);
        }
        return Value.Cardinality.AllowsMany(Select.Cardinality) ? this : Select;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var len = SortKeyDefinitionList.Size;
        var sk2 = new SortKeyDefinition[len];
        for (var i = 0; i < len; i++)
        {
            sk2[i] = GetSortKeyDefinition(i).CopyDefinition(rebindings);
        }
        var se2 = new SortExpression(Select.Copy(rebindings), new SortKeyDefinitionList(sk2));
        ExpressionTool.CopyLocationInfo(this, se2);
        se2._comparators = _comparators;
        return se2;
    }

    /// <summary>Whether an expression is one of the sort keys.</summary>
    /// <param name="child">The expression.</param>
    public bool IsSortKey(Expression child)
    {
        foreach (var sortKeyDefinition in SortKeyDefinitionList)
        {
            if (ReferenceEquals(sortKeyDefinition.SortKey, child))
            {
                return true;
            }
        }
        return false;
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality() => Select.Cardinality;

    /// <inheritdoc/>
    public override IItemType ItemType => Select.ItemType;

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties()
    {
        var props = 0;
        if (Select.HasSpecialProperty(StaticProperty.ContextDocumentNodeset))
        {
            props |= StaticProperty.ContextDocumentNodeset;
        }
        if (Select.HasSpecialProperty(StaticProperty.SingleDocumentNodeset))
        {
            props |= StaticProperty.SingleDocumentNodeset;
        }
        if (Select.HasSpecialProperty(StaticProperty.NoNodesNewlyCreated))
        {
            props |= StaticProperty.NoNodesNewlyCreated;
        }
        return props;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod;

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context)
    {
        var iter = Select.Iterate(context);
        return iter is EmptyIterator ? iter : IterateSorted(iter, context);
    }

    /// <summary>Sorts a sequence.</summary>
    /// <param name="iter">The sequence.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">A sort key can't be evaluated.</exception>
    public ISequenceIterator IterateSorted(ISequenceIterator iter, IXPathContext context)
    {
        var comps = _comparators;
        if (comps is null)
        {
            var len = SortKeyDefinitionList.Size;
            comps = new IAtomicComparer[len];
            for (var s = 0; s < len; s++)
            {
                comps[s] = GetSortKeyDefinition(s).FinalComparator ?? GetSortKeyDefinition(s).MakeComparator(context);
            }
        }
        MakeSortKeyEvaluators();
        var sorted = new SortedIterator(context, iter, this, comps, GetSortKeyDefinition(0).IsSetContextForSortKey);
        sorted.SetHostLanguage(PackageData.HostLanguage);
        return sorted;
    }

    /// <summary>Makes the evaluators for the sort keys, once.</summary>
    public void MakeSortKeyEvaluators()
    {
        lock (_lock)
        {
            if (_sortKeyEvaluators is null)
            {
                var len = SortKeyDefinitionList.Size;
                var evaluators = new ItemEvaluator[len];
                for (var s = 0; s < len; s++)
                {
                    evaluators[s] = GetSortKeyDefinition(s).SortKey.MakeElaborator().ElaborateForItem();
                }
                _sortKeyEvaluators = evaluators;
            }
        }
    }

    /// <inheritdoc/>
    public AtomicValue? EvaluateSortKey(int n, IXPathContext context) => (AtomicValue?)_sortKeyEvaluators![n](context);

    /// <inheritdoc/>
    public override string ToShortString() => "sort(" + BaseExpression.ToShortString() + ")";

    /// <summary>The sequence to sort.</summary>
    public Expression Select
    {
        get => _selectOp.ChildExpression;
        set => _selectOp.ChildExpression = value;
    }

    /// <summary>The sort keys.</summary>
    public SortKeyDefinitionList SortKeyDefinitionList
    {
        get => (SortKeyDefinitionList)_sortOp.ChildExpression;
        set => _sortOp.ChildExpression = value;
    }

    /// <summary>One of the sort keys.</summary>
    /// <param name="i">Its number, from 0.</param>
    public SortKeyDefinition GetSortKeyDefinition(int i) => SortKeyDefinitionList.GetSortKeyDefinition(i);

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new SortExprElaborator();

    /// <summary>The elaborator: it sorts what the base expression delivers.</summary>
    public class SortExprElaborator : PullElaborator
    {
        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (SortExpression)Expression;
            var baseEval = expr.BaseExpression.MakeElaborator().ElaborateForPull();
            return context => expr.IterateSorted(baseEval(context), context);
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("sort", this);
        output.SetChildRole("select");
        Select.Export(output);
        SortKeyDefinitionList.Export(output);
        output.EndElement();
    }
}
