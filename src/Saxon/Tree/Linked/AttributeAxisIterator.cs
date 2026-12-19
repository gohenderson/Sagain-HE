// Ported from net/sf/saxon/tree/linked/AttributeAxisIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Tree.Iter;

namespace Sagain.Tree.Linked;

/// <summary>
/// The attribute axis of a linked-tree element whose attributes haven't been changed in
/// place: it makes an <see cref="AttributeImpl"/> for each attribute. (Java <c>AttributeAxisIterator</c>.)
/// </summary>
internal sealed class AttributeAxisIterator : ILookaheadIterator
{
    private readonly ElementImpl _element;
    private readonly INodePredicate? _nodeTest;
    private readonly int _length;
    private INodeInfo? _nextNode;
    private int _index;

    internal AttributeAxisIterator(ElementImpl node, INodePredicate? nodeTest)
    {
        _element = node;
        _nodeTest = nodeTest;
        _index = 0;
        _length = node.Attributes().Count;
        Advance();
    }

    public bool SupportsHasNext => true;

    public bool HasNext => _nextNode is not null;

    public IItem? Next()
    {
        if (_nextNode is null)
        {
            return null;
        }
        var current = _nextNode;
        Advance();
        return current;
    }

    // Moves to the next attribute that satisfies the predicate, or to the end.
    private void Advance()
    {
        while (true)
        {
            if (_index >= _length)
            {
                _nextNode = null;
                return;
            }
            var info = _element.Attributes()[_index];
            if (info is DeletedAttributeInfo)
            {
                _index++;
            }
            else
            {
                _nextNode = new AttributeImpl(_element, _index);
                _index++;
                if (_nodeTest is null || _nodeTest.Test(_nextNode))
                {
                    return;
                }
            }
        }
    }

    public void Dispose()
    {
    }
}
