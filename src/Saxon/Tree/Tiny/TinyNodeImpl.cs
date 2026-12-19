// Ported from net/sf/saxon/tree/tiny/TinyNodeImpl.java (Saxon-HE 13.1).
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
using Sagain.Tree.Iter;
using Sagain.Tree.Util;
using Sagain.Type;

namespace Sagain.Tree.Tiny;

/// <summary>
/// A node of a <see cref="TinyTree"/>: a small object holding the tree and the node number,
/// made when the node is asked for. Two objects for the same node are equal, so compare
/// nodes with <see cref="Equals(object)"/>, not <c>==</c>. (Java <c>TinyNodeImpl</c>.)
/// </summary>
internal abstract class TinyNodeImpl : INodeInfo
{
    /// <summary>
    /// The letter for each node kind that starts the node's part of a generated ID
    /// (Java <c>NODE_LETTER</c>).
    /// </summary>
    public static IReadOnlyList<char> NodeLetter { get; } =
        ['x', 'e', 'a', 't', 'x', 'x', 'x', 'p', 'c', 'r', 'x', 'x', 'x', 'n'];

    internal readonly TinyTree tree;
    internal readonly int nodeNr;
    internal TinyNodeImpl? parent;

    /// <summary>A node of a tree.</summary>
    /// <param name="tree">The tree.</param>
    /// <param name="nodeNr">The node number (for an attribute, the attribute number).</param>
    protected TinyNodeImpl(TinyTree tree, int nodeNr)
    {
        this.tree = tree ?? throw new ArgumentNullException(nameof(tree));
        this.nodeNr = nodeNr;
    }

    /// <summary><see cref="Om.Genre.XNode"/>.</summary>
    public Genre Genre => Genre.XNode;

    /// <summary>Null: the item has no label. (Java <c>Item.getLabel()</c>'s default.)</summary>
    public Ma.Map.MapItem? Label => null;

    /// <summary>The tree.</summary>
    public ITreeInfo TreeInfo => tree;

    /// <summary>The tree this node is in (Java <c>getTree()</c>).</summary>
    public TinyTree Tree => tree;

    /// <summary>The node's number in the tree, for Saxon's own use (Java <c>getNodeNumber()</c>).</summary>
    public int NodeNumber => nodeNr;

    /// <inheritdoc/>
    public abstract int NodeKind { get; }

    /// <summary>This node.</summary>
    public IItem Head() => this;

    /// <summary>Null, except for elements, attributes and documents (Java <c>getSchemaType</c>).</summary>
    public virtual ISchemaType? SchemaType => null;

    /// <summary>The column number, or -1 if column numbers aren't kept.</summary>
    public virtual int ColumnNumber => tree.GetColumnNumber(nodeNr);

    /// <summary>The line number, or -1 if line numbers aren't kept.</summary>
    public virtual int LineNumber => tree.GetLineNumber(nodeNr);

    /// <summary>Null: the public identifier isn't kept.</summary>
    public string? PublicId => null;

    /// <summary>This node: a node's location doesn't change.</summary>
    public ILocation SaveLocation() => this;

    /// <summary>The system identifier of the entity the node is in; setting it sets it for this node and those after it.</summary>
    public virtual string? SystemId
    {
        get => tree.GetSystemId(nodeNr);
        set => tree.SetSystemId(nodeNr, value);
    }

    /// <summary>
    /// Records the node's parent, if the caller knows it, so that <see cref="Parent"/>
    /// doesn't have to search for it.
    /// </summary>
    /// <param name="parent">The parent.</param>
    protected internal void SetParentNode(TinyNodeImpl? parent) => this.parent = parent;

    /// <summary>Whether <paramref name="obj"/> is the same node.</summary>
    /// <param name="obj">The other object.</param>
    public override bool Equals(object? obj) =>
        ReferenceEquals(this, obj)
        || (obj is TinyNodeImpl other && ReferenceEquals(tree, other.tree) && nodeNr == other.nodeNr
            && NodeKind == other.NodeKind);

