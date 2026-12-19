// Ported from net/sf/saxon/expr/instruct/ForEachGroup.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>
/// The instruction <c>xsl:for-each-group</c>: it divides the selected items into groups and
/// evaluates its action once for each group, with the group's first item as the context item.
/// </summary>
/// <remarks>Tracing, streaming and <c>xsl:fork</c> aren't ported.</remarks>
internal class ForEachGroup : Instruction, ISortKeyEvaluator, IContextSwitchingExpression
{
    /// <summary>The <c>group-by</c> algorithm.</summary>
    public const int GroupBy = 0;

    /// <summary>The <c>group-adjacent</c> algorithm.</summary>
    public const int GroupAdjacent = 1;

    /// <summary>The <c>group-starting-with</c> algorithm.</summary>
    public const int GroupStarting = 2;

    /// <summary>The <c>group-ending-with</c> algorithm.</summary>
    public const int GroupEnding = 3;

    /// <summary>XSLT 4.0's <c>split-when</c> algorithm.</summary>
    public const int GroupSplitWhen = 4;

    private IStringCollator? _collator; // collation used for the grouping comparisons
    private IAtomicComparer[]? _sortComparators; // comparators used for sorting the groups
    private ItemEvaluator[]? _sortKeyEvaluators;
    private readonly Operand _selectOp;
    private readonly Operand _actionOp;
    private readonly Operand _keyOp;
    private Operand? _collationOp;
    private readonly Operand? _sortKeysOp;
    private readonly object _lock = new();

    /// <summary>Creates the instruction.</summary>
    /// <param name="select">The items to group.</param>
    /// <param name="action">The action for each group.</param>
    /// <param name="algorithm">The algorithm, such as <see cref="GroupBy"/>.</param>
    /// <param name="key">The grouping key, or the pattern for <see cref="GroupStarting"/> and <see cref="GroupEnding"/>.</param>
    /// <param name="collator">The collation, if known statically.</param>
    /// <param name="collationNameExpression">The collation's name, or null.</param>
    /// <param name="sortKeys">The <c>xsl:sort</c> keys, or null.</param>
    public ForEachGroup(Expression select, Expression action, int algorithm, Expression key, IStringCollator? collator,
                        Expression? collationNameExpression, SortKeyDefinitionList? sortKeys)
    {
        _selectOp = new Operand(this, select, OperandRole.FocusControllingSelect);
        _actionOp = new Operand(this, action, OperandRole.FocusControlledAction);
        var keyRole = algorithm is GroupEnding or GroupStarting ? OperandRole.Pattern : OperandRole.NewFocusAtomic;
        _keyOp = new Operand(this, key, keyRole);
        if (collationNameExpression is not null)
        {
            _collationOp = new Operand(this, collationNameExpression, OperandRole.SingleAtomic);
        }
        if (sortKeys is not null)
        {
            _sortKeysOp = new Operand(this, sortKeys, OperandRole.ConstrainedSingleAtomic);
        }
        Algorithm = algorithm;
        _collator = collator;
        foreach (var o in Operands())
        {
            AdoptChildExpression(o.ChildExpression);
        }
    }

    /// <inheritdoc/>
    public override int InstructionNameCode => StandardNames.XslForEachGroup;

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => OperandSparseList(_selectOp, _actionOp, _keyOp, _collationOp, _sortKeysOp);

    /// <inheritdoc/>
    public Expression SelectExpression
    {
        get => _selectOp.ChildExpression;
        set => _selectOp.ChildExpression = value;
    }

    /// <inheritdoc/>
    public Expression ActionExpression
    {
        get => _actionOp.ChildExpression;
        set => _actionOp.ChildExpression = value;
    }

    /// <summary>The algorithm, such as <see cref="GroupBy"/>.</summary>
    public int Algorithm { get; }

    /// <summary>The grouping key, or the pattern for <see cref="GroupStarting"/> and <see cref="GroupEnding"/>.</summary>
    public Expression GroupingKey
    {
        get => _keyOp.ChildExpression;
        set => _keyOp.ChildExpression = value;
    }

