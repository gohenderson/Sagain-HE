// Ported from net/sf/saxon/tree/tiny/PrecedingIterator.java (Saxon-HE 13.1).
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
/// The preceding axis of a node of a tiny tree, nearest first, filtered by a predicate; or,
/// with the ancestors included, Saxon's internal preceding-or-ancestor axis.
/// (Java <c>tree.tiny.PrecedingIterator</c>.)
/// </summary>
internal sealed class PrecedingIterator : ISequenceIterator
{
    private readonly TinyTree _tree;
    private INodeInfo? _current;
    private int _nextAncestorDepth;
    private readonly bool _includeAncestors;
    private readonly Predicate<int> _matcher;
    private INodeInfo? _pending;
    private readonly INodePredicate? _predicate;
    private readonly bool _matchesTextNodes;

    /// <summary>The preceding nodes of a node that satisfy a predicate.</summary>
    /// <param name="doc">The tree.</param>
    /// <param name="node">The starting node (not an attribute or namespace).</param>
    /// <param name="predicate">The condition, or null for none.</param>
    /// <param name="includeAncestors">Whether to include the ancestors.</param>
    public PrecedingIterator(TinyTree doc, TinyNodeImpl node, INodePredicate? predicate, bool includeAncestors)
    {
        if (doc is null)
        {
            throw new ArgumentNullException(nameof(doc));
        }
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        _includeAncestors = includeAncestors;
        _tree = doc;
        _current = node;
        _nextAncestorDepth = doc.depth[node.nodeNr] - 1;
        _predicate = predicate;
        _matcher = Navigator.GetNumberedNodeMatcher(predicate, doc);
        _matchesTextNodes = predicate is null || Navigator.GetPotentialNodeKinds(predicate).Overlaps(UType.Text);
    }

    /// <inheritdoc/>
    public IItem? Next()
    {
        if (_pending is not null)
        {
            _current = _pending;
            _pending = null;
            return _current;
        }
        if (_current is null)
        {
            return null;
        }
        if (_current is TinyTextualElement.TinyTextualElementText)
        {
            _current = (INodeInfo?)_current.Parent;
        }
        var nextNodeNr = ((TinyNodeImpl)_current!).nodeNr;
        while (true)
        {
            if (!_includeAncestors)
            {
                nextNodeNr--;
                // skip over ancestor elements
                while (_nextAncestorDepth >= 0 && _tree.depth[nextNodeNr] == _nextAncestorDepth)
                {
                    if (_nextAncestorDepth-- <= 0)
                    {
                        // bug 1121528
                        _current = null;
                        return null;
                    }
                    nextNodeNr--;
                }
            }
            else
            {
                if (_tree.depth[nextNodeNr] == 0)
                {
                    _current = null;
                    return null;
                }
                nextNodeNr--;
            }
            if (_matchesTextNodes && _tree.nodeKind[nextNodeNr] == SaxonType.TextualElement)
            {
                var element = (TinyTextualElement)_tree.GetNode(nextNodeNr);
                var text = element.TextNode;
                if (_predicate is null || ReferenceEquals(_predicate, AnyGNode.Instance))
                {
                    _pending = element;
                    return _current = text;
                }
                if (_predicate.Test(text))
                {
                    if (_predicate.Test(element))
                    {
                        _pending = element;
                    }
                    return _current = text;
                }
                else if (_predicate.Test(element))
                {
                    return _current = element;
                }
            }
            else
            {
                if (_matcher(nextNodeNr))
                {
                    _current = _tree.GetNode(nextNodeNr);
                    return _current;
                }
                if (_tree.depth[nextNodeNr] == 0)
                {
                    _current = null;
                    return null;
                }
            }
        }
    }

    /// <summary>Does nothing.</summary>
    public void Dispose()
    {
    }
}