    /// <summary>A hash code from the document number, node number and kind.</summary>
    public override int GetHashCode() => ((int)(tree.DocumentNumber & 0x3ff) << 20) ^ nodeNr ^ (NodeKind << 14);

    /// <summary>The base URI: by default, the parent's.</summary>
    public virtual string? BaseUri => ((INodeInfo)Parent!).BaseUri;

    /// <summary>
    /// The node's position in document order, for comparing: the node number in the top 32
    /// bits (attributes and namespaces use the bottom bits).
    /// </summary>
    protected internal virtual long SequenceNumber => (long)nodeNr << 32;

    /// <summary>-1, 0 or +1 as this node comes before, is, or comes after another node of the same document.</summary>
    /// <param name="other">The other node.</param>
    public int CompareOrder(IGNode other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        var a = SequenceNumber;
        if (other is TinyNodeImpl tiny)
        {
            var b = tiny.SequenceNumber;
            return a.CompareTo(b);
        }
        // it must be a namespace node, or a TinyTextualElementText node
        return 0 - other.CompareOrder(this);
    }

    /// <summary>True: names are held as fingerprints.</summary>
    public bool HasFingerprint => true;

    /// <summary>The fingerprint of the node's name, or -1 for an unnamed node.</summary>
    public virtual int Fingerprint
    {
        get
        {
            var nc = tree.nameCode[nodeNr];
            if (nc == -1)
            {
                return -1;
            }
            return nc & NamePool.FpMask;
        }
    }

    /// <summary>The prefix of the node's name, or "" if it has none.</summary>
    public virtual string Prefix
    {
        get
        {
            var code = tree.nameCode[nodeNr];
            if (code < 0)
            {
                return "";
            }
            if (!NamePool.IsPrefixed(code))
            {
                return "";
            }
            return tree.prefixPool.GetPrefix(code >> 20);
        }
    }

    /// <summary>The namespace of the node's name (the null namespace for an unnamed node).</summary>
    public virtual NamespaceUri NamespaceUri
    {
        get
        {
            var code = tree.nameCode[nodeNr];
            if (code < 0)
            {
                return NamespaceUri.Null;
            }
            return tree.NamePool.GetUri(code & NamePool.FpMask);
        }
    }

    /// <summary>Whether the node's name is in a namespace.</summary>
    /// <param name="ns">The namespace.</param>
    public virtual bool HasUri(NamespaceUri ns)
    {
        var code = tree.nameCode[nodeNr];
        if (code < 0)
        {
            return false;
        }
        return NamePool.GetStructuredQName(code)!.HasUri(ns);
    }

    /// <summary>The node's name as a lexical QName (<c>prefix:local</c>), or "" for an unnamed node.</summary>
    public virtual string DisplayName
    {
        get
        {
            var code = tree.nameCode[nodeNr];
            if (code < 0)
            {
                return "";
            }
            return NamePool.IsPrefixed(code) ? Prefix + ":" + LocalPart : LocalPart;
        }
    }

    /// <summary>The local part of the node's name, or "" for an unnamed node.</summary>
    public virtual string LocalPart
    {
        get
        {
            var code = tree.nameCode[nodeNr];
            if (code < 0)
            {
                return "";
            }
            return tree.NamePool.GetLocalName(code);
        }
    }

    /// <inheritdoc/>
    public StructuredQName QName => NodeInfoDefaults.QName(this);

    /// <inheritdoc/>
    public string Uri => NodeInfoDefaults.Uri(this);

    /// <inheritdoc/>
    public abstract UnicodeString UnicodeStringValue { get; }

    /// <inheritdoc/>
    public string StringValue => ItemDefaults.StringValue(this);

    /// <inheritdoc/>
    public abstract IAtomicSequence Atomize();

    /// <summary>The ancestors, nearest first, that satisfy the predicate.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public virtual ISequenceIterator IterateAncestorAxis(INodePredicate? predicate) =>
        new AncestorIterator(this, predicate);

