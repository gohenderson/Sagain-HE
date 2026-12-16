// Ported from net/sf/saxon/tree/wrapper/SpaceStrippedNode.java (Saxon-HE 13.1).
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
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Tree.Wrapper;

/// <summary>
/// A node in a <see cref="SpaceStrippedDocument"/>: a view of a node of a tree built without
/// stripping, as if the whitespace text nodes the stripping rule names were not there.
/// (Java <c>SpaceStrippedNode</c>.)
/// </summary>
internal class SpaceStrippedNode : AbstractVirtualNode, IWrappingFunction
{
    /// <summary>A wrapper for a node.</summary>
    /// <param name="node">The node.</param>
    /// <param name="parent">The wrapper of its parent, or null if not known.</param>
    protected SpaceStrippedNode(INodeInfo node, SpaceStrippedNode? parent)
    {
        _node = node ?? throw new ArgumentNullException(nameof(node));
        _parent = parent;
    }

    /// <summary>Makes a wrapper for a node of a space-stripped document.</summary>
    /// <param name="node">The node.</param>
    /// <param name="docWrapper">The space-stripped document.</param>
    /// <param name="parent">The wrapper of its parent, or null if not known.</param>
    internal static SpaceStrippedNode MakeWrapper(INodeInfo node, SpaceStrippedDocument docWrapper, SpaceStrippedNode? parent) =>
        new(node, parent) { _docWrapper = docWrapper };

    /// <inheritdoc/>
    public IVirtualNode MakeWrapper(INodeInfo node, IVirtualNode? parent) =>
        new SpaceStrippedNode(node, (SpaceStrippedNode?)parent) { _docWrapper = _docWrapper };

    private SpaceStrippedDocument Doc => (SpaceStrippedDocument)_docWrapper;

    /// <summary>Whether a node of the underlying tree is kept in the stripped view.</summary>
    /// <param name="node">The node.</param>
    /// <param name="docWrapper">The space-stripped document.</param>
    /// <param name="actualParent">The node's parent in the underlying tree.</param>
    public static bool IsPreservedNode(INodeInfo node, SpaceStrippedDocument docWrapper, INodeInfo? actualParent)
    {
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        if (docWrapper is null)
        {
            throw new ArgumentNullException(nameof(docWrapper));
        }
        if (node.NodeKind != SaxonType.Text || actualParent is null || !Whitespace.IsAllWhite(node.UnicodeStringValue))
        {
            return true;
        }
        var type = actualParent.SchemaType;
        if (type is null || type.IsSimpleType || ((IComplexType)type).IsSimpleContent)
        {
            return true;
        }
        if (docWrapper.ContainsPreserveSpace)
        {
            var p = actualParent;
            while (p.NodeKind == SaxonType.Element)
            {
                var val = p.GetAttributeValue(NamespaceUri.Xml, "space");
                if (val is not null)
                {
                    if (val == "preserve")
                    {
                        return true;
                    }
                    if (val == "default")
                    {
                        break;
                    }
                }
                p = (INodeInfo)p.Parent!;
            }
        }
        try
        {
            var preserve = docWrapper.StrippingRule.IsSpacePreserving(NameOfNode.MakeName(actualParent), null);
            return preserve == Stripper.AlwaysPreserve;
        }
        catch (Trans.XPathException)
        {
            return true;
        }
    }

    /// <inheritdoc/>
    public override IAtomicSequence Atomize() =>
        NodeKind == SaxonType.Element ? SchemaType!.Atomize(this) : _node.Atomize();

    /// <inheritdoc/>
    public override bool Equals(object? obj) =>
        obj is SpaceStrippedNode other ? _node.Equals(other._node) : _node.Equals(obj);

    /// <inheritdoc/>
    public override int GetHashCode() => _node.GetHashCode();

    /// <inheritdoc/>
    public override int CompareOrder(IGNode other) =>
        other is SpaceStrippedNode s ? _node.CompareOrder(s._node) : _node.CompareOrder(other);

    /// <inheritdoc/>
    public override UnicodeString UnicodeStringValue
    {
        get
        {
            switch (NodeKind)
            {
                case SaxonType.Document:
                case SaxonType.Element:
                    var sb = new UnicodeBuilder();
                    using (var iter = IterateDescendantAxis(NodeKindType.Text))
                    {
                        while (iter.Next() is INodeInfo it)
                        {
                            sb.Accept(it.UnicodeStringValue);
                        }
                    }
                    return sb.ToUnicodeString();
                default:
                    return _node.UnicodeStringValue;
            }
        }
    }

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

    private StrippingIterator Strip(ISequenceIterator @base, SpaceStrippedNode? parent) => new(@base, Doc, parent);

    /// <inheritdoc/>
    public override ISequenceIterator IterateAncestorAxis(INodePredicate? predicate) => Strip(_node.IterateAncestorAxis(predicate), null);