    /// <summary>The <c>xsl:sort</c> keys, or null.</summary>
    public SortKeyDefinitionList? SortKeyDefinitions => (SortKeyDefinitionList?)_sortKeysOp?.ChildExpression;

    /// <summary>The comparers for sorting the groups, if they could be made statically.</summary>
    public IReadOnlyList<IAtomicComparer>? SortKeyComparators => _sortComparators;

    /// <summary>The collation, if known statically.</summary>
    public IStringCollator? Collation => _collator;

    /// <summary>Whether the grouping key is composite.</summary>
    public bool IsComposite { get; set; }

    /// <summary>Whether the instruction is within <c>xsl:fork</c> (not ported; always false).</summary>
    public bool IsInFork { get; set; }

    /// <inheritdoc/>
    public override bool AllowExtractingCommonSubexpressions => false;

    /// <summary>The expression giving the collation's name, or null.</summary>
    public Expression? CollationNameExpression
    {
        get => _collationOp?.ChildExpression;
        set
        {
            if (_collationOp is null)
            {
                _collationOp = new Operand(this, value!, OperandRole.SingleAtomic);
            }
            else
            {
                _collationOp.ChildExpression = value!;
            }
        }
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        _selectOp.TypeCheck(visitor, contextInfo);
        _collationOp?.TypeCheck(visitor, contextInfo);
        var selectedItemType = SelectExpression.ItemType;
        if (selectedItemType == ErrorType.Instance)
        {
            return Literal.MakeEmptySequence();
        }
        FixupGroupReferences(this, this, selectedItemType, false);
        var cit = visitor.Configuration.MakeContextItemStaticInfo(selectedItemType).WithContextSetter(SelectExpression);
        _actionOp.TypeCheck(visitor, cit);
        _keyOp.TypeCheck(visitor, cit);
        if (Literal.IsEmptySequence(SelectExpression))
        {
            return SelectExpression;
        }
        if (Literal.IsEmptySequence(ActionExpression))
        {
            return ActionExpression;
        }
        if (SortKeyDefinitions is { } sortKeys)
        {
            var allFixed = true;
            foreach (var sk in sortKeys)
            {
                var sortKey = sk.SortKey;
                sortKey = sortKey.TypeCheck(visitor, cit);
                if (sk.IsBackwardsCompatible)
                {
                    sortKey = FirstItemExpression.MakeFirstItemExpression(sortKey);
                }
                else
                {
                    RoleDiagnostic Role() => new(RoleDiagnostic.Instruction, "xsl:sort/select", 0, "XTTE1020");
                    sortKey = CardinalityChecker.MakeCardinalityChecker(sortKey, StaticProperty.AllowsZeroOrOne, Role);
                }
                sk.SetSortKey(sortKey, true);
                sk.TypeCheck(visitor, contextInfo);
                if (sk.IsFixed)
                {
                    sk.FinalComparator = sk.MakeComparator(visitor.StaticContext.MakeEarlyEvaluationContext());
                }
                else
                {
                    allFixed = false;
                }
            }
            if (allFixed)
            {
                _sortComparators = new IAtomicComparer[sortKeys.Size];
                for (var i = 0; i < sortKeys.Size; i++)
                {
                    _sortComparators[i] = sortKeys.GetSortKeyDefinition(i).FinalComparator!;
                }
            }
        }
        return this;
    }