    /// <summary>The children that satisfy the predicate.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public virtual ISequenceIterator IterateChildAxis(INodePredicate? predicate)
    {
        if (HasChildNodes)
        {
            if (predicate is INamedXNodePredicate fpTest)
            {
                var fp = fpTest.RequiredFingerprint;
                if (fp != -1 && fpTest.NodeKind == SaxonType.Element)
                {
                    // fast path for common case
                    ISequenceIterator namedElements = new NamedElementChildIterator(tree, this, fp);
                    return fpTest.IsFingerprintSufficient ? namedElements : Navigator.Filter(namedElements, predicate);
                }
            }
            return new SiblingIterator(tree, this, predicate, true);
        }
        return EmptyIterator.Instance;
    }

    /// <summary>The descendants that satisfy the predicate.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public virtual ISequenceIterator IterateDescendantAxis(INodePredicate? predicate)
    {
        if (HasChildNodes)
        {
            if (predicate is null || Navigator.GetPotentialNodeKinds(predicate).Overlaps(UType.Text))
            {
                return new DescendantIterator(tree, this, predicate);
            }
            return new DescendantIteratorSansText(tree, this, predicate);
        }
        return EmptyIterator.Instance;
    }

    /// <summary>This node and its descendants that satisfy the predicate.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public virtual ISequenceIterator IterateDescendantOrSelfAxis(INodePredicate? predicate)
    {
        var descendants = IterateDescendantAxis(predicate);
        if (predicate is null || predicate.Test(this))
        {
            return new PrependIterator(this, descendants);
        }
        return descendants;
    }

    /// <summary>The following nodes that satisfy the predicate.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public virtual ISequenceIterator IterateFollowingAxis(INodePredicate? predicate)
    {
        var type = NodeKind;
        if (type is SaxonType.Attribute or SaxonType.Namespace)
        {
            return new FollowingIterator(tree, Parent!, predicate, true);
        }
        else if (tree.depth[nodeNr] == 0)
        {
            return EmptyIterator.Instance;
        }
        return new FollowingIterator(tree, this, predicate, false);
    }

    /// <summary>The following siblings that satisfy the predicate.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public virtual ISequenceIterator IterateFollowingSiblingAxis(INodePredicate? predicate)
    {
        var type = NodeKind;
        if (type is SaxonType.Attribute or SaxonType.Namespace || tree.depth[nodeNr] == 0)
        {
            return EmptyIterator.Instance;
        }
        return new SiblingIterator(tree, this, predicate, false);
    }

    /// <summary>The preceding nodes, nearest first, that satisfy the predicate.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public virtual ISequenceIterator IteratePrecedingAxis(INodePredicate? predicate)
    {
        var type = NodeKind;
        if (type is SaxonType.Attribute or SaxonType.Namespace)
        {
            return Parent!.IteratePrecedingAxis(predicate);
        }
        else if (tree.depth[nodeNr] == 0)
        {
            return EmptyIterator.Instance;
        }
        return new PrecedingIterator(tree, this, predicate, false);
    }

    /// <summary>The preceding siblings, nearest first, that satisfy the predicate.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public virtual ISequenceIterator IteratePrecedingSiblingAxis(INodePredicate? predicate)
    {
        var type = NodeKind;
        if (type is SaxonType.Attribute or SaxonType.Namespace || tree.depth[nodeNr] == 0)
        {
            return EmptyIterator.Instance;
        }
        return new PrecedingSiblingIterator(tree, this, predicate);
    }

    /// <inheritdoc/>
    public virtual ISequenceIterator IterateAncestorOrSelfAxis(INodePredicate? predicate) =>
        GNodeDefaults.IterateAncestorOrSelfAxis(this, predicate);

    /// <inheritdoc/>
    public virtual ISequenceIterator IterateAttributeAxis(INodePredicate? predicate) =>
        GNodeDefaults.IterateAttributeAxis(this, predicate);

    /// <inheritdoc/>
    public virtual ISequenceIterator IterateFollowingOrSelfAxis(INodePredicate? predicate) =>
        GNodeDefaults.IterateFollowingOrSelfAxis(this, predicate);

