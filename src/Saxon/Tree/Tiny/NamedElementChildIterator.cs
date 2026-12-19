// Ported from net/sf/saxon/tree/tiny/NamedElementChildIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Tree.Iter;
using Sagain.Type;

namespace Sagain.Tree.Tiny;

/// <summary>
/// The element children of a node of a tiny tree that have a given name: a fast path for
/// the commonest child-axis step. (Java <c>NamedElementChildIterator</c>.)
/// </summary>
internal sealed class NamedElementChildIterator : ILookaheadIterator, IAtomizedValueIterator
{
    private readonly TinyTree _tree;
    private readonly int _fingerprint;
    private readonly TinyNodeImpl _startNode;
    private int _nextNodeNr;
    private bool _needToAdvance;

    internal NamedElementChildIterator(TinyTree tree, TinyNodeImpl node, int fingerprint)
    {
        _tree = tree;
        _fingerprint = fingerprint;
        _startNode = node;
        _nextNodeNr = node.nodeNr + 1;
        if ((tree.nodeKind[_nextNodeNr] & 0xf) != SaxonType.Element
            || (tree.nameCode[_nextNodeNr] & NamePool.FpMask) != fingerprint)
        {
            _needToAdvance = true;
        }
    }

    public IItem? Next()
    {
        if (_needToAdvance)
        {
            var thisNode = _nextNodeNr;
            do
            {
                _nextNodeNr = _tree.next[_nextNodeNr];
                if (_nextNodeNr < thisNode)
                {
                    // indicates we've got to the last sibling
                    _nextNodeNr = -1;
                    _needToAdvance = false;
                    return null;
                }
            }
            while ((_tree.nameCode[_nextNodeNr] & NamePool.FpMask) != _fingerprint
                   || (_tree.nodeKind[_nextNodeNr] & 0xf) != SaxonType.Element);
        }
        else if (_nextNodeNr == -1)
        {
            return null;
        }
        _needToAdvance = true;
        var nextNode = _tree.GetNode(_nextNodeNr);
        nextNode.SetParentNode(_startNode);
        return nextNode;
    }

    public IAtomicSequence? NextAtomizedValue()
    {
        if (_needToAdvance)
        {
            var thisNode = _nextNodeNr;
            do
            {
                _nextNodeNr = _tree.next[_nextNodeNr];
                if (_nextNodeNr < thisNode)
                {
                    // indicates we've got to the last sibling
                    _nextNodeNr = -1;
                    _needToAdvance = false;
                    return null;
                }
            }
            while ((_tree.nameCode[_nextNodeNr] & 0xfffff) != _fingerprint
                   || (_tree.nodeKind[_nextNodeNr] & 0xf) != SaxonType.Element);
        }
        else if (_nextNodeNr == -1)
        {
            return null;
        }
        _needToAdvance = true;
        return _tree.GetTypedValueOfElement(_nextNodeNr);
    }

    public bool SupportsHasNext => true;

    public bool HasNext
    {
        get
        {
            var n = _nextNodeNr;
            if (_needToAdvance)
            {
                var thisNode = n;
                do
                {
                    n = _tree.next[n];
                    if (n < thisNode)
                    {
                        return false;
                    }
                }
                while ((_tree.nodeKind[n] & 0xf) != SaxonType.Element || (_tree.nameCode[n] & 0xfffff) != _fingerprint);
                return true;
            }
            return n != -1;
        }
    }

    public void Dispose()
    {
    }
}
