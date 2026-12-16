// Ported from net/sf/saxon/tree/linked/NodeImpl.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Runtime.CompilerServices;
using System.Text;
using Sagain.Api;
using Sagain.Event;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Str;
using Sagain.Tree.Iter;
using Sagain.Tree.Util;
using Sagain.Tree.Wrapper;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Tree.Linked;

/// <summary>
/// A node of the linked tree: a tree of node objects that point to their parents and children,
/// which can be changed in place, and which the stylesheet compiler builds stylesheets into.
/// Each node is a single object, so nodes are compared by reference (except attributes).
/// (Java <c>NodeImpl</c>.)
/// </summary>
internal abstract class NodeImpl : IMutableNodeInfo, ISteppingNode, ISiblingCountingNode
{
    /// <summary>
    /// The letter for each node kind that starts the node's part of a generated ID
    /// (Java <c>NODE_LETTER</c>).
    /// </summary>
    public static IReadOnlyList<char> NodeLetter { get; } =
        ['x', 'e', 'a', 't', 'x', 'x', 'x', 'p', 'c', 'r', 'x', 'x', 'x', 'n'];

    private ParentNodeImpl? _parent;
    private int _index; // -1 when the node is deleted

    /// <summary>This node.</summary>
    public IItem Head() => this;

    /// <summary><see cref="Om.Genre.XNode"/>.</summary>
    public Genre Genre => Genre.XNode;

    /// <summary>Null: the item has no label. (Java <c>Item.getLabel()</c>'s default.)</summary>
    public Ma.Map.MapItem? Label => null;

    /// <summary>The tree: its document node.</summary>
    public ITreeInfo TreeInfo => PhysicalRoot!;

    /// <inheritdoc/>
    public abstract int NodeKind { get; }

    /// <summary>The type annotation: xs:untyped, except for elements and attributes that say otherwise.</summary>
    public virtual ISchemaType? SchemaType => Untyped.Instance;

    /// <summary>The column number: the parent's, unless the node keeps its own.</summary>
    public virtual int ColumnNumber => _parent is null ? -1 : _parent.ColumnNumber;

    /// <summary>The line number: the parent's, unless the node keeps its own.</summary>
    public virtual int LineNumber => _parent!.LineNumber;

    /// <summary>Null: the public identifier isn't kept.</summary>
    public string? PublicId => null;

    /// <summary>This node: a node's location doesn't change.</summary>
    public ILocation SaveLocation() => this;

    /// <summary>
    /// The node's position among its parent's children (or, for an attribute, among the
    /// element's attributes); -1 once it is deleted.
    /// </summary>
    public int SiblingPosition => _index;

    /// <summary>Sets the node's position among its siblings.</summary>
    /// <param name="index">The position.</param>
    protected internal void SetSiblingPosition(int index) => _index = index;

    /// <summary>The typed value: the string value as xs:untypedAtomic, unless the node has a schema type.</summary>
    public virtual IAtomicSequence Atomize()
    {
        var stype = SchemaType;
        if (ReferenceEquals(stype, Untyped.Instance) || ReferenceEquals(stype, BuiltInAtomicType.UntypedAtomic))
        {
            return Value.StringValue.MakeUntypedAtomic(UnicodeStringValue);
        }
        return stype!.Atomize(this);
    }

    /// <summary>
    /// The system identifier of the entity the node is in: the parent's, unless the node keeps
    /// its own. Setting it sets the parent's.
    /// </summary>
    public virtual string? SystemId
    {
        get => _parent!.SystemId;
        set
        {
            var p = Parent;
            if (p is not null)
            {
                p.SystemId = value;
            }
        }
    }

    /// <summary>The node's name, or null for an unnamed node.</summary>
    public virtual INodeName? NodeName => null;

    /// <summary>True: every named node's name has a fingerprint in the name pool.</summary>
    public bool HasFingerprint => true;

    /// <summary>The fingerprint of the node's name, or -1 for an unnamed node.</summary>
    public virtual int Fingerprint
    {
        get
        {
            var name = NodeName;
            return name is null ? -1 : name.ObtainFingerprint(Configuration.NamePool);
        }
    }

    /// <summary>The attributes: none, except for an element.</summary>
    public virtual IAttributeMap Attributes() => EmptyAttributeMap.Instance;

