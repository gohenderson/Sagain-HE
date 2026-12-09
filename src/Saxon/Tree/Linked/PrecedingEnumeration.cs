// Ported from net/sf/saxon/tree/linked/PrecedingEnumeration.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;
using Saxon.Pattern.NodeTest;

namespace Saxon.Tree.Linked;

/// <summary>
/// The preceding axis of the linked tree: the nodes before this one in document order,
/// except its ancestors. (Java <c>PrecedingEnumeration</c>.)
/// </summary>
internal sealed class PrecedingEnumeration : TreeEnumeration
{
    private NodeImpl? _nextAncestor;

    public PrecedingEnumeration(NodeImpl node, INodePredicate? nodeTest)
        : base(node, nodeTest)
    {
        // we need to avoid returning ancestors of the starting node
        _nextAncestor = node.Parent;
        Advance();
    }

    /// <summary>Whether a node is to be returned: never an ancestor of the start node.</summary>
    protected override bool Conforms(NodeImpl? node)
    {
        // ancestors of the original node are excluded
        if (node is not null)
        {
            if (node.Equals(_nextAncestor))
            {
                _nextAncestor = _nextAncestor!.Parent;
                return false;
            }
        }
        return base.Conforms(node);
    }

    protected override void Step() => NextNode = NextNode!.PreviousInDocument;
}
