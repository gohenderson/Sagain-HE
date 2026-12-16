// Ported from net/sf/saxon/expr/sort/MergeInstr.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr.Accum;
using Sagain.Expr.Elab;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>The <c>xsl:merge</c> instruction.</summary>
/// <remarks>
/// Not ported: streamed merge sources (<c>prepareForStreaming</c>, <c>getStreamerName</c>:
/// Saxon-HE has no streaming), validation of the documents read by <c>for-each-source</c>
/// (<c>checkPermittedContents</c>: Saxon-HE has no schemas).
/// <c>MergeSource</c>'s <c>copy</c>, <c>setRowSelect</c>, <c>getMergeKeyDefinitionSet</c> and
/// <c>setMergeKeyDefinitionSet</c> are <see cref="MergeSource.CopyMergeSource"/>,
/// <see cref="MergeSource.InitRowSelect"/> and <see cref="MergeSource.MergeKeyDefinitions"/>
/// (Java override not needed: <c>copy</c>, <c>setRowSelect</c>, <c>getMergeKeyDefinitionSet</c>,
/// <c>setMergeKeyDefinitionSet</c>, renamed). The Java's <c>getLastPositionFinder</c>
/// is the private class <c>MergeLastPositionFinder</c> (Java override not needed:
/// <c>getLastPositionFinder</c>, the class does it). The merge inputs are
/// read through <see cref="IMergeInputIterator"/>s, where the Java wraps each item and its keys
/// in an item (<c>ObjectValue</c>) to use sequence iterators.
/// </remarks>
internal class MergeInstr : Instruction
{
    private MergeSource[] _mergeSources = [];
    private Operand? _actionOp;
    private readonly List<Operand> _keyOperands = [];

    private static readonly OperandRole RowSelect =
        new(OperandRole.UsesNewFocus | OperandRole.HigherOrder, OperandUsage.Inspection, SequenceType.AnySequence);

    /// <summary>One <c>xsl:merge-source</c>: where its items come from, and their merge keys.</summary>
    public class MergeSource
    {
        private readonly MergeInstr _instruction;

        /// <summary>Makes a merge source of an instruction, with no expressions yet.</summary>
        /// <param name="instruction">The instruction.</param>
        public MergeSource(MergeInstr instruction) => _instruction = instruction;

        /// <summary>Makes a merge source of an instruction.</summary>
        /// <param name="instruction">The instruction.</param>
        /// <param name="forEachItem">The <c>for-each-item</c> expression, or null.</param>
        /// <param name="forEachStream">The <c>for-each-source</c> expression, or null.</param>
        /// <param name="rSelect">The <c>select</c> expression, which selects the items.</param>
        /// <param name="name">The source's name, or null.</param>
        /// <param name="sKeys">The merge keys.</param>
        /// <param name="baseUri">The base URI of the <c>xsl:merge-source</c> element.</param>
        public MergeSource(MergeInstr instruction, Expression? forEachItem, Expression? forEachStream,
            Expression? rSelect, string? name, SortKeyDefinitionList sKeys, string? baseUri)
        {
            _instruction = instruction;
            if (forEachItem is not null)
            {
                InitForEachItem(instruction, forEachItem);
            }
            if (forEachStream is not null)
            {
                InitForEachStream(instruction, forEachStream);
            }
            if (rSelect is not null)
            {
                InitRowSelect(instruction, rSelect);
            }
            SourceName = name;
            MergeKeyDefinitions = sKeys;
            BaseUri = baseUri;
        }

        /// <summary>Where the source is in the stylesheet.</summary>
        public Sagain.Api.ILocation? Location { get; set; }

        internal Operand? ForEachItemOp { get; private set; }

        internal Operand? ForEachStreamOp { get; private set; }

        internal Operand? RowSelectOp { get; private set; }

        /// <summary>The source's name, or null.</summary>
        public string? SourceName { get; set; }

        /// <summary>The merge keys.</summary>
        public SortKeyDefinitionList MergeKeyDefinitions { get; set; } = new([]);

        /// <summary>The base URI of the <c>xsl:merge-source</c> element.</summary>
        public string? BaseUri { get; set; }

