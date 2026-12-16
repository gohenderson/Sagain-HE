// Ported from net/sf/saxon/tree/wrapper/AbstractVirtualNode.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using System.Text;
using Sagain.Api;
using Sagain.Event;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Str;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Type.GNode;

namespace Sagain.Tree.Wrapper;

/// <summary>
/// The common part of virtual nodes that wrap a node and answer most questions from it.
/// Subclasses give the parent and the axes. (Java <c>AbstractVirtualNode</c>.)
/// </summary>
/// <remarks>.NET has no default interface methods, so the defaults the Java's
/// <c>NodeInfo</c> supplies are written out here.</remarks>
internal abstract class AbstractVirtualNode : IVirtualNode
{
    /// <summary>The node this one wraps.</summary>
    private protected INodeInfo _node = null!;

    /// <summary>The wrapper of the parent; null means not yet known.</summary>
    private protected AbstractVirtualNode? _parent;

    /// <summary>The tree this node belongs to.</summary>
    private protected ITreeInfo _docWrapper = null!;

    /// <inheritdoc/>
    public ITreeInfo TreeInfo => _docWrapper;

    /// <summary>The node this one wraps.</summary>
    public INodeInfo UnderlyingNode => _node;

    object IVirtualNode.UnderlyingNode => _node;

    /// <inheritdoc/>
    public object RealNode
    {
        get
        {
            object u = this;
            do
            {
                u = ((IVirtualNode)u).UnderlyingNode;
            }
            while (u is IVirtualNode);
            return u;
        }
    }

    /// <inheritdoc/>
    public Configuration Configuration => _node.Configuration;

    /// <inheritdoc/>
    public int Fingerprint => _node.HasFingerprint ? _node.Fingerprint : throw new NotSupportedException();

    /// <inheritdoc/>
    public bool HasFingerprint => _node.HasFingerprint;

    /// <inheritdoc/>
    public int NodeKind => _node.NodeKind;

    /// <inheritdoc/>
    public virtual IAtomicSequence Atomize() => _node.Atomize();

    /// <inheritdoc/>
    public ISchemaType? SchemaType => _node.SchemaType;

    /// <inheritdoc/>
    public override bool Equals(object? obj) =>
        obj is AbstractVirtualNode other ? _node.Equals(other._node) : _node.Equals(obj);

    /// <inheritdoc/>
    public override int GetHashCode() => _node.GetHashCode() ^ 0x3c3c3c3c;

    /// <inheritdoc/>
    public virtual string? SystemId
    {
        get => _node.SystemId;
        set => _node.SystemId = value;
    }

    /// <inheritdoc/>
    public virtual string? BaseUri => _node.BaseUri;

    /// <inheritdoc/>
    public int LineNumber => _node.LineNumber;

    /// <inheritdoc/>
    public int ColumnNumber => _node.ColumnNumber;

    /// <inheritdoc/>
    public string? PublicId => _node.PublicId;

    /// <inheritdoc/>
    public ILocation SaveLocation() => this;

    /// <inheritdoc/>
    public virtual int CompareOrder(IGNode other) =>
        other is AbstractVirtualNode v ? _node.CompareOrder(v._node) : _node.CompareOrder(other);

    /// <inheritdoc/>
    public virtual UnicodeString UnicodeStringValue => _node.UnicodeStringValue;

    /// <inheritdoc/>
    public string StringValue => UnicodeStringValue.ToString();

    /// <inheritdoc/>
    public string LocalPart => _node.LocalPart;

    /// <inheritdoc/>
    public NamespaceUri NamespaceUri => _node.NamespaceUri;

    /// <inheritdoc/>
    public string Prefix => _node.Prefix;

    /// <inheritdoc/>
    public string DisplayName => _node.DisplayName;

    /// <inheritdoc/>
    public StructuredQName QName => NodeInfoDefaults.QName(this);

    /// <inheritdoc/>
    public string Uri => NodeInfoDefaults.Uri(this);

    /// <inheritdoc/>
    public string? GetAttributeValue(NamespaceUri uri, string local) => _node.GetAttributeValue(uri, local);

    /// <inheritdoc/>
    public abstract INodeInfo? Parent { get; }

    IGNode? IGNode.Parent => Parent;

    /// <inheritdoc/>
    public INodeInfo Root
    {
        get
        {
            INodeInfo p = this;
            while (true)
            {
                var q = p.Parent as INodeInfo;
                if (q is null)
                {
                    return p;
                }
                p = q;
            }
        }
    }

    /// <inheritdoc/>
    public bool HasChildNodes => _node.HasChildNodes;

    /// <inheritdoc/>
    public void GenerateId(StringBuilder buffer) => _node.GenerateId(buffer);

