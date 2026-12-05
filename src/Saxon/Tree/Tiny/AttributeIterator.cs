// Ported from net/sf/saxon/tree/tiny/AttributeIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;
using Saxon.Pattern.NodeTest;

namespace Saxon.Tree.Tiny;

/// <summary>
/// The attributes of an element of a tiny tree that satisfy a predicate.
/// (Java <c>AttributeIterator</c>.)
/// </summary>
internal sealed class AttributeIterator : IAtomizedValueIterator
{
    private readonly TinyTree _tree;
    private readonly int _element;
    private readonly INodePredicate? _predicate;
    private int _index;
    private TinyAttributeImpl? _current;

    internal AttributeIterator(TinyTree tree, int element, INodePredicate? predicate)
    {
        _predicate = predicate;
        _tree = tree;
        _element = element;
        _index = tree.alpha[element];
    }

    private bool MoveToNext()
    {
        while (true)
        {
            if (_index >= _tree.numberOfAttributes || _tree.attParent[_index] != _element)
            {
                _index = int.MaxValue;
                _current = null;
                return false;
            }
            var att = _tree.GetAttributeNode(_index);
            if (_predicate is null || _predicate.Test(att))
            {
                _current = att;
                _index++;
                return true;
            }
            _index++;
        }
    }

    public IItem? Next() => MoveToNext() ? _current : null;

    public IAtomicSequence? NextAtomizedValue() => MoveToNext() ? _current!.Atomize() : null;

    public void Dispose()
    {
    }
}