    /// <inheritdoc/>
    public override ISequenceIterator IterateAncestorOrSelfAxis(INodePredicate? predicate) => Strip(_node.IterateAncestorOrSelfAxis(predicate), null);

    /// <inheritdoc/>
    public override ISequenceIterator IterateDescendantAxis(INodePredicate? predicate) => Strip(_node.IterateDescendantAxis(predicate), null);

    /// <inheritdoc/>
    public override ISequenceIterator IterateDescendantOrSelfAxis(INodePredicate? predicate) => Strip(_node.IterateDescendantOrSelfAxis(predicate), null);

    /// <inheritdoc/>
    public override ISequenceIterator IterateFollowingAxis(INodePredicate? predicate) => Strip(_node.IterateFollowingAxis(predicate), null);

    /// <inheritdoc/>
    public override ISequenceIterator IterateFollowingOrSelfAxis(INodePredicate? predicate) => Strip(_node.IterateFollowingOrSelfAxis(predicate), null);

    /// <inheritdoc/>
    public override ISequenceIterator IterateFollowingSiblingAxis(INodePredicate? predicate) =>
        Parent is SpaceStrippedNode p ? Strip(_node.IterateFollowingSiblingAxis(predicate), p) : EmptyIterator.Instance;

    /// <inheritdoc/>
    public override ISequenceIterator IterateFollowingSiblingOrSelfAxis(INodePredicate? predicate) =>
        Parent is SpaceStrippedNode p ? Strip(_node.IterateFollowingSiblingOrSelfAxis(predicate), p) : Navigator.FilteredSingleton(this, predicate);

    /// <inheritdoc/>
    public override ISequenceIterator IterateParentAxis(INodePredicate? predicate) => Strip(_node.IterateParentAxis(predicate), null);

    /// <inheritdoc/>
    public override ISequenceIterator IteratePrecedingAxis(INodePredicate? predicate) => Strip(_node.IteratePrecedingAxis(predicate), null);

    /// <inheritdoc/>
    public override ISequenceIterator IteratePrecedingOrSelfAxis(INodePredicate? predicate) => Strip(_node.IteratePrecedingOrSelfAxis(predicate), null);

    /// <inheritdoc/>
    public override ISequenceIterator IteratePrecedingSiblingAxis(INodePredicate? predicate) =>
        Parent is SpaceStrippedNode p ? Strip(_node.IteratePrecedingSiblingAxis(predicate), p) : EmptyIterator.Instance;

    /// <inheritdoc/>
    public override ISequenceIterator IteratePrecedingSiblingOrSelfAxis(INodePredicate? predicate) =>
        Parent is SpaceStrippedNode p ? Strip(_node.IteratePrecedingSiblingOrSelfAxis(predicate), p) : Navigator.FilteredSingleton(this, predicate);

    /// <inheritdoc/>
    public override ISequenceIterator IterateSelfAxis(INodePredicate? predicate) => Strip(_node.IterateSelfAxis(predicate), null);

    /// <inheritdoc/>
    public override ISequenceIterator IterateAttributeAxis(INodePredicate? predicate) =>
        new WrappingIterator(_node.IterateAttributeAxis(predicate), this, this);

    /// <inheritdoc/>
    public override ISequenceIterator IterateNamespaceAxis(INodePredicate? predicate) =>
        new WrappingIterator(_node.IterateNamespaceAxis(predicate), this, this);

    /// <inheritdoc/>
    public override ISequenceIterator IterateChildAxis(INodePredicate? predicate) => Strip(_node.IterateChildAxis(predicate), this);

    /// <inheritdoc/>
    public override void Copy(IReceiver receiver, int copyOptions, ILocation location) =>
        _node.Copy(new Stripper(Doc.StrippingRule, receiver), copyOptions, location);

    private sealed class StrippingIterator : ISequenceIterator
    {
        private readonly ISequenceIterator _base;
        private readonly SpaceStrippedNode? _parent;
        private readonly SpaceStrippedDocument _docWrapper;

        public StrippingIterator(ISequenceIterator @base, SpaceStrippedDocument docWrapper, SpaceStrippedNode? parent)
        {
            _base = @base;
            _docWrapper = docWrapper;
            _parent = parent;
        }

        public IItem? Next()
        {
            INodeInfo? nextRealNode;
            do
            {
                nextRealNode = (INodeInfo?)_base.Next();
                if (nextRealNode is null)
                {
                    return null;
                }
            }
            while (!IsPreserved(nextRealNode));
            return MakeWrapper(nextRealNode, _docWrapper, _parent);
        }

        private bool IsPreserved(INodeInfo nextRealNode)
        {
            if (nextRealNode.NodeKind != SaxonType.Text)
            {
                return true;
            }
            var actualParent = _parent is null ? (INodeInfo?)nextRealNode.Parent : _parent._node;
            return IsPreservedNode(nextRealNode, _docWrapper, actualParent);
        }

        public void Dispose() => _base.Dispose();
    }
}