    /// <summary>
    /// Appends an ID unique to this node: the parent's ID, the node kind's letter and the
    /// node's position among its siblings.
    /// </summary>
    /// <param name="buffer">The buffer.</param>
    public virtual void GenerateId(StringBuilder buffer)
    {
        if (buffer is null)
        {
            throw new ArgumentNullException(nameof(buffer));
        }
        var seq = SequenceNumber;
        if (seq == -1L)
        {
            PhysicalRoot!.GenerateId(buffer);
            buffer.Append(NodeLetter[NodeKind]);
            buffer.Append(seq).Append('h').Append(RuntimeHelpers.GetHashCode(this));
        }
        else
        {
            _parent!.GenerateId(buffer);
            buffer.Append(NodeLetter[NodeKind]);
            buffer.Append(_index);
        }
    }

    /// <summary>The base URI: the parent's, unless the node works out its own.</summary>
    public virtual string? BaseUri => _parent!.BaseUri;

    /// <summary>
    /// The node's position in document order, for comparing: parent nodes number themselves
    /// in the top 32 bits, other nodes count on from the parent node before them. -1 if the
    /// node has none (it was added after the tree was built).
    /// </summary>
    protected internal virtual long SequenceNumber
    {
        get
        {
            var prev = this;
            for (var i = 0; ; i++)
            {
                if (prev is ParentNodeImpl)
                {
                    var prevseq = prev.SequenceNumber;
                    return prevseq == -1L ? prevseq : prevseq + 0x10000 + i;
                }
                prev = prev!.PreviousInDocument;
            }
        }
    }

    /// <summary>-1, 0 or +1 as this node comes before, is, or comes after another node of the same document.</summary>
    /// <param name="other">The other node.</param>
    public int CompareOrder(IGNode other)
    {
        if (other is NamespaceNode)
        {
            return 0 - other.CompareOrder(this);
        }
        var otherNode = (NodeImpl)other;
        // are they comparable using sequence numbers?
        var a = SequenceNumber;
        var b = otherNode.SequenceNumber;
        if (a == -1L || b == -1L)
        {
            // Nodes added by XQuery Update do not have sequence numbers
            return Navigator.CompareOrder(this, otherNode);
        }
        return a.CompareTo(b);
    }

    /// <summary>The configuration.</summary>
    public virtual Configuration Configuration => PhysicalRoot!.Configuration;

    /// <summary>The name pool.</summary>
    public virtual NamePool NamePool => PhysicalRoot!.NamePool;

    /// <summary>The prefix of the node's name, or "" if it has none.</summary>
    public string Prefix => NodeName?.Prefix ?? "";

    /// <summary>The namespace of the node's name (the null namespace for an unnamed node).</summary>
    public NamespaceUri NamespaceUri => NodeName?.NamespaceUri ?? NamespaceUri.Null;

    /// <summary>The node's name as a lexical QName, or "" for an unnamed node.</summary>
    public string DisplayName => NodeName?.DisplayName ?? "";

    /// <summary>The local part of the node's name, or "" for an unnamed node.</summary>
    public string LocalPart => NodeName?.LocalPart ?? "";

    /// <inheritdoc/>
    public StructuredQName QName => NodeInfoDefaults.QName(this);

    /// <inheritdoc/>
    public string Uri => NodeInfoDefaults.Uri(this);

    /// <inheritdoc/>
    public abstract UnicodeString UnicodeStringValue { get; }

    /// <summary>The string value.</summary>
    public virtual string StringValue => ItemDefaults.StringValue(this);

    /// <summary>
    /// The parent, or null for the root (an element whose parent is the hidden document of a
    /// tree with no document node has none).
    /// </summary>
    public NodeImpl? Parent =>
        _parent is DocumentImpl doc && doc.IsImaginary ? null : _parent;

    IGNode? IGNode.Parent => Parent;

    ISteppingNode? ISteppingNode.Parent => Parent;

    /// <summary>The parent, including a hidden document node (Java <c>getRawParent</c>).</summary>
    protected internal ParentNodeImpl? RawParent
    {
        get => _parent;
        set => _parent = value;
    }

    /// <summary>The previous sibling, or null if there is none.</summary>
    public virtual NodeImpl? PreviousSibling => _parent?.GetNthChild(_index - 1);

    ISteppingNode? ISteppingNode.PreviousSibling => PreviousSibling;

    /// <summary>The next sibling, or null if there is none.</summary>
    public virtual NodeImpl? NextSibling => _parent?.GetNthChild(_index + 1);

