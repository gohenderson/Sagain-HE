// Ported from net/sf/saxon/tree/wrapper/VirtualCopy.java (Saxon-HE 13.1).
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
/// A virtual copy of a node: it behaves as a copy of the subtree rooted at a node, with its own
/// identity, without copying anything. Each node of the copy wraps the node it copies. Used by
/// <c>fn:copy-of</c> and <c>fn:snapshot</c>.
/// </summary>
internal class VirtualCopy : INodeInfo
{
    private protected Func<string?> _systemIdSupplier;
    private protected readonly INodeInfo _original;
    private protected VirtualCopy? _parent;
    private protected VirtualTreeInfo? _tree;
    private protected readonly INodeInfo _root; // the node forming the root of the subtree that was copied
    private bool _dropNamespaces;

    /// <summary>Creates a virtual copy of a node.</summary>
    /// <param name="base">The node being copied.</param>
    /// <param name="root">The root of the subtree being copied.</param>
    protected VirtualCopy(INodeInfo @base, INodeInfo root)
    {
        _original = @base ?? throw new ArgumentNullException(nameof(@base));
        _systemIdSupplier = () => @base.BaseUri;
        _root = root;
    }

    /// <summary>Makes a virtual copy of a node: the root of a new tree.</summary>
    /// <param name="original">The node to copy.</param>
    public static VirtualCopy MakeVirtualCopy(INodeInfo original)
    {
        while (original is VirtualCopy copy)
        {
            original = copy._original;
        }
        var vc = new VirtualCopy(original, original);
        var config = original.Configuration;
        var doc = new VirtualTreeInfo(config, vc)
        {
            DocumentNumber = config.DocumentNumberAllocator.AllocateDocumentNumber(),
        };
        vc._tree = doc;
        return vc;
    }

    /// <summary>Wraps a node of the original tree as a node of this copy.</summary>
    /// <param name="node">The node to wrap.</param>
    protected virtual VirtualCopy Wrap(INodeInfo node)
    {
        return new VirtualCopy(node, _root)
        {
            _tree = _tree,
            _systemIdSupplier = _systemIdSupplier,
            _dropNamespaces = _dropNamespaces,
        };
    }

    /// <summary>The node in the original tree that this node copies.</summary>
    public INodeInfo OriginalNode => _original;

    /// <summary>The tree of the copy.</summary>
    public VirtualTreeInfo TreeInfo => _tree!;

    ITreeInfo INodeInfo.TreeInfo => _tree!;

    /// <summary>
    /// Sets whether namespaces are dropped: if so, the copy has only the namespaces its
    /// element and attribute names use.
    /// </summary>
    /// <param name="drop">Whether to drop namespaces.</param>
    public void SetDropNamespaces(bool drop) => _dropNamespaces = drop;

    /// <inheritdoc/>
    public NamespaceMap? AllNamespaces
    {
        get
        {
            if (NodeKind == SaxonType.Element)
            {
                if (_dropNamespaces)
                {
                    var nsMap = NamespaceMap.Empty;
                    var ns = NamespaceUri;
                    if (!ns.IsEmpty)
                    {
                        nsMap = nsMap.Put(Prefix, ns);
                    }
                    var iter = _original.IterateAttributeAxis(AnyGNode.Instance);
                    while (iter.Next() is INodeInfo att)
                    {
                        if (!att.NamespaceUri.IsEmpty)
                        {
                            nsMap = nsMap.Put(att.Prefix, att.NamespaceUri);
                        }
                    }
                    return nsMap;
                }
                return _original.AllNamespaces;
            }
            return null;
        }
    }

    /// <inheritdoc/>
    public int Fingerprint => _original.Fingerprint;

    /// <inheritdoc/>
    public bool HasFingerprint => _original.HasFingerprint;

    /// <inheritdoc/>
    public int NodeKind => _original.NodeKind;

    /// <summary>Whether another node is the same node: the copy of the same node, in the same copy.</summary>
    /// <param name="obj">The other node.</param>
    public override bool Equals(object? obj) =>
        obj is VirtualCopy other && ReferenceEquals(TreeInfo, other.TreeInfo) && _original.Equals(other._original);

    /// <inheritdoc/>
    public override int GetHashCode() =>
        _original.GetHashCode() ^ ((int)(TreeInfo.DocumentNumber & 0x7fffffff) << 19);

    /// <inheritdoc/>
    public string? SystemId
    {
        get => _systemIdSupplier();
        set => _systemIdSupplier = () => value;
    }

    /// <inheritdoc/>
    public string? BaseUri => Navigator.GetBaseUri(this);

    /// <inheritdoc/>
    public int LineNumber => _original.LineNumber;

    /// <inheritdoc/>
    public int ColumnNumber => _original.ColumnNumber;

    /// <inheritdoc/>
    public ILocation SaveLocation() => this;

    /// <inheritdoc/>
    public int CompareOrder(IGNode other)
    {
        if (other is VirtualCopy vc)
        {
            var c = _root.CompareOrder(vc._root);
            return c == 0 ? _original.CompareOrder(vc._original) : c;
        }
        return (other ?? throw new ArgumentNullException(nameof(other))).CompareOrder(_original);
    }

