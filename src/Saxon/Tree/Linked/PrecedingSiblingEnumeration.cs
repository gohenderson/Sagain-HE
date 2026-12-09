// Ported from net/sf/saxon/tree/linked/PrecedingSiblingEnumeration.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;
using Saxon.Pattern.NodeTest;

namespace Saxon.Tree.Linked;

/// <summary>The preceding-sibling axis of the linked tree. (Java <c>PrecedingSiblingEnumeration</c>.)</summary>
internal sealed class PrecedingSiblingEnumeration : TreeEnumeration
{
    public PrecedingSiblingEnumeration(NodeImpl node, INodePredicate? nodeTest)
        : base(node, nodeTest)
    {
        Advance();
    }

    protected override void Step() => NextNode = NextNode!.PreviousSibling;
}
