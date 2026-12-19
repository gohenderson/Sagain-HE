// Ported from net/sf/saxon/expr/accum/AccumulatorManager.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using System.Runtime.CompilerServices;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Tiny;
using Sagain.Tree.Wrapper;

namespace Sagain.Expr.Accum;

/// <summary>
/// Holds, for a transformation, the values of each accumulator for each document, computed
/// when first needed, and which accumulators apply to which documents.
/// </summary>
/// <remarks>
/// The Java's weak hash maps are <see cref="ConditionalWeakTable{TKey, TValue}"/>s, which keep
/// an entry while its document lives.
/// </remarks>
internal class AccumulatorManager
{
    private readonly ConditionalWeakTable<ITreeInfo, Dictionary<Accumulator, IAccumulatorData>> _accumulatorDataIndex = new();
    private readonly ConditionalWeakTable<ITreeInfo, ApplicableSet> _applicableAccumulators = new();

    // A box, as the table's values must be reference types and may stand for "all" (null).
    private sealed class ApplicableSet(ISet<Accumulator>? accumulators)
    {
        public ISet<Accumulator>? Accumulators { get; } = accumulators;
    }

    private static readonly AccumulatorData Marker = new(null);

    /// <summary>Sets the accumulators that apply to a document.</summary>
    /// <param name="tree">The document.</param>
    /// <param name="accumulators">The accumulators, or null for all of them.</param>
    public void SetApplicableAccumulators(ITreeInfo tree, ISet<Accumulator>? accumulators)
    {
        lock (_applicableAccumulators)
        {
            _applicableAccumulators.Remove(tree);
            _applicableAccumulators.Add(tree, new ApplicableSet(accumulators));
        }
    }

    /// <summary>The accumulators that apply to a document, or null if they all do (or nothing was set).</summary>
    /// <param name="tree">The document.</param>
    public ISet<Accumulator>? GetApplicableAccumulators(ITreeInfo tree)
    {
        lock (_applicableAccumulators)
        {
            return _applicableAccumulators.TryGetValue(tree, out var set) ? set.Accumulators : null;
        }
    }

    /// <summary>Whether an accumulator applies to a document.</summary>
    /// <param name="tree">The document.</param>
    /// <param name="accumulator">The accumulator.</param>
    public bool IsApplicable(ITreeInfo tree, Accumulator accumulator)
    {
        var accSet = GetApplicableAccumulators(tree);
        return accSet is null || accSet.Contains(accumulator);
    }

    /// <summary>The values of an accumulator for a document, computing them the first time.</summary>
    /// <param name="doc">The document.</param>
    /// <param name="acc">The accumulator.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">XTDE3400: the accumulator needs its own value.</exception>
    public IAccumulatorData GetAccumulatorData(ITreeInfo doc, Accumulator acc, IXPathContext context)
    {
        if (doc is null)
        {
            throw new ArgumentNullException(nameof(doc));
        }
        if (acc is null)
        {
            throw new ArgumentNullException(nameof(acc));
        }
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        lock (this)
        {
            if (_accumulatorDataIndex.TryGetValue(doc, out var map))
            {
                if (map.TryGetValue(acc, out var data))
                {
                    if (ReferenceEquals(data, Marker))
                    {
                        throw new XPathException("Accumulator " + acc.AccumulatorName!.DisplayName +
                                                 " requires access to its own value", "XTDE3400");
                    }
                    return data;
                }
            }
            else
            {
                map = new Dictionary<Accumulator, IAccumulatorData>();
                _accumulatorDataIndex.Add(doc, map);
            }
            map[acc] = Marker;
            if (doc is VirtualTreeInfo { IsCopyAccumulators: true } vti)
            {
                var original = ((VirtualCopy)vti.RootNode).OriginalNode;
                var originalData = GetAccumulatorData(original.TreeInfo, acc, context);
                var vad = new VirtualAccumulatorData(originalData);
                map[acc] = vad;
                return vad;
            }
            if (doc is TinyTree { CopiedFrom: { } copiedFrom })
            {
                var original = GetAccumulatorData(copiedFrom.TreeInfo, acc, context);
                // The Java returns the data without replacing the marker, so asking again
                // fails with XTDE3400 (SAXON-BUGS.md, bug 83). The port keeps the data.
                var pmad = new PathMappedAccumulatorData(original, copiedFrom);
                map[acc] = pmad;
                return pmad;
            }
            var d = new AccumulatorData(acc);
            var c2 = context.NewCleanContext();
            c2.SetCurrentComponent(acc.DeclaringComponent);
            try
            {
                d.BuildIndex(doc.RootNode, c2);
                map[acc] = d;
                return d;
            }
            catch (XPathException err)
            {
                IAccumulatorData failed = new FailedAccumulatorData(acc, err);
                map[acc] = failed;
                return failed;
            }
        }
    }

    /// <summary>Records the values of an accumulator for a document, unless they are known already.</summary>
    /// <param name="doc">The document.</param>
    /// <param name="acc">The accumulator.</param>
    /// <param name="accData">The values.</param>
    public void AddAccumulatorData(ITreeInfo doc, Accumulator acc, IAccumulatorData accData)
    {
        lock (this)
        {
            if (_accumulatorDataIndex.TryGetValue(doc, out var map))
            {
                if (map.ContainsKey(acc))
                {
                    return;
                }
            }
            else
            {
                map = new Dictionary<Accumulator, IAccumulatorData>();
                _accumulatorDataIndex.Add(doc, map);
            }
            map[acc] = accData;
        }
    }
}