        /// <summary>The validation mode for the documents read (Saxon-HE: strip or preserve).</summary>
        public int Validation { get; set; }

        /// <summary>The type to validate against (always null in Saxon-HE).</summary>
        public ISchemaType? SchemaType { get; set; }

        /// <summary>Whether the source is to be streamed (never, in Saxon-HE).</summary>
        public bool Streamable { get; private set; }

        /// <summary>The accumulators that apply to the documents read, or null.</summary>
        public ISet<Accumulator>? Accumulators { get; set; }

        /// <summary>Sets the <c>for-each-item</c> expression.</summary>
        /// <param name="instruction">The instruction.</param>
        /// <param name="forEachItem">The expression.</param>
        public void InitForEachItem(MergeInstr instruction, Expression forEachItem) =>
            ForEachItemOp = new Operand(instruction, forEachItem, OperandRole.Inspect);

        /// <summary>Sets the <c>for-each-source</c> expression.</summary>
        /// <param name="instruction">The instruction.</param>
        /// <param name="forEachStream">The expression.</param>
        public void InitForEachStream(MergeInstr instruction, Expression forEachStream) =>
            ForEachStreamOp = new Operand(instruction, forEachStream, OperandRole.Inspect);

        /// <summary>Sets the <c>select</c> expression.</summary>
        /// <param name="instruction">The instruction.</param>
        /// <param name="rowSelect">The expression.</param>
        public void InitRowSelect(MergeInstr instruction, Expression rowSelect) =>
            RowSelectOp = new Operand(instruction, rowSelect, RowSelect);

        /// <summary>Says whether the source is to be streamed.</summary>
        /// <remarks>
        /// Saxon-HE never asks for streaming (<c>streamable="yes"</c> is ignored with a
        /// warning), so the Java's fallback to a snapshot of each item, under the
        /// <c>STREAMING_FALLBACK</c> feature, isn't ported.
        /// </remarks>
        /// <param name="streamable">Whether to stream.</param>
        public void SetStreamable(bool streamable)
        {
            _ = _instruction;
            Streamable = streamable;
        }

        /// <summary>A copy of the source, for a copy of the instruction.</summary>
        /// <param name="newInstr">The copy of the instruction.</param>
        /// <param name="rebindings">The variables rebound so far.</param>
        public MergeSource CopyMergeSource(MergeInstr newInstr, RebindingMap rebindings)
        {
            var newKeyDef = new SortKeyDefinition[MergeKeyDefinitions.Size];
            for (var i = 0; i < MergeKeyDefinitions.Size; i++)
            {
                newKeyDef[i] = MergeKeyDefinitions.GetSortKeyDefinition(i).CopyDefinition(rebindings);
            }
            return new MergeSource(newInstr, ForEachItem?.Copy(rebindings), ForEachSource?.Copy(rebindings),
                RowSelectExpression.Copy(rebindings), SourceName, new SortKeyDefinitionList(newKeyDef), BaseUri)
            {
                Validation = Validation,
                SchemaType = SchemaType,
                Streamable = Streamable,
                Location = Location,
                Accumulators = Accumulators,
            };
        }

        /// <summary>The <c>for-each-item</c> expression, or null.</summary>
        public Expression? ForEachItem => ForEachItemOp?.ChildExpression;

        /// <summary>The <c>for-each-source</c> expression, or null.</summary>
        public Expression? ForEachSource => ForEachStreamOp?.ChildExpression;

        /// <summary>Replaces the <c>for-each-source</c> expression.</summary>
        /// <param name="forEachStream">The new expression, or null to leave it.</param>
        public void SetForEachStream(Expression? forEachStream)
        {
            if (forEachStream is not null)
            {
                ForEachStreamOp!.ChildExpression = forEachStream;
            }
        }

        /// <summary>The <c>select</c> expression (Java <c>getRowSelect</c>).</summary>
        public Expression RowSelectExpression
        {
            get => RowSelectOp!.ChildExpression;
            set => RowSelectOp!.ChildExpression = value;
        }
    }

