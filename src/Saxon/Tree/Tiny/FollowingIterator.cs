// Ported from net/sf/saxon/tree/tiny/FollowingIterator.java (Saxon-HE 13.1).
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
/// The following axis of a node of a tiny tree, filtered by a predicate (or, for an
/// attribute or namespace, the parent's descendants and following nodes).
/// (Java <c>FollowingIterator</c>.)
/// </summary>
internal sealed class FollowingIterator : ISequenceIterator
{
    private readonly TinyTree _tree;
    private readonly TinyNodeImpl _startNode;
    private INodeInfo? _current;
    private readonly INodePredicate? _predicate;
    private readonly bool _includeDescendants;
    private int _position;
    private readonly Predicate<int> _matcher;
    private INodeInfo? _pending;

    /// <param name="doc">The tree.</param>
    /// <param name="node">The starting node.</param>
    /// <param name="predicate">The condition, or null for none.</param>
    /// <param name="includeDescendants">
    /// Whether to include the starting node's descendants (true when the axis starts from an
    /// attribute or namespace node, and this is its parent).
    /// </param>
    public FollowingIterator(TinyTree doc, TinyNodeImpl node, INodePredicate? predicate, bool includeDescendants)
    {
        _tree = doc;
        _predicate = predicate;
        _startNode = node;
        _includeDescendants = includeDescendants;
        _matcher = Navigator.GetNumberedNodeMatcher(predicate, doc);
    }

    public IItem? Next()
    {
        if (_pending is not null)
        {
            var p = _pending;
            _pending = null;
            return p;
        }
        int nodeNr;
        if (_position <= 0)
        {
            if (_position < 0)
            {
                return null;
            }
            nodeNr = _startNode.nodeNr;
            if (_includeDescendants)
            {
                nodeNr++;
            }
            else
            {
                while (true)
                {
                    var nextSib = _tree.next[nodeNr];
                    if (nextSib > nodeNr)
                    {
                        nodeNr = nextSib;
                        break;
                    }
                    else if (_tree.depth[nextSib] == 0)
                    {
                        _current = null;
                        _position = -1;
                        return null;
                    }
                    else
                    {
                        nodeNr = nextSib;
                    }
                }
            }
        }
        else
        {
            var here = _current is TinyTextualElement.TinyTextualElementText
                ? (TinyNodeImpl)_current.Parent!
                : (TinyNodeImpl)_current!;
            nodeNr = here.nodeNr + 1;
        }

        while (true)
        {
            if (_tree.depth[nodeNr] == 0)
            {
                _current = null;
                _position = -1;
                return null;
            }
            if (_tree.nodeKind[nodeNr] == SaxonType.TextualElement)
            {
                var e = (TinyTextualElement)_tree.GetNode(nodeNr);
                INodeInfo t = e.TextNode;
                if (_matcher(nodeNr))
                {
                    if (_predicate is null || _predicate.Test(t))
                    {
                        _pending = t;
                    }
                    _position++;
                    return _current = _tree.GetNode(nodeNr);
                }
                else if (_predicate is null || _predicate.Test(t))
                {
                    _position++;
                    return _current = t;
                }
            }
            else if (_matcher(nodeNr))
            {
                _position++;
                _current = _tree.GetNode(nodeNr);
                return _current;
            }
            nodeNr++;
        }
    }

    public void Dispose()
    {
    }
}