    /// <inheritdoc/>
    public virtual ISequenceIterator IterateFollowingSiblingOrSelfAxis(INodePredicate? predicate) =>
        GNodeDefaults.IterateFollowingSiblingOrSelfAxis(this, predicate);

    /// <inheritdoc/>
    public virtual ISequenceIterator IterateNamespaceAxis(INodePredicate? predicate) =>
        GNodeDefaults.IterateNamespaceAxis(this, predicate);

    /// <inheritdoc/>
    public virtual ISequenceIterator IterateParentAxis(INodePredicate? predicate) =>
        GNodeDefaults.IterateParentAxis(this, predicate);

    /// <inheritdoc/>
    public virtual ISequenceIterator IteratePrecedingOrSelfAxis(INodePredicate? predicate) =>
        GNodeDefaults.IteratePrecedingOrSelfAxis(this, predicate);

    /// <inheritdoc/>
    public virtual ISequenceIterator IteratePrecedingSiblingOrSelfAxis(INodePredicate? predicate) =>
        GNodeDefaults.IteratePrecedingSiblingOrSelfAxis(this, predicate);

    /// <inheritdoc/>
    public virtual ISequenceIterator IterateSelfAxis(INodePredicate? predicate) =>
        GNodeDefaults.IterateSelfAxis(this, predicate);

    /// <summary>The parent, or null for the root.</summary>
    public virtual TinyNodeImpl? Parent
    {
        get
        {
            if (parent is not null)
            {
                return parent;
            }
            var p = GetParentNodeNr(tree, nodeNr);
            if (p == -1)
            {
                return null;
            }
            return parent = tree.GetNode(p);
        }
    }

    IGNode? IGNode.Parent => Parent;

    /// <summary>
    /// The node number of a node's parent, or -1 if it has none, without making node objects.
    /// The node must not be an attribute or namespace.
    /// </summary>
    /// <param name="tree">The tree.</param>
    /// <param name="nodeNr">The node number.</param>
    protected internal static int GetParentNodeNr(TinyTree tree, int nodeNr)
    {
        if (tree is null)
        {
            throw new ArgumentNullException(nameof(tree));
        }
        if (tree.depth[nodeNr] == 0)
        {
            return -1;
        }
        // follow the next-sibling pointers until we reach either a next sibling pointer that
        // points backwards, or a parent-pointer pseudo-node
        var p = tree.next[nodeNr];
        while (p > nodeNr)
        {
            if (tree.nodeKind[p] == SaxonType.ParentPointer)
            {
                return tree.alpha[p];
            }
            p = tree.next[p];
        }
        return p;
    }

    /// <summary>False, unless the node is a document or element with children.</summary>
    public virtual bool HasChildNodes => false;

    /// <summary>The value of an attribute: always null except for an element.</summary>
    /// <param name="uri">The attribute's namespace.</param>
    /// <param name="local">The attribute's local name.</param>
    public virtual string? GetAttributeValue(NamespaceUri uri, string local) => null;

    /// <summary>The root of the tree (a document node, or a root element).</summary>
    public virtual INodeInfo Root => nodeNr == 0 ? this : tree.RootNode;

    /// <summary>The configuration.</summary>
    public Configuration Configuration => tree.Configuration;

    /// <summary>The name pool.</summary>
    public NamePool NamePool => tree.NamePool;

    /// <summary>The namespaces declared on the node: null except for an element.</summary>
    /// <param name="buffer">Not used.</param>
    public virtual NamespaceBinding[]? GetDeclaredNamespaces(NamespaceBinding[]? buffer) => null;

    /// <summary>The in-scope namespaces: null except for an element.</summary>
    public virtual NamespaceMap? AllNamespaces => null;

    /// <summary>
    /// Appends an ID unique to this node: "d", the document number, the node kind's letter
    /// and the node number.
    /// </summary>
    /// <param name="buffer">The buffer.</param>
    public virtual void GenerateId(StringBuilder buffer)
    {
        if (buffer is null)
        {
            throw new ArgumentNullException(nameof(buffer));
        }
        buffer.Append('d').Append(tree.DocumentNumber).Append(NodeLetter[NodeKind]).Append(nodeNr);
    }