    // Ties each current-group() call to the for-each-group it belongs to
    private static void FixupGroupReferences(Expression? exp, ForEachGroup feg, IItemType selectedItemType, bool isInLoop)
    {
        if (exp is null)
        {
            // no action
        }
        else if (exp is CurrentGroupCall cgc)
        {
            cgc.SetControllingInstruction(feg, selectedItemType, isInLoop);
        }
        else if (exp is ForEachGroup feg2)
        {
            if (feg2 == feg)
            {
                FixupGroupReferences(feg2.ActionExpression, feg, selectedItemType, false);
            }
            else
            {
                FixupGroupReferences(feg2.SelectExpression, feg, selectedItemType, isInLoop);
                FixupGroupReferences(feg2.GroupingKey, feg, selectedItemType, isInLoop);
                if (feg2.SortKeyDefinitions is { } skds)
                {
                    foreach (var skd in skds)
                    {
                        FixupGroupReferences(skd.Order, feg, selectedItemType, isInLoop);
                        FixupGroupReferences(skd.CaseOrder, feg, selectedItemType, isInLoop);
                        FixupGroupReferences(skd.DataTypeExpression, feg, selectedItemType, isInLoop);
                        FixupGroupReferences(skd.Language, feg, selectedItemType, isInLoop);
                        FixupGroupReferences(skd.CollationNameExpression, feg, selectedItemType, isInLoop);
                        FixupGroupReferences(skd.Order, feg, selectedItemType, isInLoop);
                    }
                }
            }
        }
        else
        {
            foreach (var o in exp.Operands())
            {
                FixupGroupReferences(o.ChildExpression, feg, selectedItemType, isInLoop || o.IsHigherOrder);
            }
        }
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        _selectOp.Optimize(visitor, contextInfo);
        var selectedItemType = SelectExpression.ItemType;
        var sit = visitor.Configuration.MakeContextItemStaticInfo(selectedItemType).WithContextSetter(SelectExpression);
        _actionOp.Optimize(visitor, sit);
        _keyOp.Optimize(visitor, sit);
        if (Literal.IsEmptySequence(SelectExpression))
        {
            return SelectExpression;
        }
        if (Literal.IsEmptySequence(ActionExpression))
        {
            return ActionExpression;
        }
        if (SortKeyDefinitions is { } skds)
        {
            foreach (var skd in skds)
            {
                skd.SetSortKey(skd.SortKey.Optimize(visitor, sit), true);
            }
        }
        _collationOp?.Optimize(visitor, contextInfo);
        if (_collator is null && CollationNameExpression is StringLiteral literal)
        {
            var collation = literal.Stringify();
            try
            {
                var collationUri = new Uri(collation, UriKind.RelativeOrAbsolute);
                if (!collationUri.IsAbsoluteUri)
                {
                    var collationNameString = ResolveUri.MakeAbsolute(collation, StaticBaseUriString).ToString();
                    CollationNameExpression = new StringLiteral(collationNameString);
                    _collator = visitor.Configuration.GetCollation(collationNameString)
                                ?? throw new XPathException("Unknown collation " + Err.Wrap(collationNameString, Err.Uri))
                                    .WithErrorCode("XTDE1110").WithLocation(Location);
                }
            }
            catch (Exception e) when (e is UriFormatException or ArgumentException)
            {
                throw new XPathException("Collation name '" + CollationNameExpression + "' is not a valid URI")
                    .WithErrorCode("XTDE1110").WithLocation(Location);
            }
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        SortKeyDefinition[]? newKeyDef = null;
        if (SortKeyDefinitions is { } skds)
        {
            newKeyDef = new SortKeyDefinition[skds.Size];
            for (var i = 0; i < skds.Size; i++)
            {
                newKeyDef[i] = skds.GetSortKeyDefinition(i).CopyDefinition(rebindings);
            }
        }
        var feg = new ForEachGroup(SelectExpression.Copy(rebindings), ActionExpression.Copy(rebindings), Algorithm,
                                   GroupingKey.Copy(rebindings), _collator, CollationNameExpression?.Copy(rebindings),
                                   newKeyDef is null ? null : new SortKeyDefinitionList(newKeyDef));
        ExpressionTool.CopyLocationInfo(this, feg);
        feg.IsComposite = IsComposite;
        feg.IsInFork = IsInFork;
        FixupGroupReferences(feg, feg, SelectExpression.ItemType, false);
        return feg;
    }

    /// <inheritdoc/>
    public override IItemType ItemType => ActionExpression.ItemType;

    /// <inheritdoc/>
    public override int ComputeDependencies()
    {
        var dependencies = 0;
        dependencies |= SelectExpression.Dependencies;
        dependencies |= GroupingKey.Dependencies & ~StaticProperty.DependsOnFocus;
        dependencies |= ActionExpression.Dependencies & ~(StaticProperty.DependsOnFocus | StaticProperty.DependsOnCurrentGroup);
        if (SortKeyDefinitions is { } skds)
        {
            foreach (var skd in skds)
            {
                dependencies |= skd.SortKey.Dependencies & ~StaticProperty.DependsOnFocus;
                foreach (var e in new[] { skd.CaseOrder, skd.DataTypeExpression, skd.Order, skd.CollationNameExpression, skd.Stable, skd.Language })
                {
                    if (e is not null && e is not Literal)
                    {
                        dependencies |= e.Dependencies;
                    }
                }
            }
        }
        if (CollationNameExpression is not null)
        {
            dependencies |= CollationNameExpression.Dependencies;
        }
        return dependencies;
    }

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties()
    {
        var p = base.ComputeSpecialProperties();
        p |= ActionExpression.SpecialProperties & StaticProperty.AllNodesUntyped;
        return p;
    }

    /// <inheritdoc/>
    public override bool MayCreateNewNodes => (ActionExpression.SpecialProperties & StaticProperty.NoNodesNewlyCreated) == 0;

    // The collation, from the collation name evaluated at run time
    private IStringCollator GetCollator(IXPathContext context)
    {
        if (CollationNameExpression is null)
        {
            return CodepointCollator.Instance;
        }
        var collationValue = (StringValue)CollationNameExpression.EvaluateItem(context)!;
        var cname = collationValue.StringValue;
        try
        {
            return context.Configuration.GetCollation(cname, StaticBaseUriString, "FOCH0002");
        }
        catch (XPathException e) when (StackGuard.PassOn(e.WithLocation(Location)))
        {
            throw;
        }
    }

    // Makes the evaluators of the sort keys, once
    private void MakeSortKeyEvaluators()
    {
        lock (_lock)
        {
            if (_sortKeyEvaluators is null && SortKeyDefinitions is { } skds)
            {
                var evaluators = new ItemEvaluator[skds.Size];
                for (var s = 0; s < skds.Size; s++)
                {
                    evaluators[s] = skds.GetSortKeyDefinition(s).SortKey.MakeElaborator().ElaborateForItem();
                }
                _sortKeyEvaluators = evaluators;
            }
        }
    }

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => MakeElaborator().ElaborateForPull()(context);

    /// <inheritdoc/>
    public AtomicValue? EvaluateSortKey(int n, IXPathContext context) => (AtomicValue?)_sortKeyEvaluators![n](context);

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new ForEachGroupElaborator();

    /// <summary>The elaborator for <see cref="ForEachGroup"/>.</summary>
    public class ForEachGroupElaborator : PushElaborator
    {
        // Makes the iterator over the (unsorted) groups
        private PullEvaluator GetGroupIteratorProvider()
        {
            var expr = (ForEachGroup)Expression;
            var selectPull = expr.SelectExpression.MakeElaborator().ElaborateForPull();
            switch (expr.Algorithm)
            {
                case GroupBy:
                    return context =>
                    {
                        var coll = expr._collator ?? expr.GetCollator(context);
                        var c2 = context.NewMinorContext();
                        var population = c2.TrackFocus(selectPull(context));
                        return new GroupByIterator(population, expr.GroupingKey, c2, coll, expr.IsComposite);
                    };
                case GroupAdjacent:
                    return context =>
                    {
                        var coll = expr._collator ?? expr.GetCollator(context);
                        return new GroupAdjacentIterator(selectPull, expr.GroupingKey, context, coll, expr.IsComposite);
                    };
                case GroupStarting:
                    return context => new GroupStartingIterator(selectPull, (MatchPattern)expr.GroupingKey, context);
                case GroupEnding:
                    return context => new GroupEndingIterator(selectPull, (MatchPattern)expr.GroupingKey, context);
                case GroupSplitWhen:
                    return context =>
                    {
                        var breakWhen = (IFunctionItem)expr.GroupingKey.EvaluateItem(context)!;
                        return new GroupBreakingIterator(selectPull, breakWhen, context);
                    };
                default:
                    throw new InvalidOperationException("Unknown grouping algorithm");
            }
        }

        // Makes the iterator over the groups, sorted if there are sort keys
        private PullEvaluator GetSortedGroupIteratorProvider()
        {
            var expr = (ForEachGroup)Expression;
            if (expr.SortKeyDefinitions is not { } skds)
            {
                return GetGroupIteratorProvider();
            }
            if (expr._sortComparators is null)
            {
                return context =>
                {
                    var xpc = context.NewMinorContext();
                    var comps = new IAtomicComparer[skds.Size];
                    for (var s = 0; s < skds.Size; s++)
                    {
                        comps[s] = skds.GetSortKeyDefinition(s).MakeComparator(xpc);
                    }
                    var grouper = GetGroupIteratorProvider();
                    return new SortedGroupIterator(xpc, (IGroupIterator)grouper(xpc), expr, comps);
                };
            }
            var fixedComps = expr._sortComparators;
            var fixedGrouper = GetGroupIteratorProvider();
            return context =>
            {
                var xpc = context.NewMinorContext();
                return new SortedGroupIterator(xpc, (IGroupIterator)fixedGrouper(xpc), expr, fixedComps);
            };
        }

        /// <inheritdoc/>
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (ForEachGroup)Expression;
            expr.MakeSortKeyEvaluators();
            var grouper = GetSortedGroupIteratorProvider();
            var action = expr.ActionExpression.MakeElaborator().ElaborateForPush();
            return (output, context) =>
            {
                var pipe = output.PipelineConfiguration;
                var groupIterator = (IGroupIterator)grouper(context);
                var c2 = context.NewContext();
                c2.Origin = expr;
                var focusIterator = c2.TrackFocus(groupIterator);
                c2.SetCurrentGroupIterator(groupIterator);
                c2.SetCurrentTemplateRule(null);
                pipe.XPathContext = c2;
                var controller = context.Controller!;
                if (controller.IsTracing)
                {
                    var listener = controller.TraceListener!;
                    IItem? item;
                    while ((item = focusIterator.Next()) is not null)
                    {
                        listener.StartCurrentItem(item);
                        Expression.DispatchTailCall(action(output, c2));
                        listener.EndCurrentItem(item);
                    }
                }
                else
                {
                    while (focusIterator.Next() is not null)
                    {
                        Expression.DispatchTailCall(action(output, c2));
                    }
                }
                pipe.XPathContext = context;
                return null;
            };
        }

        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (ForEachGroup)Expression;
            expr.MakeSortKeyEvaluators();
            var grouper = GetSortedGroupIteratorProvider();
            var action = expr.ActionExpression.MakeElaborator().ElaborateForPull();
            return context =>
            {
                var master = (IGroupIterator)grouper(context);
                var c2 = context.NewContext();
                c2.Origin = expr;
                c2.TrackFocus(master);
                c2.SetCurrentGroupIterator(master);
                c2.SetCurrentTemplateRule(null);
                return new ContextMappingIterator(cxt => action(cxt), c2);
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("forEachGroup", this);
        output.EmitAttribute("algorithm", Algorithm switch
        {
            GroupBy => "by",
            GroupAdjacent => "adjacent",
            GroupStarting => "starting",
            GroupEnding => "ending",
            GroupSplitWhen => "split",
            _ => "** unknown algorithm **",
        });
        var flags = "";
        if (IsComposite)
        {
            flags = "c";
        }
        if (IsInFork)
        {
            flags += "k";
        }
        if (flags.Length != 0)
        {
            output.EmitAttribute("flags", flags);
        }
        output.SetChildRole("select");
        SelectExpression.Export(output);
        output.SetChildRole(Algorithm == GroupBy || Algorithm == GroupAdjacent || Algorithm == GroupSplitWhen ? "key" : "match");
        GroupingKey.Export(output);
        if (SortKeyDefinitions is not null)
        {
            output.SetChildRole("sort");
            SortKeyDefinitions.Export(output);
        }
        if (CollationNameExpression is not null)
        {
            output.SetChildRole("collation");
            CollationNameExpression.Export(output);
        }
        output.SetChildRole("content");
        ActionExpression.Export(output);
        output.EndElement();
    }
}
