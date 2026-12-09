// Ported from net/sf/saxon/tree/linked/ChildEnumeration.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;
using Saxon.Pattern.NodeTest;

namespace Saxon.Tree.Linked;

/// <summary>The child axis of the linked tree, with a predicate. (Java <c>ChildEnumeration</c>.)</summary>
internal sealed class ChildEnumeration : TreeEnumeration
{
    public ChildEnumeration(NodeImpl node, INodePredicate? nodeTest)
        : base(node, nodeTest)
    {
        NextNode = node.FirstChild;
        while (!Conforms(NextNode))
        {
            Step();
        }
    }

    protected override void Step() => NextNode = NextNode!.NextSibling;
}