    /// <inheritdoc/>
    public virtual UnicodeString UnicodeStringValue => _original.UnicodeStringValue;

    /// <inheritdoc/>
    public string StringValue => UnicodeStringValue.ToString();

    /// <inheritdoc/>
    public string LocalPart => _original.LocalPart;

    /// <inheritdoc/>
    public NamespaceUri NamespaceUri => _original.NamespaceUri;

    /// <inheritdoc/>
    public string Prefix => _original.Prefix;

    /// <inheritdoc/>
    public string DisplayName => _original.DisplayName;

    /// <inheritdoc/>
    public StructuredQName QName => NodeInfoDefaults.QName(this);

    /// <inheritdoc/>
    public string Uri => NodeInfoDefaults.Uri(this);

    /// <inheritdoc/>
    public Configuration Configuration => _original.Configuration;

    /// <inheritdoc/>
    public ISchemaType? SchemaType => _original.SchemaType;

    /// <inheritdoc/>
    public virtual INodeInfo? Parent
    {
        get
        {
            if (_original.Equals(_root))
            {
                return null;
            }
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

    IGNode? IGNode.Parent => Parent;

    /// <inheritdoc/>
    public ISequenceIterator IterateAttributeAxis(INodePredicate? predicate) =>
        MakeCopier(_original.IterateAttributeAxis(predicate), this, false);

    /// <inheritdoc/>
    public virtual ISequenceIterator IterateChildAxis(INodePredicate? predicate) =>
        MakeCopier(_original.IterateChildAxis(predicate), this, false);

    /// <inheritdoc/>
    public virtual ISequenceIterator IterateDescendantAxis(INodePredicate? predicate) =>
        MakeCopier(_original.IterateDescendantAxis(predicate), null, false);

    /// <inheritdoc/>
    public virtual ISequenceIterator IterateDescendantOrSelfAxis(INodePredicate? predicate) =>
        MakeCopier(_original.IterateDescendantOrSelfAxis(predicate), null, false);

    /// <inheritdoc/>
    public virtual ISequenceIterator IterateFollowingAxis(INodePredicate? predicate) =>
        MakeCopier(_original.IterateFollowingAxis(predicate), null, true);

    /// <inheritdoc/>
    public virtual ISequenceIterator IterateFollowingSiblingAxis(INodePredicate? predicate) =>
        MakeCopier(_original.IterateFollowingSiblingAxis(predicate), _parent, true);

    /// <inheritdoc/>
    public virtual ISequenceIterator IteratePrecedingAxis(INodePredicate? predicate) =>
        MakeCopier(_original.IteratePrecedingAxis(predicate), null, true);

    /// <inheritdoc/>
    public virtual ISequenceIterator IteratePrecedingSiblingAxis(INodePredicate? predicate) =>
        MakeCopier(_original.IteratePrecedingSiblingAxis(predicate), _parent, true);

    /// <inheritdoc/>
    public ISequenceIterator IterateSelfAxis(INodePredicate? predicate) =>
        MakeCopier(_original.IterateSelfAxis(predicate), _parent, false);

    /// <inheritdoc/>
    public ISequenceIterator IterateAncestorAxis(INodePredicate? predicate) =>
        GNodeDefaults.IterateAncestorAxis(this, predicate);

    /// <inheritdoc/>
    public ISequenceIterator IterateAncestorOrSelfAxis(INodePredicate? predicate) =>
        GNodeDefaults.IterateAncestorOrSelfAxis(this, predicate);

    /// <inheritdoc/>
    public ISequenceIterator IterateFollowingOrSelfAxis(INodePredicate? predicate) =>
        GNodeDefaults.IterateFollowingOrSelfAxis(this, predicate);

    /// <inheritdoc/>
    public ISequenceIterator IterateFollowingSiblingOrSelfAxis(INodePredicate? predicate) =>
        GNodeDefaults.IterateFollowingSiblingOrSelfAxis(this, predicate);

    /// <inheritdoc/>
    public ISequenceIterator IterateNamespaceAxis(INodePredicate? predicate) =>
        GNodeDefaults.IterateNamespaceAxis(this, predicate);

    /// <inheritdoc/>
    public ISequenceIterator IterateParentAxis(INodePredicate? predicate) =>
        GNodeDefaults.IterateParentAxis(this, predicate);

    /// <inheritdoc/>
    public ISequenceIterator IteratePrecedingOrSelfAxis(INodePredicate? predicate) =>
        GNodeDefaults.IteratePrecedingOrSelfAxis(this, predicate);

    /// <inheritdoc/>
    public ISequenceIterator IteratePrecedingSiblingOrSelfAxis(INodePredicate? predicate) =>
        GNodeDefaults.IteratePrecedingSiblingOrSelfAxis(this, predicate);

    /// <inheritdoc/>
    public string? GetAttributeValue(NamespaceUri uri, string local) => _original.GetAttributeValue(uri, local);

    /// <inheritdoc/>
    public INodeInfo Root
    {
        get
        {
            INodeInfo n = this;
            while (true)
            {
                var p = (INodeInfo?)((IGNode)n).Parent;
                if (p is null)
                {
                    return n;
                }
                n = p;
            }
        }
    }

    /// <inheritdoc/>
    public bool HasChildNodes => _original.HasChildNodes;

    /// <inheritdoc/>
    public void GenerateId(StringBuilder buffer)
    {
        if (buffer is null)
        {
            throw new ArgumentNullException(nameof(buffer));
        }
        buffer.Append('d');
        buffer.Append(TreeInfo.DocumentNumber);
        _original.GenerateId(buffer);
    }

    /// <inheritdoc/>
    public virtual void Copy(IReceiver receiver, int copyOptions, ILocation location)
    {
        if (_dropNamespaces)
        {
            copyOptions &= ~CopyOptions.AllNamespaces;
        }
        _original.Copy(receiver, copyOptions, location);
    }

    /// <inheritdoc/>
    public NamespaceBinding[]? GetDeclaredNamespaces(NamespaceBinding[]? buffer)
    {
        if (NodeKind != SaxonType.Element)
        {
            return null;
        }
        if (_dropNamespaces)
        {
            var allNamespaces = new List<NamespaceBinding>(5);
            var ns = NamespaceUri;
            if (ns.IsEmpty)
            {
                if (Parent is not null && !Parent.NamespaceUri.IsEmpty)
                {
                    allNamespaces.Add(new NamespaceBinding("", NamespaceUri.Null));
                }
            }
            else
            {
                allNamespaces.Add(new NamespaceBinding(Prefix, NamespaceUri));
            }
            foreach (var att in _original.Attributes())
            {
                var name = att.NodeName;
                // (The Java tests the attribute's namespace URI for null, which it never is.)
                var b = new NamespaceBinding(name.Prefix, name.NamespaceUri);
                if (!allNamespaces.Contains(b))
                {
                    allNamespaces.Add(b);
                }
            }
            return allNamespaces.ToArray();
        }
        if (ReferenceEquals(_original, _root))
        {
            var bindings = new List<NamespaceBinding>();
            foreach (var binding in _original.AllNamespaces!)
            {
                bindings.Add(binding);
            }
            return bindings.ToArray();
        }
        return _original.GetDeclaredNamespaces(buffer);
    }

    /// <inheritdoc/>
    public virtual IAtomicSequence Atomize() => _original.Atomize();

    /// <inheritdoc/>
    public bool IsId => _original.IsId;

    /// <inheritdoc/>
    public bool IsIdref => _original.IsIdref;

    /// <inheritdoc/>
    public bool IsNilled => _original.IsNilled;

    /// <inheritdoc/>
    public bool IsStreamed => false;

    /// <inheritdoc/>
    public string? PublicId => _original.PublicId;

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

    /// <summary>Whether a node of the original tree is within the subtree that was copied.</summary>
    /// <param name="sourceNode">The node.</param>
    protected virtual bool IsIncludedInCopy(INodeInfo sourceNode) => Navigator.IsAncestorOrSelf(_root, sourceNode);

    /// <summary>Makes an iterator that wraps the nodes of an axis of the original tree.</summary>
    /// <param name="axis">The axis of the original tree.</param>
    /// <param name="newParent">The parent to give the wrapped nodes, or null if it isn't known.</param>
    /// <param name="testInclusion">Whether to stop at the first node outside the copied subtree.</param>
    protected virtual ISequenceIterator MakeCopier(ISequenceIterator axis, VirtualCopy? newParent, bool testInclusion) =>
        new VirtualCopier(this, axis, newParent, testInclusion);

    /// <summary>An iterator that wraps each node of an axis of the original tree.</summary>
    protected class VirtualCopier : ISequenceIterator
    {
        private readonly VirtualCopy _node;
        private readonly ISequenceIterator _base;
        private readonly VirtualCopy? _parent;
        private readonly bool _testInclusion;

        /// <summary>Creates the iterator.</summary>
        /// <param name="node">The node whose axis this is.</param>
        /// <param name="base">The axis of the original tree.</param>
        /// <param name="parent">The parent to give the wrapped nodes, or null.</param>
        /// <param name="testInclusion">Whether to stop at the first node outside the copied subtree.</param>
        public VirtualCopier(VirtualCopy node, ISequenceIterator @base, VirtualCopy? parent, bool testInclusion)
        {
            _node = node;
            _base = @base;
            _parent = parent;
            _testInclusion = testInclusion;
        }

        /// <inheritdoc/>
        public IItem? Next()
        {
            var next = (INodeInfo?)_base.Next();
            if (next is not null)
            {
                if (_testInclusion && !_node.IsIncludedInCopy(next))
                {
                    return null;
                }
                var vc = _node.Wrap(next);
                vc._parent = _parent;
                vc._systemIdSupplier = _node._systemIdSupplier;
                return vc;
            }
            return null;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            _base.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
