// Ported from net/sf/saxon/tree/wrapper/RebasedNode.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Api;
using Sagain.Event;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Tree.Util;
using Sagain.Type.GNode;

namespace Sagain.Tree.Wrapper;

/// <summary>
/// A node of a <see cref="RebasedDocument"/>: the underlying node, with the base URI and
/// system ID the document's functions give. (Java <c>RebasedNode</c>.)
/// </summary>
internal class RebasedNode : AbstractVirtualNode, IWrappingFunction
{
    /// <summary>A wrapper for a node.</summary>
    /// <param name="node">The node.</param>
    /// <param name="parent">The wrapper of its parent, or null if not known.</param>
    protected RebasedNode(INodeInfo node, RebasedNode? parent)
    {
        _node = node ?? throw new ArgumentNullException(nameof(node));
        _parent = parent;
    }

    /// <summary>Makes a wrapper for a node of a rebased document.</summary>
    /// <param name="node">The node.</param>
    /// <param name="docWrapper">The rebased document.</param>
    /// <param name="parent">The wrapper of its parent, or null if not known.</param>
    /// <returns>The wrapper.</returns>
    public static RebasedNode MakeWrapper(INodeInfo node, RebasedDocument docWrapper, RebasedNode? parent) =>
        new(node, parent) { _docWrapper = docWrapper };

    /// <inheritdoc/>
    public IVirtualNode MakeWrapper(INodeInfo node, IVirtualNode? parent) =>
        new RebasedNode(node, (RebasedNode?)parent) { _docWrapper = _docWrapper };

    private RebasedDocument Doc => (RebasedDocument)_docWrapper;

    /// <inheritdoc/>
    public override string? BaseUri => Doc.BaseUriMapper(_node);

    /// <inheritdoc/>
    public override string? SystemId
    {
        get => Doc.SystemIdMapper(_node);
        set => base.SystemId = value;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is RebasedNode other && _node.Equals(other._node);

    /// <inheritdoc/>
    public override int GetHashCode() => _node.GetHashCode();

    /// <inheritdoc/>
    public override int CompareOrder(IGNode other) =>
        other is RebasedNode r ? _node.CompareOrder(r._node) : _node.CompareOrder(other);

    /// <inheritdoc/>
    public override INodeInfo? Parent
    {
        get
        {
            if (_parent is null && _node.Parent is INodeInfo realParent)
            {
                _parent = MakeWrapper(realParent, Doc, null);
            }
            return _parent;
        }
    }

    /// <inheritdoc/>
    public override void Copy(IReceiver receiver, int copyOptions, ILocation location) =>
        Navigator.Copy(this, receiver, copyOptions, location);

    private WrappingIterator Wrap(ISequenceIterator @base) => new(@base, this, null);

    /// <inheritdoc/>
    public override ISequenceIterator IterateAncestorAxis(INodePredicate? predicate) => Wrap(_node.IterateAncestorAxis(predicate));

    /// <inheritdoc/>
    public override ISequenceIterator IterateAncestorOrSelfAxis(INodePredicate? predicate) => Wrap(_node.IterateAncestorOrSelfAxis(predicate));

    /// <inheritdoc/>
    public override ISequenceIterator IterateAttributeAxis(INodePredicate? predicate) => Wrap(_node.IterateAttributeAxis(predicate));

    /// <inheritdoc/>
    public override ISequenceIterator IterateChildAxis(INodePredicate? predicate) => Wrap(_node.IterateChildAxis(predicate));

    /// <inheritdoc/>
    public override ISequenceIterator IterateDescendantAxis(INodePredicate? predicate) => Wrap(_node.IterateDescendantAxis(predicate));

    /// <inheritdoc/>
    public override ISequenceIterator IterateDescendantOrSelfAxis(INodePredicate? predicate) => Wrap(_node.IterateDescendantOrSelfAxis(predicate));

    /// <inheritdoc/>
    public override ISequenceIterator IterateFollowingAxis(INodePredicate? predicate) => Wrap(_node.IterateFollowingAxis(predicate));

    /// <inheritdoc/>
    public override ISequenceIterator IterateFollowingOrSelfAxis(INodePredicate? predicate) => Wrap(_node.IterateFollowingOrSelfAxis(predicate));

    /// <inheritdoc/>
    public override ISequenceIterator IterateFollowingSiblingAxis(INodePredicate? predicate) => Wrap(_node.IterateFollowingSiblingAxis(predicate));

    /// <inheritdoc/>
    public override ISequenceIterator IterateFollowingSiblingOrSelfAxis(INodePredicate? predicate) => Wrap(_node.IterateFollowingSiblingOrSelfAxis(predicate));

    /// <inheritdoc/>
    public override ISequenceIterator IterateNamespaceAxis(INodePredicate? predicate) => Wrap(_node.IterateNamespaceAxis(predicate));

    /// <inheritdoc/>
    public override ISequenceIterator IterateParentAxis(INodePredicate? predicate) => Wrap(_node.IterateParentAxis(predicate));

    /// <inheritdoc/>
    public override ISequenceIterator IteratePrecedingAxis(INodePredicate? predicate) => Wrap(_node.IteratePrecedingAxis(predicate));

    /// <inheritdoc/>
    public override ISequenceIterator IteratePrecedingOrSelfAxis(INodePredicate? predicate) => Wrap(_node.IteratePrecedingOrSelfAxis(predicate));

    /// <inheritdoc/>
    public override ISequenceIterator IteratePrecedingSiblingAxis(INodePredicate? predicate) => Wrap(_node.IteratePrecedingSiblingAxis(predicate));

    /// <inheritdoc/>
    public override ISequenceIterator IteratePrecedingSiblingOrSelfAxis(INodePredicate? predicate) => Wrap(_node.IteratePrecedingSiblingOrSelfAxis(predicate));

    /// <inheritdoc/>
    public override ISequenceIterator IterateSelfAxis(INodePredicate? predicate) => Wrap(_node.IterateSelfAxis(predicate));
}
