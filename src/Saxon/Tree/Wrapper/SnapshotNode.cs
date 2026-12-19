// Ported from net/sf/saxon/tree/wrapper/SnapshotNode.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Api;
using Sagain.Event;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Str;
using Sagain.Tree.Iter;
using Sagain.Tree.Util;
using Sagain.Type;

namespace Sagain.Tree.Wrapper;

/// <summary>
/// A node in the result of <c>fn:snapshot</c>: a virtual copy of a node together with its
/// ancestors (with their attributes and namespaces) and its own subtree, but not its
/// ancestors' other descendants. The node that was copied is the pivot.
/// </summary>
internal class SnapshotNode : VirtualCopy
{
    /// <summary>The node in the source tree that was snapshotted.</summary>
    private protected readonly INodeInfo _pivot;

    /// <summary>Creates a snapshot node.</summary>
    /// <param name="base">The node in the source tree that this node copies.</param>
    /// <param name="pivot">The node that was snapshotted.</param>
    protected SnapshotNode(INodeInfo @base, INodeInfo pivot) : base(@base, (pivot ?? throw new ArgumentNullException(nameof(pivot))).Root)
    {
        _pivot = pivot;
    }

    /// <summary>Makes a snapshot of a node.</summary>
    /// <param name="original">The node.</param>
    /// <returns>The copy of the node, in a new tree.</returns>
    public static SnapshotNode MakeSnapshot(INodeInfo original)
    {
        var vc = new SnapshotNode(original, original);
        var config = original.Configuration;
        var doc = new VirtualTreeInfo(config)
        {
            DocumentNumber = config.DocumentNumberAllocator.AllocateDocumentNumber(),
            IsCopyAccumulators = true,
        };
        vc._tree = doc;
        doc.RootNode = vc.Root;
        return vc;
    }

    /// <inheritdoc/>
    protected override VirtualCopy Wrap(INodeInfo node) => new SnapshotNode(node, _pivot) { _tree = _tree };

    /// <inheritdoc/>
    public override UnicodeString UnicodeStringValue =>
        Navigator.IsAncestorOrSelf(_original, _pivot) ? _pivot.UnicodeStringValue : _original.UnicodeStringValue;

    /// <inheritdoc/>
    public override INodeInfo? Parent
    {
        get
        {
            if (_parent is null)
            {
                var basep = (INodeInfo?)_original.Parent;
                if (basep is null)
                {
                    return null;
                }
                _parent = Wrap(basep);
            }
            return _parent;
        }
    }

    /// <inheritdoc/>
    public override void Copy(IReceiver receiver, int copyOptions, ILocation location) =>
        Navigator.Copy(this, receiver, copyOptions, location);

    /// <inheritdoc/>
    public override IAtomicSequence Atomize()
    {
        switch (NodeKind)
        {
            case SaxonType.Attribute:
            case SaxonType.Text:
            case SaxonType.Comment:
            case SaxonType.ProcessingInstruction:
            case SaxonType.Namespace:
                return _original.Atomize();
            default:
                return Navigator.IsAncestorOrSelf(_pivot, _original)
                    ? _original.Atomize()
                    : Value.StringValue.MakeUntypedAtomic(_pivot.UnicodeStringValue);
        }
    }

    /// <summary>Whether this node copies a proper ancestor of the pivot.</summary>
    public bool IsAncestorOfPivot => !_original.Equals(_pivot) && Navigator.IsAncestorOrSelf(_original, _pivot);

    /// <inheritdoc/>
    public override ISequenceIterator IterateChildAxis(INodePredicate? predicate) =>
        IsAncestorOfPivot ? Navigator.FilteredSingleton(GetChildOfAncestorNode(), predicate) : base.IterateChildAxis(predicate);

    /// <inheritdoc/>
    public override ISequenceIterator IterateDescendantAxis(INodePredicate? predicate) =>
        IsAncestorOfPivot
            ? Navigator.Filter(new Navigator.DescendantIterator(this, false, true), predicate)
            : base.IterateDescendantAxis(predicate);

    /// <inheritdoc/>
    public override ISequenceIterator IterateDescendantOrSelfAxis(INodePredicate? predicate) =>
        IsAncestorOfPivot
            ? Navigator.Filter(new Navigator.DescendantIterator(this, true, true), predicate)
            : base.IterateDescendantOrSelfAxis(predicate);

    /// <inheritdoc/>
    public override ISequenceIterator IterateFollowingSiblingAxis(INodePredicate? predicate) =>
        IsAncestorOfPivot ? EmptyIterator.Instance : base.IterateFollowingSiblingAxis(predicate);

    /// <inheritdoc/>
    public override ISequenceIterator IteratePrecedingSiblingAxis(INodePredicate? predicate) =>
        IsAncestorOfPivot ? EmptyIterator.Instance : base.IteratePrecedingSiblingAxis(predicate);

    /// <inheritdoc/>
    public override ISequenceIterator IterateFollowingAxis(INodePredicate? predicate) =>
        IsAncestorOfPivot ? EmptyIterator.Instance : Navigator.Filter(new Navigator.FollowingIterator(this), predicate);

    /// <inheritdoc/>
    public override ISequenceIterator IteratePrecedingAxis(INodePredicate? predicate) =>
        IsAncestorOfPivot ? EmptyIterator.Instance : Navigator.Filter(new Navigator.PrecedingIterator(this, false), predicate);

    private SnapshotNode? GetChildOfAncestorNode()
    {
        var pivotKind = _pivot.NodeKind;
        var p = (SnapshotNode)Wrap(_pivot);
        if ((pivotKind == SaxonType.Attribute || pivotKind == SaxonType.Namespace) && p.Parent!.Equals(this))
        {
            return null;
        }
        while (true)
        {
            var q = (SnapshotNode?)p.Parent ?? throw new InvalidOperationException("No child of the ancestor node");
            if (q.Equals(this))
            {
                return p;
            }
            p = q;
        }
    }

    /// <inheritdoc/>
    protected override bool IsIncludedInCopy(INodeInfo sourceNode)
    {
        switch ((sourceNode ?? throw new ArgumentNullException(nameof(sourceNode))).NodeKind)
        {
            case SaxonType.Attribute:
            case SaxonType.Namespace:
                return IsIncludedInCopy((INodeInfo)sourceNode.Parent!);
            default:
                return Navigator.IsAncestorOrSelf(_pivot, sourceNode) || Navigator.IsAncestorOrSelf(sourceNode, _pivot);
        }
    }
}
