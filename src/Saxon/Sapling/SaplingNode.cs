// Ported from net/sf/saxon/sapling/SaplingNode.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Lib;
using Sagain.Ma.Trie;

namespace Sagain.Sapling;

/// <summary>
/// A sapling node: a transient, lightweight node used while building a tree. Sapling nodes
/// don't support navigation or queries; when the tree is complete it is usually converted to
/// a regular tree (<see cref="SaplingDocument.ToXdmNode(Sagain.Api.Processor)"/>,
/// <see cref="SaplingDocument.ToNodeInfo(Configuration)"/>), or sent to a destination such as a
/// <see cref="Sagain.Api.Serializer"/>.
/// </summary>
/// <remarks>
/// <para>Sapling nodes are immutable: operations such as <see cref="SaplingElement.WithChild"/>
/// make a new node and leave the original unchanged, so a node never needs to be copied before
/// it is attached to a tree.</para>
/// <para>The data model is close to XDM, with these limits: all nodes are untyped (elements are
/// <c>xs:untyped</c>, attributes <c>xs:untypedAtomic</c>); the ID, IDREF and nilled properties
/// can't be set; some constraints (such as the lexical form of names) aren't checked; elements
/// have no base URI of their own, except through <c>xml:base</c> attributes, and only document
/// nodes have one; and zero-length text nodes and adjacent text nodes are allowed (they are
/// merged or dropped when the sapling tree becomes a regular tree).</para>
/// <para>Attributes aren't nodes, but properties of element nodes. A node holds its children,
/// but has no link to its parent, so one node can be a child of many parents.</para>
/// <para>An element holds a set of in-scope namespaces, which needn't be related to its
/// parent's or children's; building a regular tree adds namespace inheritance. Bindings for the
/// prefixes used in the names of an element and its attributes are added automatically; others
/// can be added with <see cref="SaplingElement.WithNamespace"/>.</para>
/// <para>The Java's <c>getNodeKind()</c> is the property <see cref="NodeKind"/>.</para>
/// </remarks>
internal abstract class SaplingNode
{
    private protected static ImmutableList<SaplingNode> EmptyNodeList() => ImmutableList<SaplingNode>.Empty;

    /// <summary>The kind of node (document, element, text, comment or processing instruction),
    /// for example <see cref="Type.SaxonType.Element"/>.</summary>
    public abstract int NodeKind { get; }

    /// <summary>Sends the events that represent this node to a receiver.</summary>
    /// <param name="receiver">The receiver.</param>
    /// <param name="options">Parse options (ignored), or null.</param>
    /// <exception cref="Trans.XPathException">The receiver reports an error.</exception>
    public abstract void Deliver(IReceiver receiver, ParseOptions? options);
}
