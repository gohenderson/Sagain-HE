// Ported from net/sf/saxon/om/GNode.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Pattern.NodeTest;

namespace Sagain.Om;

/// <summary>
/// A generalized node: a node in an XML tree (<see cref="INodeInfo"/>) or in a JSON tree (a
/// JNode), which XPath 4.0 navigates with the same axes. (Java <c>GNode</c>.)
/// </summary>
/// <remarks>
/// <para>
/// Each axis method returns the nodes on that axis that satisfy a predicate (all of them for
/// null or <see cref="AnyGNode.Instance"/>), in the axis's own order: document order for a
/// forward axis, reverse document order for a reverse axis (ancestor, preceding and their
/// "or-self" and sibling forms).
/// </para>
/// <para>
/// .NET Framework has no default interface methods, so the Java's defaults are in
/// <see cref="GNodeDefaults"/>, which an implementation calls for the axes it has no better
/// way to navigate. Only the child and sibling axes, <see cref="Parent"/>,
/// <see cref="HasChildNodes"/>, <see cref="CompareOrder"/> and <see cref="GenerateId"/> have
/// no default.
/// </para>
/// </remarks>
internal interface IGNode : IItem
{
    /// <summary>
    /// The kind of node: a <see cref="Type.SaxonType"/> constant such as
    /// <see cref="Type.SaxonType.Element"/>, or <see cref="Type.SaxonType.JNode"/>.
    /// </summary>
    int NodeKind { get; }

    /// <summary>The ancestors, nearest first (default: <see cref="GNodeDefaults.IterateAncestorAxis"/>).</summary>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    ISequenceIterator IterateAncestorAxis(INodePredicate? predicate);

    /// <summary>This node and its ancestors, nearest first.</summary>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    ISequenceIterator IterateAncestorOrSelfAxis(INodePredicate? predicate);

    /// <summary>The attributes (none, by default).</summary>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    ISequenceIterator IterateAttributeAxis(INodePredicate? predicate);

    /// <summary>The children, in document order.</summary>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    ISequenceIterator IterateChildAxis(INodePredicate? predicate);

    /// <summary>The descendants, in document order.</summary>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    ISequenceIterator IterateDescendantAxis(INodePredicate? predicate);

    /// <summary>This node and its descendants, in document order.</summary>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    ISequenceIterator IterateDescendantOrSelfAxis(INodePredicate? predicate);

    /// <summary>The nodes after this one in document order that aren't its descendants.</summary>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    ISequenceIterator IterateFollowingAxis(INodePredicate? predicate);

    /// <summary>This node and the following axis.</summary>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    ISequenceIterator IterateFollowingOrSelfAxis(INodePredicate? predicate);

    /// <summary>The siblings after this node, in document order.</summary>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    ISequenceIterator IterateFollowingSiblingAxis(INodePredicate? predicate);

    /// <summary>This node and its following siblings.</summary>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    ISequenceIterator IterateFollowingSiblingOrSelfAxis(INodePredicate? predicate);

    /// <summary>The namespace nodes of an element (none for other kinds).</summary>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    ISequenceIterator IterateNamespaceAxis(INodePredicate? predicate);

    /// <summary>The parent, if there is one.</summary>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    ISequenceIterator IterateParentAxis(INodePredicate? predicate);

    /// <summary>
    /// The nodes before this one in document order that aren't its ancestors (nor attributes
    /// or namespaces), nearest first.
    /// </summary>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    ISequenceIterator IteratePrecedingAxis(INodePredicate? predicate);

    /// <summary>This node and the preceding axis, nearest first.</summary>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    ISequenceIterator IteratePrecedingOrSelfAxis(INodePredicate? predicate);

    /// <summary>The siblings before this node, nearest first.</summary>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    ISequenceIterator IteratePrecedingSiblingAxis(INodePredicate? predicate);

    /// <summary>This node and its preceding siblings, nearest first.</summary>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    ISequenceIterator IteratePrecedingSiblingOrSelfAxis(INodePredicate? predicate);

    /// <summary>This node, if it satisfies the predicate.</summary>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    ISequenceIterator IterateSelfAxis(INodePredicate? predicate);

    /// <summary>The parent node, or null for a root.</summary>
    IGNode? Parent { get; }

    /// <summary>Whether the node has any children.</summary>
    bool HasChildNodes { get; }

    /// <summary>
    /// The order of this node and another in document order: negative if this one comes
    /// first, 0 if they're the same node, positive if the other comes first. Nodes in
    /// different trees are ordered by their trees.
    /// </summary>
    /// <param name="other">The other node.</param>
    int CompareOrder(IGNode other);

    /// <summary>
    /// Appends an identifier for this node, unique among the nodes in a configuration, made
    /// of ASCII letters and digits (for <c>generate-id()</c>).
    /// </summary>
    /// <param name="buffer">Where to append it.</param>
    void GenerateId(StringBuilder buffer);
}
