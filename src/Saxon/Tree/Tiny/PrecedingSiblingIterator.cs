// Ported from net/sf/saxon/tree/tiny/PrecedingSiblingIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Tree.Util;

namespace Sagain.Tree.Tiny;

/// <summary>
/// The preceding siblings of a node of a tiny tree, nearest first, filtered by a predicate,
/// using the tree's index of preceding siblings. (Java <c>PrecedingSiblingIterator</c>.)
/// </summary>
internal sealed class PrecedingSiblingIterator : ISequenceIterator
{
    private readonly TinyTree _tree;
    private int _nextNodeNr;
    private readonly TinyNodeImpl? _parentNode;
    private readonly Predicate<int> _matcher;

    internal PrecedingSiblingIterator(TinyTree doc, TinyNodeImpl node, INodePredicate? predicate)
    {
        _tree = doc;
        doc.EnsurePriorIndex();
        _nextNodeNr = node.nodeNr;
        _parentNode = node.parent; // doesn't matter if this is null (unknown)
        _matcher = Navigator.GetNumberedNodeMatcher(predicate, doc);
    }

    public IItem? Next()
    {
        if (_nextNodeNr < 0)
        {
            // This check is needed because an errant caller has been known to call next() again
            // after hitting the end of sequence
            return null;
        }
        while (true)
        {
            _nextNodeNr = _tree.prior![_nextNodeNr];
            if (_nextNodeNr < 0)
            {
                return null;
            }
            if (_matcher(_nextNodeNr))
            {
                var next = _tree.GetNode(_nextNodeNr);
                next.SetParentNode(_parentNode);
                return next;
            }
        }
    }

    public void Dispose()
    {
    }
}
