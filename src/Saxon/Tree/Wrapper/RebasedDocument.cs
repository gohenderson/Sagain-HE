// Ported from net/sf/saxon/tree/wrapper/RebasedDocument.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Om;

namespace Sagain.Tree.Wrapper;

/// <summary>
/// A view of a tree in which every node has a base URI and system ID given by functions of the
/// underlying node: <c>fn:transform</c> uses it to give a stylesheet node another base URI.
/// (Java <c>RebasedDocument</c>.)
/// </summary>
internal class RebasedDocument : GenericTreeInfo
{
    /// <summary>Wraps a tree.</summary>
    /// <param name="doc">The tree.</param>
    /// <param name="baseUriMapper">Gives the base URI of a node of the tree.</param>
    /// <param name="systemIdMapper">Gives the system ID of a node of the tree.</param>
    public RebasedDocument(ITreeInfo doc, Func<INodeInfo, string?> baseUriMapper, Func<INodeInfo, string?> systemIdMapper)
        : base((doc ?? throw new ArgumentNullException(nameof(doc))).Configuration)
    {
        BaseUriMapper = baseUriMapper ?? throw new ArgumentNullException(nameof(baseUriMapper));
        SystemIdMapper = systemIdMapper ?? throw new ArgumentNullException(nameof(systemIdMapper));
        UnderlyingTree = doc;
        Durability = doc.Durability;
        RootNode = Wrap(doc.RootNode);
    }

    /// <summary>Wraps a node of the underlying tree.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The wrapper.</returns>
    public RebasedNode Wrap(INodeInfo node) => RebasedNode.MakeWrapper(node, this, null);

    /// <inheritdoc/>
    public override bool IsTyped => UnderlyingTree.IsTyped;

    /// <inheritdoc/>
    public override INodeInfo? SelectId(string id, bool getParent)
    {
        var n = UnderlyingTree.SelectId(id, false);
        return n is null ? null : Wrap(n);
    }

    /// <summary>The tree that is wrapped.</summary>
    public ITreeInfo UnderlyingTree { get; }

    /// <summary>Gives the base URI of a node of the underlying tree.</summary>
    public Func<INodeInfo, string?> BaseUriMapper { get; }

    /// <summary>Gives the system ID of a node of the underlying tree.</summary>
    public Func<INodeInfo, string?> SystemIdMapper { get; }
}
