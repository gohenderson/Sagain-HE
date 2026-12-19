// Ported from net/sf/saxon/tree/tiny/NodeVectorTree.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Tree.Tiny;

/// <summary>
/// A tree whose nodes are held in arrays and numbered in document order, such as
/// <see cref="TinyTree"/>, so that node tests can work on node numbers.
/// (Java <c>NodeVectorTree</c>.)
/// </summary>
internal interface INodeVectorTree
{
    /// <summary>The configuration the tree belongs to.</summary>
    Configuration Configuration { get; }

    /// <summary>Whether any node in the tree has a type annotation other than xs:untyped.</summary>
    bool IsTyped { get; }

    /// <summary>The node with a given node number.</summary>
    /// <param name="nodeNr">The node number.</param>
    INodeInfo GetNode(int nodeNr);

    /// <summary>The kind of a node, given its number (whitespace text nodes count as text nodes).</summary>
    /// <param name="nodeNr">The node number.</param>
    int GetNodeKind(int nodeNr);

    /// <summary>The fingerprint of a node's name, or -1 for an unnamed node.</summary>
    /// <param name="nodeNr">The node number.</param>
    int GetFingerprint(int nodeNr);

    /// <summary>The kind of each node, by node number, including the tree's internal kinds.</summary>
    ReadOnlySpan<byte> NodeKindArray { get; }

    /// <summary>The name code of each node, by node number (-1 for an unnamed node).</summary>
    ReadOnlySpan<int> NameCodeArray { get; }

    /// <summary>The name pool the name codes refer to.</summary>
    NamePool NamePool { get; }
}