    ISteppingNode? ISteppingNode.NextSibling => NextSibling;

    /// <summary>The first child, or null if there is none.</summary>
    public virtual NodeImpl? FirstChild => null;

    ISteppingNode? ISteppingNode.FirstChild => FirstChild;

    /// <summary>The last child, or null if there is none.</summary>
    public virtual NodeImpl? LastChild => null;

    /// <summary>The ancestors, nearest first, that satisfy the predicate.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public ISequenceIterator IterateAncestorAxis(INodePredicate? predicate) =>
        new AncestorEnumeration(this, predicate, false);

    /// <summary>This node and its ancestors, nearest first, that satisfy the predicate.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public ISequenceIterator IterateAncestorOrSelfAxis(INodePredicate? predicate) =>
        new AncestorEnumeration(this, predicate, true);

    /// <summary>The children that satisfy the predicate: none, except for a document or element.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public virtual ISequenceIterator IterateChildAxis(INodePredicate? predicate) => EmptyIterator.Instance;

    /// <summary>The descendants that satisfy the predicate.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public virtual ISequenceIterator IterateDescendantAxis(INodePredicate? predicate) =>
        HasChildNodes ? new SteppingNavigator.DescendantAxisIterator(this, false, predicate) : EmptyIterator.Instance;

    /// <summary>This node and its descendants that satisfy the predicate.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public ISequenceIterator IterateDescendantOrSelfAxis(INodePredicate? predicate) =>
        new SteppingNavigator.DescendantAxisIterator(this, true, predicate);

    /// <summary>The following nodes that satisfy the predicate.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public ISequenceIterator IterateFollowingAxis(INodePredicate? predicate) => new FollowingEnumeration(this, predicate);

    /// <summary>The following siblings that satisfy the predicate.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public ISequenceIterator IterateFollowingSiblingAxis(INodePredicate? predicate) =>
        new FollowingSiblingEnumeration(this, predicate);

    /// <summary>The preceding nodes, nearest first, that satisfy the predicate.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public ISequenceIterator IteratePrecedingAxis(INodePredicate? predicate) => new PrecedingEnumeration(this, predicate);

    /// <summary>The preceding siblings, nearest first, that satisfy the predicate.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public ISequenceIterator IteratePrecedingSiblingAxis(INodePredicate? predicate) =>
        new PrecedingSiblingEnumeration(this, predicate);

    /// <summary>The attributes that satisfy the predicate: none, except for an element.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public virtual ISequenceIterator IterateAttributeAxis(INodePredicate? predicate) =>
        GNodeDefaults.IterateAttributeAxis(this, predicate);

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
    public ISequenceIterator IterateSelfAxis(INodePredicate? predicate) =>
        GNodeDefaults.IterateSelfAxis(this, predicate);

    /// <summary>The value of an attribute: always null except for an element.</summary>
    /// <param name="uri">The attribute's namespace.</param>
    /// <param name="local">The attribute's local name.</param>
    public virtual string? GetAttributeValue(NamespaceUri uri, string local) => null;

    /// <summary>The root of the tree: the document node, or the top element of a tree with none.</summary>
    public virtual INodeInfo Root
    {
        get
        {
            var parent = Parent;
            return parent is null ? this : parent.Root;
        }
    }

    /// <summary>The document node at the top of the tree, even a hidden one; null if there is none.</summary>
    public virtual DocumentImpl? PhysicalRoot
    {
        get
        {
            var up = _parent;
            while (up is not null and not DocumentImpl)
            {
                up = up.RawParent;
            }
            return (DocumentImpl?)up;
        }
    }

    /// <summary>
    /// The next node in document order, staying within the subtree rooted at
    /// <paramref name="anchor"/>; null at its end.
    /// </summary>
    /// <param name="anchor">The root of the subtree, or null for the whole tree.</param>
    public virtual NodeImpl? GetNextInDocument(NodeImpl? anchor)
    {
        // find the first child node if there is one; otherwise the next sibling node if there
        // is one; otherwise the next sibling of the parent, grandparent, etc, up to the anchor
        // element. If this yields no result, return null.
        var next = FirstChild;
        if (next is not null)
        {
            return next;
        }
        if (ReferenceEquals(this, anchor))
        {
            return null;
        }
        next = NextSibling;
        if (next is not null)
        {
            return next;
        }
        var parent = this;
        while (true)
        {
            parent = parent.Parent;
            if (parent is null)
            {
                return null;
            }
            if (ReferenceEquals(parent, anchor))
            {
                return null;
            }
            next = parent.NextSibling;
            if (next is not null)
            {
                return next;
            }
        }
    }

