// Ported from net/sf/saxon/tree/tiny/SiblingIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Tree.Iter;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Tree.Tiny;

/// <summary>
/// The children of a node, or the following siblings of a node, of a tiny tree, filtered by
/// a predicate. (Java <c>SiblingIterator</c>.)
/// </summary>
internal sealed class SiblingIterator : ILookaheadIterator, IAtomizedValueIterator
{
    private readonly TinyTree _tree;
    private int _nextNodeNr;
    private readonly TinyNodeImpl? _parentNode;
    private bool _needToAdvance;
    private readonly Predicate<int>? _matcher;

    /// <param name="tree">The tree.</param>
    /// <param name="node">The parent (for the child axis) or the starting node (for following siblings).</param>
    /// <param name="predicate">The condition, or null for none.</param>
    /// <param name="getChildren">True for the child axis, false for the following-sibling axis.</param>
    internal SiblingIterator(TinyTree tree, TinyNodeImpl node, INodePredicate? predicate, bool getChildren)
    {
        _tree = tree;
        if (predicate is null || ReferenceEquals(predicate, AnyGNode.Instance))
        {
            _matcher = null;
        }
        else
        {
            _matcher = Navigator.GetNumberedNodeMatcher(predicate, tree);
        }
        if (getChildren)
        {
            // child:: axis
            _parentNode = node;
            // move to first child
            // ASSERT: we don't create an iterator if the node has no children
            _nextNodeNr = node.nodeNr + 1;
        }
        else
        {
            // following-sibling:: axis
            _parentNode = node.Parent;
            if (_parentNode is null)
            {
                _nextNodeNr = -1;
            }
            else
            {
                // move to next sibling
                _nextNodeNr = tree.next[node.nodeNr];
                while (tree.nodeKind[_nextNodeNr] == SaxonType.ParentPointer)
                {
                    // skip dummy nodes
                    _nextNodeNr = tree.next[_nextNodeNr];
                }
                if (_nextNodeNr < node.nodeNr)
                {
                    // if "next" pointer goes backwards, it's really an owner pointer from the last sibling
                    _nextNodeNr = -1;
                }
            }
        }

        // check if this matches the conditions
        if (_matcher is not null && _nextNodeNr >= 0)
        {
            if (!_matcher(_nextNodeNr))
            {
                _needToAdvance = true;
            }
        }
    }

    // Moves to the next sibling that matches, or past the end; false at the end.
    private bool Advance()
    {
        if (_needToAdvance)
        {
            var thisNode = _nextNodeNr;
            var tNext = _tree.next;
            if (_matcher is null)
            {
                do
                {
                    _nextNodeNr = tNext[_nextNodeNr];
                }
                while (_tree.nodeKind[_nextNodeNr] == SaxonType.ParentPointer);
            }
            else
            {
                do
                {
                    _nextNodeNr = tNext[_nextNodeNr];
                }
                while (_nextNodeNr >= thisNode && !_matcher(_nextNodeNr));
            }

            if (_nextNodeNr < thisNode)
            {
                // indicates we've got to the last sibling
                _nextNodeNr = -1;
                _needToAdvance = false;
                return false;
            }
        }

        if (_nextNodeNr == -1)
        {
            return false;
        }
        _needToAdvance = true;
        return true;
    }

    public IItem? Next()
    {
        if (!Advance())
        {
            return null;
        }
        var nextNode = _tree.GetNode(_nextNodeNr);
        nextNode.SetParentNode(_parentNode);
        return nextNode;
    }

    public IAtomicSequence? NextAtomizedValue()
    {
        if (!Advance())
        {
            return null;
        }
        int kind = _tree.nodeKind[_nextNodeNr];
        switch (kind)
        {
            case SaxonType.Text:
                return StringValue.MakeUntypedAtomic(TinyTextImpl.GetStringValue(_tree, _nextNodeNr));
            case SaxonType.WhitespaceText:
                return StringValue.MakeUntypedAtomic(WhitespaceTextImpl.GetStringValue(_tree, _nextNodeNr));
            case SaxonType.Element:
            case SaxonType.TextualElement:
                return _tree.GetTypedValueOfElement(_nextNodeNr);
            case SaxonType.Comment:
            case SaxonType.ProcessingInstruction:
                return _tree.GetAtomizedValueOfUntypedNode(_nextNodeNr);
            default:
                throw new InvalidOperationException("Unknown node kind on child axis");
        }
    }

    public bool SupportsHasNext => true;

    public bool HasNext
    {
        get
        {
            var n = _nextNodeNr;
            if (_needToAdvance)
            {
                var tNext = _tree.next;
                if (_matcher is null)
                {
                    do
                    {
                        n = tNext[n];
                    }
                    while (_tree.nodeKind[n] == SaxonType.ParentPointer);
                }
                else
                {
                    do
                    {
                        n = tNext[n];
                    }
                    while (n >= _nextNodeNr && !_matcher(n));
                }

                if (n < _nextNodeNr)
                {
                    // indicates we've got to the last sibling
                    return false;
                }
            }
            return n != -1;
        }
    }

    public void Dispose()
    {
    }
}
