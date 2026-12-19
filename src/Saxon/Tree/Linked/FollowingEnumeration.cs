// Ported from net/sf/saxon/tree/linked/FollowingEnumeration.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Type;

namespace Sagain.Tree.Linked;

/// <summary>The following axis of the linked tree. (Java <c>FollowingEnumeration</c>.)</summary>
internal sealed class FollowingEnumeration : TreeEnumeration
{
    private readonly NodeImpl _root;

    public FollowingEnumeration(NodeImpl node, INodePredicate? predicate)
        : base(node, predicate)
    {
        _root = (NodeImpl)node.Root;
        // skip the descendant nodes if any
        var type = node.NodeKind;
        if (type is SaxonType.Attribute or SaxonType.Namespace)
        {
            NextNode = node.Parent!.GetNextInDocument(_root);
        }
        else
        {
            NodeImpl? n = node;
            do
            {
                NextNode = n!.NextSibling;
                if (NextNode is null)
                {
                    n = n.Parent;
                }
            }
            while (NextNode is null && n is not null);
        }
        while (!Conforms(NextNode))
        {
            Step();
        }
    }

    protected override void Step() => NextNode = NextNode!.GetNextInDocument(_root);
}