    /// <summary>Whether this node is <paramref name="d"/> or one of its ancestors.</summary>
    /// <param name="d">The possible descendant.</param>
    public virtual bool IsAncestorOrSelf(TinyNodeImpl d)
    {
        if (d is null)
        {
            throw new ArgumentNullException(nameof(d));
        }
        // If it's a different tree, return false
        if (!ReferenceEquals(tree, d.tree))
        {
            return false;
        }
        var dn = d.nodeNr;
        // If d is an attribute, then either "this" must be the same attribute, or "this" must
        // be an ancestor-or-self of the parent of d.
        if (d is TinyAttributeImpl)
        {
            if (this is TinyAttributeImpl)
            {
                return nodeNr == dn;
            }
            dn = tree.attParent[dn];
        }
        // If this is an attribute, return false (we've already handled the case where it's
        // the same attribute)
        if (this is TinyAttributeImpl)
        {
            return false;
        }

        // From now on, we know that both "this" and "dn" are nodes in the primary array

        // If this node is later in document order, return false
        if (nodeNr > dn)
        {
            return false;
        }

        // If it's the same node, return true
        if (nodeNr == dn)
        {
            return true;
        }

        // We've dealt with the "self" case: to be an ancestor, it must be an element or
        // document node
        if (this is not TinyParentNodeImpl)
        {
            return false;
        }

        // If this node is deeper than the target node then it can't be an ancestor
        if (tree.depth[nodeNr] >= tree.depth[dn])
        {
            return false;
        }

        // The following code will exit as soon as we find an ancestor that has a
        // following-sibling: when that happens, we know it's an ancestor iff its
        // following-sibling is beyond the node we're looking for. If the ancestor has no
        // following sibling, we go up a level.

        // The algorithm depends on the following assertion: if A is before D in document
        // order, then either A is an ancestor of D, or some ancestor-or-self of A has a
        // following-sibling that is before-or-equal to D in document order.

        var n = nodeNr;
        while (true)
        {
            var nextSib = tree.next[n];
            if (nextSib < 0 || nextSib > dn)
            {
                return true;
            }
            else if (tree.depth[nextSib] == 0)
            {
                return true;
            }
            else if (nextSib < n)
            {
                n = nextSib;
                // continue
            }
            else
            {
                return false;
            }
        }
    }

    /// <summary>Whether the node has the is-id property (false, except for some elements and attributes).</summary>
    public virtual bool IsId => false;

    /// <summary>Whether the node has the is-idref property (false, except for some elements and attributes).</summary>
    public virtual bool IsIdref => false;

    /// <summary>Whether the node is a nilled element.</summary>
    public virtual bool IsNilled => tree.IsNilled(nodeNr);

    /// <summary>False: a tiny tree isn't streamed.</summary>
    public bool IsStreamed => false;

    /// <inheritdoc/>
    public abstract void Copy(IReceiver receiver, int copyOptions, ILocation location);

    /// <inheritdoc/>
    public IEnumerable<INodeInfo> Children() => NodeInfoDefaults.Children(this);

    /// <inheritdoc/>
    public IEnumerable<INodeInfo> Children(INodePredicate filter) => NodeInfoDefaults.Children(this, filter);

    /// <inheritdoc/>
    public virtual IAttributeMap Attributes() => NodeInfoDefaults.Attributes(this);

    /// <inheritdoc/>
    public string ToShortString() => NodeInfoDefaults.ToShortString(this);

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

    /// <summary>1.</summary>
    public int Length => 1;

    /// <summary>True: a node's effective boolean value is true.</summary>
    public bool EffectiveBooleanValue() => true;

    /// <inheritdoc/>
    public IGroundedValue Reduce() => this;

    /// <inheritdoc/>
    public IGroundedValue Concatenate(params IGroundedValue[] others) => GroundedValueDefaults.Concatenate(this, others);
}
