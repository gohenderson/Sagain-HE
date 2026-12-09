// Ported from net/sf/saxon/tree/linked/AncestorEnumeration.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;
using Saxon.Pattern.NodeTest;

namespace Saxon.Tree.Linked;

/// <summary>The ancestor (or ancestor-or-self) axis of the linked tree. (Java <c>AncestorEnumeration</c>.)</summary>
internal sealed class AncestorEnumeration : TreeEnumeration
{
    public AncestorEnumeration(NodeImpl node, INodePredicate? nodeTest, bool includeSelf)
        : base(node, nodeTest)
    {
        if (!includeSelf || !Conforms(node))
        {
            Advance();
        }
    }

    protected override void Step() => NextNode = NextNode!.Parent;
}
