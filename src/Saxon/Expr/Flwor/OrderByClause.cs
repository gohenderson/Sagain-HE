// Ported from net/sf/saxon/expr/flwor/OrderByClause.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Trace;
using Sagain.Value;

namespace Sagain.Expr.Flwor;

/// <summary>An <c>order by</c> clause of a FLWOR expression.</summary>
internal class OrderByClause : Clause
{
    /// <summary>The role of the operand holding the sort keys.</summary>
    public static readonly OperandRole SortKeysRole = new(OperandRole.HigherOrder | OperandRole.ConstrainedClass,
        OperandUsage.Navigation, SequenceType.AnySequence, expr => expr is SortKeyDefinitionList);

    private readonly Operand _sortKeysOp;
    private readonly Operand _tupleOp;
    private IAtomicComparer[]? _comparators;

    /// <summary>Creates the clause.</summary>
    /// <param name="flwor">The FLWOR expression.</param>
    /// <param name="sortKeys">The sort keys, most significant first.</param>
    /// <param name="tupleExpression">The variables of the tuples it sorts.</param>
    public OrderByClause(FlworExpression flwor, SortKeyDefinition[] sortKeys, TupleExpression tupleExpression)
    {
        _sortKeysOp = new Operand(flwor, new SortKeyDefinitionList(sortKeys), SortKeysRole);
        _tupleOp = new Operand(flwor, tupleExpression, OperandRole.FlworTupleConstrained);
    }

    /// <inheritdoc/>
    public override ClauseName ClauseKey => ClauseName.OrderBy;

    /// <inheritdoc/>
    public override bool ContainsNonInlineableVariableReference(IBinding binding) => TupleExpression.IncludesBinding(binding);

    /// <inheritdoc/>
    public override Clause Copy(FlworExpression flwor, RebindingMap rebindings)
    {
        var sortKeys = SortKeyDefinitions;
        var sk2 = new SortKeyDefinition[sortKeys.Size];
        for (var i = 0; i < sortKeys.Size; i++)
        {
            sk2[i] = sortKeys.GetSortKeyDefinition(i).CopyDefinition(rebindings);
        }
        return new OrderByClause(flwor, sk2, (TupleExpression)TupleExpression.Copy(rebindings))
        {
            Location = Location,
            PackageData = PackageData,
            _comparators = _comparators,
        };
    }

    /// <summary>The sort keys.</summary>
    public SortKeyDefinitionList SortKeyDefinitions => (SortKeyDefinitionList)_sortKeysOp.ChildExpression;

    /// <summary>The comparers of the sort keys, made at compile time; null unless every key's settings are fixed.</summary>
    public IReadOnlyList<IAtomicComparer>? AtomicComparers => _comparators;

    /// <summary>The variables of the tuples it sorts.</summary>
    public TupleExpression TupleExpression => (TupleExpression)_tupleOp.ChildExpression;

    /// <inheritdoc/>
    public override TuplePull GetPullStream(TuplePull source, IXPathContext context) =>
        new OrderByClausePull(source, TupleExpression, this, context);

    /// <inheritdoc/>
    public override TuplePush GetPushStream(TuplePush destination, Event.IOutputter output, IXPathContext context) =>
        new OrderByClausePush(output, destination, TupleExpression, this, context);

    /// <inheritdoc/>
    public override void ProcessOperands(OperandProcessor processor)
    {
        if (processor is null)
        {
            throw new ArgumentNullException(nameof(processor));
        }
        processor(_tupleOp);
        processor(_sortKeysOp);
    }

    /// <inheritdoc/>
    public override void TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var sortKeys = SortKeyDefinitions;
        var allKeysFixed = true;
        foreach (var sk in sortKeys)
        {
            if (!sk.IsFixed)
            {
                allKeysFixed = false;
                break;
            }
        }
        if (allKeysFixed)
        {
            _comparators = new IAtomicComparer[sortKeys.Size];
        }
        var i = 0;
        var tc = visitor.Configuration.GetTypeChecker(false);
        foreach (var skd in sortKeys)
        {
            var sortKey = skd.SortKey;
            var pos = i;
            RoleDiagnostic Role() => new(RoleDiagnostic.OrderBy, "", pos, "XPTY0004");
            sortKey = tc.StaticTypeCheck(sortKey, SequenceType.OptionalAtomic, Role, visitor);
            skd.SetSortKey(sortKey, false);
            skd.TypeCheck(visitor, contextInfo);
            if (skd.IsFixed)
            {
                var comp = skd.MakeComparator(visitor.StaticContext.MakeEarlyEvaluationContext());
                skd.FinalComparator = comp;
                if (allKeysFixed)
                {
                    _comparators![i] = comp;
                }
            }
            i++;
        }
    }

    /// <inheritdoc/>
    public override string ToString() => "order by ... ";

    /// <summary>Evaluates a sort key for the current tuple.</summary>
    /// <param name="n">The key's position, from 0.</param>
    /// <param name="c">The dynamic context.</param>
    public AtomicValue? EvaluateSortKey(int n, IXPathContext c) =>
        (AtomicValue?)SortKeyDefinitions.GetSortKeyDefinition(n).SortKey.EvaluateItem(c);

    /// <inheritdoc/>
    public override void Explain(ExpressionPresenter output)
    {
        output.StartElement("order-by");
        foreach (var k in SortKeyDefinitions)
        {
            output.StartSubsidiaryElement("key");
            k.SortKey.Export(output);
            output.EndSubsidiaryElement();
        }
        output.EndElement();
    }
}