    /// <summary>
    /// The next element in document order, within the subtree rooted at
    /// <paramref name="anchor"/>, with the given name.
    /// </summary>
    /// <param name="anchor">The root of the subtree, or null for the whole tree.</param>
    /// <param name="uri">The namespace the element must be in, or null for any.</param>
    /// <param name="local">The local name the element must have, or null for any.</param>
    public NodeImpl? GetSuccessorElement(ISteppingNode? anchor, NamespaceUri? uri, string? local)
    {
        var a = (NodeImpl?)anchor;
        var next = GetNextInDocument(a);
        while (next is not null && !(next.NodeKind == SaxonType.Element
                                     && (uri is null || next.NodeName!.HasUri(uri))
                                     && (local is null || local == next.LocalPart)))
        {
            next = next.GetNextInDocument(a);
        }
        return next;
    }

    ISteppingNode? ISteppingNode.GetSuccessorElement(ISteppingNode? anchor, NamespaceUri? uri, string? local) =>
        GetSuccessorElement(anchor, uri, local);

    /// <summary>The previous node in document order (an ancestor counts as before its descendants), or null.</summary>
    public virtual NodeImpl? PreviousInDocument
    {
        get
        {
            // finds the last child of the previous sibling if there is one; otherwise the
            // previous sibling element if there is one; otherwise the parent, up to the anchor
            // element. If this reaches the document root, return null.
            var prev = PreviousSibling;
            if (prev is not null)
            {
                return prev.LastDescendantOrSelf;
            }
            return Parent;
        }
    }

    private NodeImpl LastDescendantOrSelf
    {
        get
        {
            var last = LastChild;
            return last is null ? this : last.LastDescendantOrSelf;
        }
    }

    /// <summary>The namespaces declared on the node: null except for an element.</summary>
    /// <param name="buffer">Not used.</param>
    public virtual NamespaceBinding[]? GetDeclaredNamespaces(NamespaceBinding[]? buffer) => null;

    /// <summary>The in-scope namespaces: null except for an element.</summary>
    public virtual NamespaceMap? AllNamespaces => null;

    /// <summary>Whether the node has children.</summary>
    public virtual bool HasChildNodes => FirstChild is not null;

    /// <summary>Does nothing, except for elements and attributes.</summary>
    /// <param name="type">The type.</param>
    public virtual void SetTypeAnnotation(ISchemaType type)
    {
    }

    /// <summary>
    /// Deletes the node: it is taken from its parent, and given a hidden document of its own
    /// as its parent, so that it is still in a tree.
    /// </summary>
    public virtual void Delete()
    {
        // Overridden for attribute nodes
        if (_parent is not null)
        {
            _parent.RemoveChild(this);
            var newRoot = new DocumentImpl();
            newRoot.SetConfiguration(Configuration);
            newRoot.IsImaginary = true;
            _parent = newRoot;
        }
        _index = -1;
    }

    /// <summary>Whether the node, or one of its ancestors, has been deleted.</summary>
    public virtual bool IsDeleted => _index == -1 || (_parent is not null && _parent.IsDeleted);

    /// <summary>Throws: only an element has attributes.</summary>
    /// <param name="attributes">The attributes.</param>
    /// <exception cref="NotSupportedException">Always, except for an element.</exception>
    public virtual void SetAttributes(IAttributeMap attributes) =>
        throw new NotSupportedException("setAttributes() applies only to element nodes");

    /// <summary>Does nothing, except for an element.</summary>
    /// <param name="attribute">The attribute.</param>
    public virtual void RemoveAttribute(INodeInfo attribute)
    {
    }

    /// <summary>Does nothing, except for an element.</summary>
    /// <param name="name">The attribute's name.</param>
    /// <param name="attType">Its type annotation.</param>
    /// <param name="value">Its string value.</param>
    /// <param name="properties">Receiver options.</param>
    /// <param name="inheritNamespaces">Whether a namespace added for its name is inherited.</param>
    public virtual void AddAttribute(INodeName name, ISimpleType attType, string value, int properties, bool inheritNamespaces)
    {
    }

