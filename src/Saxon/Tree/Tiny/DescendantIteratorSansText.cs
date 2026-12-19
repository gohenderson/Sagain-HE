// Ported from net/sf/saxon/tree/tiny/DescendantIteratorSansText.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Tree.Util;

namespace Sagain.Tree.Tiny;

/// <summary>
/// The descendants of a node of a tiny tree that satisfy a predicate that can't match text
/// nodes, so the text nodes of textual elements needn't be looked at.
/// (Java <c>DescendantIteratorSansText</c>.)
/// </summary>
internal sealed class DescendantIteratorSansText : ISequenceIterator
{
    private readonly TinyTree _tree;
    private readonly int _startDepth;
    private readonly Predicate<int> _matcher;
    private int _nextNodeNr;

    internal DescendantIteratorSansText(TinyTree tree, TinyNodeImpl node, INodePredicate? predicate)
    {
        _tree = tree;
        _nextNodeNr = node.nodeNr;
        _startDepth = tree.depth[_nextNodeNr];
        _matcher = Navigator.GetNumberedNodeMatcher(predicate, tree);
    }

    public IItem? Next()
    {
        do
        {
            _nextNodeNr++;
            // (the Java catches ArrayIndexOutOfBoundsException here)
            if (_nextNodeNr >= _tree.depth.Length || _tree.depth[_nextNodeNr] <= _startDepth)
            {
                _nextNodeNr = -1;
                return null;
            }
        }
        while (!_matcher(_nextNodeNr));
        return _tree.GetNode(_nextNodeNr);
    }

    public void Dispose()
    {
    }
}
