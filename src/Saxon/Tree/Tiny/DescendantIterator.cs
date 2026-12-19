// Ported from net/sf/saxon/tree/tiny/DescendantIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Tree.Util;
using Sagain.Type;

namespace Sagain.Tree.Tiny;

/// <summary>
/// The descendants of a node of a tiny tree that satisfy a predicate, including the text
/// nodes of textual elements. (Java <c>DescendantIterator</c>.)
/// </summary>
internal sealed class DescendantIterator : ISequenceIterator
{
    private readonly TinyTree _tree;
    private readonly int _startDepth;
    private readonly INodePredicate? _predicate;
    private readonly Predicate<int> _matcher;
    private int _nextNodeNr;
    private INodeInfo? _pending;

    internal DescendantIterator(TinyTree tree, TinyNodeImpl node, INodePredicate? predicate)
    {
        _tree = tree;
        _predicate = predicate;
        _nextNodeNr = node.nodeNr;
        _startDepth = tree.depth[_nextNodeNr];
        _matcher = Navigator.GetNumberedNodeMatcher(predicate, tree);
    }

    public IItem? Next()
    {
        do
        {
            if (_pending is not null)
            {
                var p = _pending;
                _pending = null;
                return p;
            }
            _nextNodeNr++;
            // (the Java catches ArrayIndexOutOfBoundsException here)
            if (_nextNodeNr >= _tree.depth.Length || _tree.depth[_nextNodeNr] <= _startDepth)
            {
                _nextNodeNr = -1;
                return null;
            }
            if (_tree.nodeKind[_nextNodeNr] == SaxonType.TextualElement)
            {
                INodeInfo text = ((TinyTextualElement)_tree.GetNode(_nextNodeNr)).TextNode;
                if (_predicate is null || _predicate.Test(text))
                {
                    _pending = text;
                }
            }
        }
        while (!_matcher(_nextNodeNr));
        return _tree.GetNode(_nextNodeNr);
    }

    public void Dispose()
    {
    }
}