    /// <summary>Sets the sources and the action.</summary>
    /// <param name="mSources">The merge sources.</param>
    /// <param name="action">The <c>xsl:merge-action</c>'s content.</param>
    /// <returns>This instruction.</returns>
    public MergeInstr Init(MergeSource[] mSources, Expression action)
    {
        _actionOp = new Operand(this, action, OperandRole.FocusControlledAction);
        _mergeSources = mSources ?? throw new ArgumentNullException(nameof(mSources));
        _keyOperands.Clear();
        foreach (var mSource in mSources)
        {
            AdoptChildExpression(mSource.ForEachItem);
            AdoptChildExpression(mSource.ForEachSource);
            AdoptChildExpression(mSource.RowSelectOp?.ChildExpression);
            // The Java makes this operand afresh each time it lists the operands
            _keyOperands.Add(new Operand(this, mSource.MergeKeyDefinitions, OperandRole.SingleAtomic));
        }
        AdoptChildExpression(action);
        return this;
    }

    /// <summary>The merge sources.</summary>
    public IReadOnlyList<MergeSource> MergeSources => _mergeSources;

    /// <summary>The <c>xsl:merge-action</c>'s content.</summary>
    public Expression Action
    {
        get => _actionOp!.ChildExpression;
        set => _actionOp!.ChildExpression = value;
    }

    /// <inheritdoc/>
    public override int InstructionNameCode => StandardNames.XslMerge;

    /// <inheritdoc/>
    public override bool AllowExtractingCommonSubexpressions => false;

