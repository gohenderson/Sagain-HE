// Ported from net/sf/saxon/tree/linked/PrecedingOrAncestorEnumeration.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Pattern.NodeTest;

namespace Sagain.Tree.Linked;

/// <summary>
/// The nodes before this one in document order, ancestors included: Saxon's own
/// preceding-or-ancestor axis, used by <c>xsl:number</c>. (Java <c>PrecedingOrAncestorEnumeration</c>.)
/// </summary>
internal class PrecedingOrAncestorEnumeration : TreeEnumeration
{
    /// <summary>The nodes before a node, ancestors included, that pass a node test.</summary>
    /// <param name="node">The node to start from.</param>
    /// <param name="nodeTest">The test, or null for none.</param>
    public PrecedingOrAncestorEnumeration(NodeImpl node, INodeTest? nodeTest)
        : base(node, nodeTest)
    {
        Advance();
    }

    /// <inheritdoc/>
    protected override void Step() => NextNode = NextNode!.PreviousInDocument;
}