    /// <summary>Does nothing, except for an element.</summary>
    /// <param name="prefix">The prefix.</param>
    public virtual void RemoveNamespace(string prefix)
    {
    }

    /// <summary>Does nothing, except for an element.</summary>
    /// <param name="prefix">The prefix.</param>
    /// <param name="uri">The namespace.</param>
    public virtual void AddNamespace(string prefix, NamespaceUri uri)
    {
    }

    /// <summary>Does nothing, except for named nodes.</summary>
    /// <param name="newName">The new name.</param>
    /// <param name="inherit">Whether a namespace added for the name is inherited.</param>
    public virtual void Rename(INodeName newName, bool inherit)
    {
    }

    /// <summary>Does nothing, except for an element.</summary>
    /// <param name="binding">The binding.</param>
    /// <param name="inherit">Whether the children inherit it.</param>
    public virtual void AddNamespace(NamespaceBinding binding, bool inherit)
    {
    }

    /// <inheritdoc/>
    public abstract void ReplaceStringValue(UnicodeString stringValue);

    /// <summary>Replaces this node with other nodes.</summary>
    /// <param name="replacement">The new nodes.</param>
    /// <param name="inherit">Whether inserted elements inherit the parent's namespaces.</param>
    /// <exception cref="InvalidOperationException">The node is deleted, or has no parent.</exception>
    public virtual void Replace(INodeInfo[] replacement, bool inherit)
    {
        if (IsDeleted)
        {
            throw new InvalidOperationException("Cannot replace a deleted node");
        }
        if (Parent is null)
        {
            throw new InvalidOperationException("Cannot replace a parentless node");
        }
        _parent!.ReplaceChildrenAt(replacement, _index, inherit);
        _parent = null;
        _index = -1; // mark the node as deleted
    }

    /// <summary>Does nothing, except for a document or element.</summary>
    /// <param name="source">The nodes to insert.</param>
    /// <param name="atStart">True to insert them first, false last.</param>
    /// <param name="inherit">Whether inserted elements inherit namespaces.</param>
    public virtual void InsertChildren(INodeInfo[] source, bool atStart, bool inherit)
    {
    }

    /// <summary>Inserts nodes as siblings of this node.</summary>
    /// <param name="source">The nodes to insert.</param>
    /// <param name="before">True to insert them before this node, false after.</param>
    /// <param name="inherit">Whether inserted elements inherit the parent's namespaces.</param>
    /// <exception cref="InvalidOperationException">The node has no parent.</exception>
    public virtual void InsertSiblings(INodeInfo[] source, bool before, bool inherit)
    {
        if (_parent is null)
        {
            throw new InvalidOperationException("Cannot add siblings if there is no parent");
        }
        _parent.InsertChildrenAt(source, before ? _index : _index + 1, inherit);
    }

    /// <summary>Does nothing, except for elements and attributes.</summary>
    public virtual void RemoveTypeAnnotation()
    {
    }

    /// <summary>A builder for making nodes to insert into this tree.</summary>
    public virtual Builder NewBuilder() => PhysicalRoot!.NewBuilder();

    /// <summary>True: a node's effective boolean value is true.</summary>
    public bool EffectiveBooleanValue() => true;

    /// <summary>False, except for some elements and attributes.</summary>
    public virtual bool IsId => false;

    /// <summary>False, except for some elements and attributes.</summary>
    public virtual bool IsIdref => false;

    /// <summary>False, except for a nilled element.</summary>
    public virtual bool IsNilled => false;

    /// <summary>False: a linked tree isn't streamed.</summary>
    public bool IsStreamed => false;

    /// <inheritdoc/>
    public abstract void Copy(IReceiver receiver, int copyOptions, ILocation location);

    /// <summary>The children.</summary>
    public virtual IEnumerable<INodeInfo> Children() => NodeInfoDefaults.Children(this);

    /// <summary>The children that satisfy a predicate.</summary>
    /// <param name="filter">The predicate.</param>
    public virtual IEnumerable<INodeInfo> Children(INodePredicate filter) => NodeInfoDefaults.Children(this, filter);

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

    /// <inheritdoc/>
    public IGroundedValue Reduce() => this;

    /// <inheritdoc/>
    public IGroundedValue Concatenate(params IGroundedValue[] others) => GroundedValueDefaults.Concatenate(this, others);
}