    /// <inheritdoc/>
    public override IItemType ItemType => Action.ItemType;

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var config = visitor.Configuration;
        var th = config.TypeHierarchy;
        var tc = config.GetTypeChecker(false);
        IItemType? inputType = null;
        foreach (var mergeSource in _mergeSources)
        {
            var rowContextItemType = contextInfo;
            if (mergeSource.ForEachItem is not null)
            {
                mergeSource.ForEachItemOp!.TypeCheck(visitor, contextInfo);
                rowContextItemType = config.MakeContextItemStaticInfo(mergeSource.ForEachItem.ItemType);
            }
            else if (mergeSource.ForEachSource is not null)
            {
                mergeSource.ForEachStreamOp!.TypeCheck(visitor, contextInfo);
                RoleDiagnostic Role() => new(RoleDiagnostic.Instruction, "xsl:merge/for-each-source", 0);
                mergeSource.SetForEachStream(tc.StaticTypeCheck(mergeSource.ForEachSource, SequenceType.StringSequence, Role, visitor));
                rowContextItemType = config.MakeContextItemStaticInfo(NodeKindType.Document);
            }
            mergeSource.RowSelectOp!.TypeCheck(visitor, rowContextItemType);
            var rowItemType = mergeSource.RowSelectExpression.ItemType;
            inputType = inputType is null ? rowItemType : SaxonType.GetCommonSuperType(inputType, rowItemType, th);
            var cit = config.MakeContextItemStaticInfo(inputType);
            foreach (var skd in mergeSource.MergeKeyDefinitions)
            {
                var sortKey = skd.SortKey;
                sortKey = sortKey.TypeCheck(visitor, cit);
                if (sortKey is not null && visitor.StaticContext.XPathVersion < 40)
                {
                    RoleDiagnostic KeyRole() => new(RoleDiagnostic.Instruction, "xsl:merge-key/select", 0, "XTTE1020");
                    sortKey = CardinalityChecker.MakeCardinalityChecker(sortKey, StaticProperty.AllowsZeroOrOne, KeyRole);
                    skd.SetSortKey(sortKey, true);
                }
                skd.Language = skd.Language.TypeCheck(visitor, config.MakeContextItemStaticInfo(inputType));
                skd.Order = skd.Order.TypeCheck(visitor, cit);
                if (skd.CollationNameExpression is { } coll)
                {
                    skd.CollationNameExpression = coll.TypeCheck(visitor, cit);
                }
                skd.CaseOrder = skd.CaseOrder.TypeCheck(visitor, cit);
                if (skd.DataTypeExpression is { } dt)
                {
                    skd.DataTypeExpression = dt.TypeCheck(visitor, cit);
                }
            }
        }
        _actionOp!.TypeCheck(visitor, config.MakeContextItemStaticInfo(inputType!));
        if (Literal.IsEmptySequence(Action))
        {
            return Action;
        }
        if (_mergeSources.Length == 1 && Literal.IsEmptySequence(_mergeSources[0].RowSelectExpression))
        {
            return _mergeSources[0].RowSelectExpression;
        }
        FixupGroupReferences();
        return this;
    }

    /// <summary>Ties each <c>current-merge-group()</c> and <c>current-merge-key()</c> call in the action to this instruction.</summary>
    public void FixupGroupReferences() => FixupGroupReferences(this, this, false);

    private static void FixupGroupReferences(Expression? exp, MergeInstr instr, bool isInLoop)
    {
        if (exp is null)
        {
            // no action
        }
        else if (exp.IsCallOn<CurrentMergeGroup>())
        {
            var fn = (CurrentMergeGroup)((SystemFunctionCall)exp).TargetFunction;
            fn.SetControllingInstruction(instr, isInLoop);
        }
        else if (exp.IsCallOn<CurrentMergeKey>())
        {
            var fn = (CurrentMergeKey)((SystemFunctionCall)exp).TargetFunction;
            fn.SetControllingInstruction(instr);
        }
        else if (exp is MergeInstr instr2)
        {
            if (instr2 == instr)
            {
                FixupGroupReferences(instr2.Action, instr, false);
            }
            else
            {
                foreach (var m in instr2.MergeSources)
                {
                    foreach (var skd in m.MergeKeyDefinitions)
                    {
                        FixupGroupReferences(skd.Order, instr, isInLoop);
                        FixupGroupReferences(skd.CaseOrder, instr, isInLoop);
                        FixupGroupReferences(skd.DataTypeExpression, instr, isInLoop);
                        FixupGroupReferences(skd.Language, instr, isInLoop);
                        FixupGroupReferences(skd.CollationNameExpression, instr, isInLoop);
                        FixupGroupReferences(skd.Order, instr, isInLoop);
                    }
                    if (m.ForEachItemOp is not null)
                    {
                        FixupGroupReferences(m.ForEachItem, instr, isInLoop);
                    }
                    if (m.ForEachStreamOp is not null)
                    {
                        FixupGroupReferences(m.ForEachSource, instr, isInLoop);
                    }
                    if (m.RowSelectOp is not null)
                    {
                        FixupGroupReferences(m.RowSelectExpression, instr, isInLoop);
                    }
                }
            }
        }
        else
        {
            foreach (var o in exp.Operands())
            {
                FixupGroupReferences(o.ChildExpression, instr, isInLoop || o.IsEvaluatedRepeatedly);
            }
        }
    }

    /// <inheritdoc/>
    public sealed override bool MayCreateNewNodes => (Action.SpecialProperties & StaticProperty.NoNodesNewlyCreated) == 0;

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var config = visitor.Configuration;
        var th = config.TypeHierarchy;
        IItemType? inputType = null;
        foreach (var mergeSource in _mergeSources)
        {
            var rowContextItemType = contextInfo;
            if (mergeSource.ForEachItem is not null)
            {
                mergeSource.ForEachItemOp!.Optimize(visitor, contextInfo);
                rowContextItemType = config.MakeContextItemStaticInfo(mergeSource.ForEachItem.ItemType);
            }
            else if (mergeSource.ForEachSource is not null)
            {
                mergeSource.ForEachStreamOp!.Optimize(visitor, contextInfo);
                rowContextItemType = config.MakeContextItemStaticInfo(NodeKindType.Document);
            }
            mergeSource.RowSelectOp!.Optimize(visitor, rowContextItemType);
            var rowItemType = mergeSource.RowSelectExpression.ItemType;
            inputType = inputType is null ? rowItemType : SaxonType.GetCommonSuperType(inputType, rowItemType, th);
        }
        var cit = config.MakeContextItemStaticInfo(inputType!);
        Action = Action.Optimize(visitor, cit);
        if (Literal.IsEmptySequence(Action))
        {
            return Action;
        }
        if (_mergeSources.Length == 1 && Literal.IsEmptySequence(_mergeSources[0].RowSelectExpression))
        {
            return _mergeSources[0].RowSelectExpression;
        }
        return this;
    }

    private static void CheckMergeAtt(SortKeyDefinition[] sortKeyDefs)
    {
        for (var i = 1; i < sortKeyDefs.Length; i++)
        {
            if (!sortKeyDefs[0].IsEqual(sortKeyDefs[i]))
            {
                throw new XPathException("Corresponding xsl:merge-key attributes in different xsl:merge-source elements " +
                                         "do not have the same effective values", "XTDE2210");
            }
        }
    }

    // Counts the groups (for last() in the action) by merging the inputs again.
    private sealed class MergeLastPositionFinder(MergeInstr instr, IXPathContext context) : ILastPositionFinder
    {
        private int _last = -1;

        public bool SupportsGetLength => true;

        public int GetLength()
        {
            if (_last >= 0)
            {
                return _last;
            }
            var comps = instr.GetComparators(context);
            // (The Java also makes a context with the current merge group iterator, and doesn't use it.)
            var inputIterator = instr.GetMergedInputIterator(context, comps);
            using var groups = new MergeGroupingIterator(inputIterator, GetComparer(instr._mergeSources[0].MergeKeyDefinitions, comps), null);
            var count = 0;
            while (groups.Next() is not null)
            {
                count++;
            }
            return _last = count;
        }
    }

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => MakeElaborator().ElaborateForPull()(context);

    private IMergeInputIterator GetMergedInputIterator(IXPathContext context, IAtomicComparer[] comps)
    {
        IMergeInputIterator? inputIterator = null;
        foreach (var ms in _mergeSources)
        {
            if (ms.ForEachSource is not null)
            {
                var uriIter = ms.ForEachSource.Iterate(context);
                var controller = (XsltController)context.Controller!;
                var accumulatorManager = controller.AccumulatorManager;
                var anchorsIter = ItemMappingIterator.Map(uriIter, baseItem =>
                {
                    var uri = baseItem.StringValue;
                    var node = DocumentFn.MakeDoc(uri, RetainedStaticContext!.StaticBaseUriString, true, context, true);
                    if (node is not null)
                    {
                        accumulatorManager.SetApplicableAccumulators(node.TreeInfo, ms.Accumulators);
                    }
                    return node;
                });
                var c2 = context.NewMinorContext();
                var anchorsIterFocus = c2.TrackFocus(anchorsIter);
                while (anchorsIterFocus.Next() is not null)
                {
                    var c4 = c2.NewMinorContext();
                    var rows = c4.TrackFocus(ms.RowSelectExpression.Iterate(c2));
                    var addMergeKeys = new MergeKeyMappingFunction(c4, ms);
                    inputIterator = MakeMergeIterator(inputIterator, comps, ms, new RowIterator(rows, addMergeKeys));
                }
            }
            else if (ms.ForEachItem is not null)
            {
                var anchorsIter = ms.ForEachItem.Iterate(context);
                var c2 = context.NewMinorContext();
                var anchorsIterFocus = c2.TrackFocus(anchorsIter);
                while (anchorsIterFocus.Next() is not null)
                {
                    inputIterator = GetInputIterator(comps, inputIterator, ms, c2);
                }
            }
            else
            {
                inputIterator = GetInputIterator(comps, inputIterator, ms, context);
            }
        }
        return inputIterator ?? new RowIterator(null, null);
    }

    private static IMergeInputIterator GetInputIterator(IAtomicComparer[] comps, IMergeInputIterator? inputIterator, MergeSource ms, IXPathContext c2)
    {
        var c4 = c2.NewMinorContext();
        c4.TemporaryOutputState = StandardNames.XslMergeKey;
        var rows = c4.TrackFocus(ms.RowSelectExpression.Iterate(c2));
        var addMergeKeys = new MergeKeyMappingFunction(c4, ms);
        return MakeMergeIterator(inputIterator, comps, ms, new RowIterator(rows, addMergeKeys));
    }

    // The comparers of the merge keys, after checking that the sources' keys agree. (Like the
    // Java, this works them out on each evaluation.)
    private IAtomicComparer[] GetComparators(IXPathContext context)
    {
        var tempSKeys = new SortKeyDefinition[_mergeSources.Length];
        var keyCount = _mergeSources[0].MergeKeyDefinitions.Size;
        for (var i = 0; i < keyCount; i++)
        {
            for (var j = 0; j < _mergeSources.Length; j++)
            {
                tempSKeys[j] = _mergeSources[j].MergeKeyDefinitions.GetSortKeyDefinition(i).Fix(context);
            }
            CheckMergeAtt(tempSKeys);
        }
        var comps = new IAtomicComparer[keyCount];
        for (var s = 0; s < keyCount; s++)
        {
            var skd = _mergeSources[0].MergeKeyDefinitions.GetSortKeyDefinition(s);
            comps[s] = skd.FinalComparator ?? skd.MakeComparator(context);
        }
        return comps;
    }

    private static IMergeInputIterator MakeMergeIterator(IMergeInputIterator? result, IAtomicComparer[] comps, MergeSource ms,
        IMergeInputIterator contextMapKeysItr) =>
        result is null ? contextMapKeysItr : new MergeIterator(result, contextMapKeysItr, GetComparer(ms.MergeKeyDefinitions, comps));

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands()
    {
        var list = new List<Operand>(6);
        if (_actionOp is not null)
        {
            list.Add(_actionOp);
        }
        for (var i = 0; i < _mergeSources.Length; i++)
        {
            var ms = _mergeSources[i];
            if (ms.ForEachItemOp is not null)
            {
                list.Add(ms.ForEachItemOp);
            }
            if (ms.ForEachStreamOp is not null)
            {
                list.Add(ms.ForEachStreamOp);
            }
            if (ms.RowSelectOp is not null)
            {
                list.Add(ms.RowSelectOp);
            }
            list.Add(_keyOperands[i]);
        }
        return list;
    }

    /// <summary>The first merge key of the first source.</summary>
    public Expression GroupingKey => _mergeSources[0].MergeKeyDefinitions.GetSortKeyDefinition(0).SortKey;

    /// <summary>Compares two items by their merge keys, key by key.</summary>
    /// <param name="sKeys">The merge keys.</param>
    /// <param name="comps">How each key's values compare.</param>
    public static IComparer<ItemWithMergeKeys> GetComparer(SortKeyDefinitionList sKeys, IAtomicComparer[] comps) =>
        Comparer<ItemWithMergeKeys>.Create((aItem, bItem) =>
        {
            for (var i = 0; i < sKeys.Size; i++)
            {
                var val = Ma.Arrays.ArraySort.CompareSortKeys(aItem.SortKeyValues[i], bItem.SortKeyValues[i], comps[i]);
                if (val != 0)
                {
                    return val;
                }
            }
            return 0;
        });

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var newMerge = new MergeInstr();
        var c2 = new MergeSource[_mergeSources.Length];
        var a2 = Action.Copy(rebindings);
        for (var c = 0; c < _mergeSources.Length; c++)
        {
            c2[c] = _mergeSources[c].CopyMergeSource(newMerge, rebindings);
        }
        return newMerge.Init(c2, a2);
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new MergeInstrElaborator();

    /// <summary>Adds the merge keys to each item of a merge source.</summary>
    public sealed class MergeKeyMappingFunction : IDisposable
    {
        private readonly MergeSource _ms;
        private readonly IXPathContext _keyContext;
        private readonly ManualIterator _manualIterator;

        /// <summary>Makes the function for a source.</summary>
        /// <param name="baseContext">The context the source's items are selected in.</param>
        /// <param name="ms">The source.</param>
        public MergeKeyMappingFunction(IXPathContext baseContext, MergeSource ms)
        {
            _ms = ms ?? throw new ArgumentNullException(nameof(ms));
            var keyContext = (baseContext ?? throw new ArgumentNullException(nameof(baseContext))).NewMinorContext();
            keyContext.TemporaryOutputState = StandardNames.XslMergeKey;
            _manualIterator = new ManualIterator { Position = 1 };
            keyContext.CurrentIterator = _manualIterator;
            _keyContext = keyContext;
        }

        /// <summary>An item with the values of its merge keys.</summary>
        /// <param name="currentItem">The item.</param>
        public ItemWithMergeKeys Map(IItem currentItem)
        {
            _manualIterator.SetContextItem(currentItem);
            return new ItemWithMergeKeys(currentItem, _ms.MergeKeyDefinitions, _ms.SourceName, _keyContext);
        }

        /// <inheritdoc/>
        public void Dispose() => _manualIterator.Dispose();
    }

    // The items of a merge source with their keys (the Java maps the items to wrapped items
    // with a ContextMappingIterator). Null arguments make an empty iterator.
    private sealed class RowIterator(ISequenceIterator? rows, MergeKeyMappingFunction? mapper) : IMergeInputIterator
    {
        public ItemWithMergeKeys? Next()
        {
            var item = rows?.Next();
            return item is null ? null : mapper!.Map(item);
        }

        public void Dispose()
        {
            rows?.Dispose();
            mapper?.Dispose();
        }
    }

    private sealed class MergeInstrElaborator : PullElaborator
    {
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (MergeInstr)Expression;
            var actionPull = expr.Action.MakeElaborator().ElaborateForPull();
            return context =>
            {
                try
                {
                    var comps = expr.GetComparators(context);
                    var inputIterator = expr.GetMergedInputIterator(context, comps);
                    var groups = new MergeGroupingIterator(inputIterator,
                        GetComparer(expr._mergeSources[0].MergeKeyDefinitions, comps),
                        new MergeLastPositionFinder(expr, context));
                    var c3 = context.NewContext();
                    c3.SetCurrentMergeGroupIterator(groups);
                    c3.TrackFocus(groups);
                    return new ContextMappingIterator(cxt => actionPull(cxt), c3);
                }
                catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(expr.Location)))
                {
                    throw;
                }
            };
        }

        public override PushEvaluator ElaborateForPush()
        {
            var expr = (MergeInstr)Expression;
            var puller = ElaborateForPull();
            return (output, context) =>
            {
                using var iter = puller(context);
                try
                {
                    for (var it = iter.Next(); it is not null; it = iter.Next())
                    {
                        output.Append(it, expr.Location, Event.ReceiverOption.AllNamespaces);
                    }
                }
                catch (XPathException err)
                    when (StackGuard.PassOn(err.MaybeWithLocation(expr.Location).MaybeWithContext(context)))
                {
                    throw;
                }
                return null;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("merge", this);
        foreach (var mergeSource in _mergeSources)
        {
            output.StartSubsidiaryElement("mergeSrc");
            if (mergeSource.SourceName is not null && !mergeSource.SourceName.StartsWith("saxon-merge-source-", StringComparison.Ordinal))
            {
                output.EmitAttribute("name", mergeSource.SourceName);
            }
            if (mergeSource.Validation != Validation.Skip && mergeSource.Validation != Validation.ByType)
            {
                output.EmitAttribute("validation", Validation.Describe(mergeSource.Validation));
            }
            if (mergeSource.Validation == Validation.ByType && mergeSource.SchemaType is { } type)
            {
                output.EmitAttribute("type", type.StructuredQName);
            }
            if (mergeSource.Accumulators is { Count: > 0 })
            {
                var fsb = new System.Text.StringBuilder(256);
                foreach (var acc in mergeSource.Accumulators)
                {
                    if (fsb.Length != 0)
                    {
                        fsb.Append(' ');
                    }
                    fsb.Append(acc.AccumulatorName!.EQName);
                }
                output.EmitAttribute("accum", fsb.ToString());
            }
            if (mergeSource.Streamable)
            {
                output.EmitAttribute("flags", "s");
            }
            if (mergeSource.ForEachItemOp is { } fei)
            {
                output.SetChildRole("forEachItem");
                fei.ChildExpression.Export(output);
            }
            if (mergeSource.ForEachStreamOp is { } fes)
            {
                output.SetChildRole("forEachStream");
                fes.ChildExpression.Export(output);
            }
            output.SetChildRole("selectRows");
            mergeSource.RowSelectOp!.ChildExpression.Export(output);
            mergeSource.MergeKeyDefinitions.Export(output);
            output.EndSubsidiaryElement();
        }
        output.SetChildRole("action");
        Action.Export(output);
        output.EndElement();
    }
}
