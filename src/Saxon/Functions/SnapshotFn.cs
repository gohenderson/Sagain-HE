// Ported from net/sf/saxon/functions/SnapshotFn.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Om;
using Sagain.Tree.Wrapper;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>snapshot()</c>.</summary>
/// <remarks>
/// Not ported: the helpers that build a snapshot as a real tree (<c>openAncestors</c>,
/// <c>closeAncestors</c>, <c>makeAncestorList</c>) and <c>getStreamerName</c>, used for
/// streaming.
/// </remarks>
internal class SnapshotFn : SystemFunction
{
    /// <inheritdoc/>
    public override int GetCardinality(Expression[] args) =>
        (args ?? throw new ArgumentNullException(nameof(args)))[0].Cardinality;

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        ISequence @in = arguments.Length == 0 ? (ISequence?)context.ContextItem ?? EmptySequence.Instance : arguments[0];
        return new LazySequence(SnapshotSequence(@in.Iterate()));
    }

    /// <summary>Takes a snapshot of each node in a sequence, leaving other items as they are.</summary>
    /// <param name="nodes">The sequence.</param>
    public static ISequenceIterator SnapshotSequence(ISequenceIterator nodes) => ItemMappingIterator.Map(nodes, SnapshotSingle);

    /// <summary>Takes a snapshot of an item, if it's a node.</summary>
    /// <param name="origin">The item.</param>
    public static IItem SnapshotSingle(IItem origin)
    {
        if (origin is INodeInfo node)
        {
            if (node.Parent is null)
            {
                var vc = VirtualCopy.MakeVirtualCopy(node);
                vc.TreeInfo.IsCopyAccumulators = true;
                return vc;
            }
            return SnapshotNode.MakeSnapshot(node);
        }
        return origin;
    }
}