    /// <inheritdoc/>
    public NamespaceBinding[]? GetDeclaredNamespaces(NamespaceBinding[]? buffer) => _node.GetDeclaredNamespaces(buffer);

    /// <inheritdoc/>
    public NamespaceMap? AllNamespaces => _node.AllNamespaces;

    /// <inheritdoc/>
    public bool IsId => _node.IsId;

    /// <inheritdoc/>
    public bool IsIdref => _node.IsIdref;

    /// <inheritdoc/>
    public bool IsNilled => _node.IsNilled;

    /// <inheritdoc/>
    public bool IsStreamed => false;

    /// <inheritdoc/>
    public abstract void Copy(IReceiver receiver, int copyOptions, ILocation location);

    /// <inheritdoc/>
    public abstract ISequenceIterator IterateAncestorAxis(INodePredicate? predicate);

    /// <inheritdoc/>
    public abstract ISequenceIterator IterateAncestorOrSelfAxis(INodePredicate? predicate);

    /// <inheritdoc/>
    public abstract ISequenceIterator IterateAttributeAxis(INodePredicate? predicate);

    /// <inheritdoc/>
    public abstract ISequenceIterator IterateChildAxis(INodePredicate? predicate);

    /// <inheritdoc/>
    public abstract ISequenceIterator IterateDescendantAxis(INodePredicate? predicate);

    /// <inheritdoc/>
    public abstract ISequenceIterator IterateDescendantOrSelfAxis(INodePredicate? predicate);

    /// <inheritdoc/>
    public abstract ISequenceIterator IterateFollowingAxis(INodePredicate? predicate);

    /// <inheritdoc/>
    public abstract ISequenceIterator IterateFollowingOrSelfAxis(INodePredicate? predicate);

    /// <inheritdoc/>
    public abstract ISequenceIterator IterateFollowingSiblingAxis(INodePredicate? predicate);

    /// <inheritdoc/>
    public abstract ISequenceIterator IterateFollowingSiblingOrSelfAxis(INodePredicate? predicate);

    /// <inheritdoc/>
    public abstract ISequenceIterator IterateNamespaceAxis(INodePredicate? predicate);

    /// <inheritdoc/>
    public abstract ISequenceIterator IterateParentAxis(INodePredicate? predicate);

    /// <inheritdoc/>
    public abstract ISequenceIterator IteratePrecedingAxis(INodePredicate? predicate);

    /// <inheritdoc/>
    public abstract ISequenceIterator IteratePrecedingOrSelfAxis(INodePredicate? predicate);

    /// <inheritdoc/>
    public abstract ISequenceIterator IteratePrecedingSiblingAxis(INodePredicate? predicate);

    /// <inheritdoc/>
    public abstract ISequenceIterator IteratePrecedingSiblingOrSelfAxis(INodePredicate? predicate);

    /// <inheritdoc/>
    public abstract ISequenceIterator IterateSelfAxis(INodePredicate? predicate);

    /// <inheritdoc/>
    public IEnumerable<INodeInfo> Children() => NodeInfoDefaults.Children(this);

    /// <inheritdoc/>
    public IEnumerable<INodeInfo> Children(INodePredicate filter) => NodeInfoDefaults.Children(this, filter);

    /// <inheritdoc/>
    public IAttributeMap Attributes() => NodeInfoDefaults.Attributes(this);

    /// <inheritdoc/>
    public Genre Genre => Genre.XNode;

    /// <summary>Null: the item has no label. (Java <c>Item.getLabel()</c>'s default.)</summary>
    public Ma.Map.MapItem? Label => null;

    /// <inheritdoc/>
    public string ToShortString() => NodeInfoDefaults.ToShortString(this);

    /// <inheritdoc/>
    public IItem Head() => this;

    /// <inheritdoc/>
    public ISequenceIterator Iterate() => ItemDefaults.Iterate(this);

    /// <inheritdoc/>
    public IGroundedValue Materialize() => this;

    /// <inheritdoc/>
    public ISequence MakeRepeatable() => this;

    /// <inheritdoc/>
    public IItem? ItemAt(int n) => ItemDefaults.ItemAt(this, n);

    /// <inheritdoc/>
    public IGroundedValue Subsequence(int start, int length) => ItemDefaults.Subsequence(this, start, length);

    /// <inheritdoc/>
    public int Length => 1;

    /// <inheritdoc/>
    public bool EffectiveBooleanValue() => true;

    /// <inheritdoc/>
    public IGroundedValue Reduce() => this;

    /// <inheritdoc/>
    public IGroundedValue Concatenate(params IGroundedValue[] others) => GroundedValueDefaults.Concatenate(this, others);
}
