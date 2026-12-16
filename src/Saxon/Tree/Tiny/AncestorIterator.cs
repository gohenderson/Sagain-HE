// Ported from net/sf/saxon/tree/tiny/AncestorIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Pattern.NodeTest;

namespace Sagain.Tree.Tiny;

/// <summary>
/// The ancestor axis of a node, nearest first, filtered by a predicate.
/// (Java <c>AncestorIterator</c>.)
/// </summary>
internal sealed class AncestorIterator : ISequenceIterator
{
    private INodeInfo? _current;
    private readonly INodePredicate? _test;

    /// <summary>The ancestors of a node that satisfy a predicate.</summary>
    /// <param name="node">The starting node.</param>
    /// <param name="nodeTest">The condition, or null for none.</param>
    public AncestorIterator(INodeInfo node, INodePredicate? nodeTest)
    {
        _test = nodeTest;
        _current = node;
    }

    /// <inheritdoc/>
    public IItem? Next()
    {
        if (_current is null)
        {
            return null;
        }
        var node = (INodeInfo?)_current.Parent;
        while (node is not null && _test is not null && !_test.Test(node))
        {
            node = (INodeInfo?)node.Parent;
        }
        return _current = node;
    }

    /// <summary>Does nothing.</summary>
    public void Dispose()
    {
    }
}
