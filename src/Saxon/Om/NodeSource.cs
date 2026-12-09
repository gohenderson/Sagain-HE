// Ported from net/sf/saxon/om/NodeSource.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


namespace Saxon.Om;

/// <summary>
/// A source that is a node already in memory: a document or element node, whose subtree is
/// sent as a document. (Java <c>NodeSource</c>.)
/// </summary>
public class NodeSource : Lib.Source
{
    /// <summary>A source for a node.</summary>
    /// <param name="node">The node: a document or element node.</param>
    public NodeSource(INodeInfo node)
    {
        Node = node ?? throw new ArgumentNullException(nameof(node));
        SystemId = node.SystemId;
    }

    /// <summary>The node.</summary>
    public INodeInfo Node { get; }
}
