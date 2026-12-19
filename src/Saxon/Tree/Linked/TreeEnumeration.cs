// Ported from net/sf/saxon/tree/linked/TreeEnumeration.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Tree.Iter;

namespace Sagain.Tree.Linked;

/// <summary>
/// The base of the linked tree's axis iterators: it steps from node to node, keeping the
/// next node that satisfies the predicate. (Java <c>TreeEnumeration</c>.)
/// </summary>
internal abstract class TreeEnumeration : ILookaheadIterator
{
    /// <summary>The node the axis starts from.</summary>
    protected NodeImpl Start { get; }

    /// <summary>The next node to return, or null at the end.</summary>
    protected NodeImpl? NextNode { get; set; }

    /// <summary>The predicate, or null for none.</summary>
    protected INodePredicate? NodeTest { get; }

    /// <summary>The node last returned.</summary>
    protected NodeImpl? Current { get; private set; }

    /// <summary>The position of the node last returned (from 1), or -1 at the end.</summary>
    protected int Position { get; private set; }

    /// <summary>An iterator starting from a node.</summary>
    /// <param name="origin">The node the axis starts from.</param>
    /// <param name="nodeTest">The predicate, or null for none.</param>
    protected TreeEnumeration(NodeImpl origin, INodePredicate? nodeTest)
    {
        NextNode = origin;
        Start = origin;
        NodeTest = nodeTest;
    }

    /// <summary>Whether a node is to be returned: true for null (the end) and for a node that satisfies the predicate.</summary>
    /// <param name="node">The node, or null.</param>
    protected virtual bool Conforms(NodeImpl? node) => node is null || NodeTest is null || NodeTest.Test(node);

    /// <summary>Steps to the next node that conforms.</summary>
    protected void Advance()
    {
        do
        {
            Step();
        }
        while (!Conforms(NextNode));
    }

    /// <summary>Steps to the next node on the axis, whether it conforms or not.</summary>
    protected abstract void Step();

    /// <summary>True: the next node is known ahead.</summary>
    public bool SupportsHasNext => true;

    /// <summary>Whether there is another node.</summary>
    public bool HasNext => NextNode is not null;

    /// <summary>The next node, or null at the end.</summary>
    public IItem? Next()
    {
        if (NextNode is null)
        {
            Current = null;
            Position = -1;
            return null;
        }
        Current = NextNode;
        Position++;
        Advance();
        return Current;
    }

    /// <summary>Does nothing: there is nothing to release.</summary>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Does nothing: there is nothing to release.</summary>
    /// <param name="disposing">Whether called from <see cref="Dispose()"/>.</param>
    protected virtual void Dispose(bool disposing)
    {
    }
}
