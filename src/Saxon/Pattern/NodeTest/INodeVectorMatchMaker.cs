// Ported from net/sf/saxon/pattern/nodetest/NodeVectorMatchMaker.java (Saxon-HE 13.1).
// Copyright (c) 2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Tree.Tiny;

namespace Sagain.Pattern.NodeTest;

/// <summary>
/// A node predicate that can test nodes of a tree held as arrays (the tiny tree) by their
/// node numbers, without making node objects. (Java <c>NodeVectorMatchMaker</c>.)
/// </summary>
internal interface INodeVectorMatchMaker
{
    /// <summary>
    /// A function that tests a node of <paramref name="tree"/> by its node number. It must
    /// give the same answer as testing <c>tree.GetNode(nodeNr)</c>, but may be faster.
    /// </summary>
    /// <param name="tree">The tree the function will test nodes of.</param>
    Predicate<int> GetMatcher(INodeVectorTree tree);
}
