// Ported from net/sf/saxon/tree/wrapper/AbstractNodeWrapper.java (Saxon-HE 13.1).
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
using Sagain.Type.GNode;

namespace Sagain.Tree.Wrapper;

/// <summary>
/// The common part of the nodes that wrap another object model's nodes (the System.Xml DOM's,
/// LINQ to XML's). Subclasses give the names, the string value, the parent and the attribute,
/// child and sibling axes; the other axes are built from those. (Java
/// <c>AbstractNodeWrapper</c>.)
/// </summary>
/// <remarks>.NET has no default interface methods, so the defaults the Java's
/// <c>NodeInfo</c> and <c>GNode</c> supply are written out here.</remarks>
internal abstract class AbstractNodeWrapper : IVirtualNode
{
    /// <summary>The tree this node belongs to.</summary>
    private protected ITreeInfo _treeInfo = null!;

    /// <inheritdoc/>
    public virtual ITreeInfo TreeInfo => _treeInfo;

    /// <summary>The wrapped node of the other object model.</summary>
    public abstract object UnderlyingNode { get; }

    /// <inheritdoc/>
    public object RealNode => UnderlyingNode;

    /// <summary>The name pool of the configuration.</summary>
    public NamePool NamePool => Configuration.NamePool;

    /// <inheritdoc/>
    public Configuration Configuration => _treeInfo.Configuration;

    /// <inheritdoc/>
    public abstract int NodeKind { get; }

    /// <inheritdoc/>
    public IAtomicSequence Atomize() => NodeKind switch
    {
        SaxonType.Comment or SaxonType.ProcessingInstruction => new Value.StringValue(UnicodeStringValue),
        _ => Value.StringValue.MakeUntypedAtomic(UnicodeStringValue),
    };

    /// <inheritdoc/>
    public ISchemaType? SchemaType => NodeInfoDefaults.SchemaType(this);

    /// <summary>Whether the other is a wrapper of the same node.</summary>
    public override bool Equals(object? obj) =>
        obj is AbstractNodeWrapper other && UnderlyingNode.Equals(other.UnderlyingNode);

    /// <inheritdoc/>
    public override int GetHashCode() => UnderlyingNode.GetHashCode();

    /// <summary>The tree's system ID; it can't be set on a node.</summary>
    /// <exception cref="NotSupportedException">On setting, or if the tree isn't a
    /// <see cref="GenericTreeInfo"/>.</exception>
    public virtual string? SystemId
    {
        get => _treeInfo is GenericTreeInfo g ? g.SystemId : throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>
    /// The base URI: the nearest <c>xml:base</c> attribute of the element or its ancestors,
    /// or else the document's system ID. A namespace node has none.
    /// </summary>
    public virtual string? BaseUri
    {
        get
        {
            if (NodeKind == SaxonType.Namespace)
            {
                return null;
            }
            INodeInfo? n = this;
            if (NodeKind != SaxonType.Element)
            {
                n = (INodeInfo?)Parent;
            }
            // Look for an xml:base attribute
            while (n is not null)
            {
                var xmlbase = n.GetAttributeValue(NamespaceUri.Xml, "base");
                if (xmlbase is not null)
                {
                    return xmlbase;
                }
                n = (INodeInfo?)n.Parent;
            }
            // if not found, return the base URI of the document node
            return Root.SystemId;
        }
    }

    /// <summary>-1: the other object models don't keep line numbers.</summary>
    public int LineNumber => -1;

    /// <summary>-1: the other object models don't keep column numbers.</summary>
    public int ColumnNumber => -1;

    /// <inheritdoc/>
    public string? PublicId => null;

    /// <inheritdoc/>
    public ILocation SaveLocation() => this;

    /// <inheritdoc/>
    public abstract int CompareOrder(IGNode other);

    /// <inheritdoc/>
    public abstract UnicodeString UnicodeStringValue { get; }

    /// <inheritdoc/>
    public string StringValue => UnicodeStringValue.ToString();

    /// <inheritdoc/>
    public abstract string LocalPart { get; }

    /// <inheritdoc/>
    public abstract NamespaceUri NamespaceUri { get; }

    /// <inheritdoc/>
    public abstract string Prefix { get; }

    /// <summary>The lexical name: the prefix and local part, or the local part alone.</summary>
    public virtual string DisplayName
    {
        get
        {
            var prefix = Prefix;
            var local = LocalPart;
            return prefix.Length == 0 ? local : prefix + ":" + local;
        }
    }

    /// <inheritdoc/>
    public StructuredQName QName => NodeInfoDefaults.QName(this);

    /// <inheritdoc/>
    public string Uri => NodeInfoDefaults.Uri(this);

    /// <summary>The value of an attribute: null here; subclasses look it up.</summary>
    public virtual string? GetAttributeValue(NamespaceUri uri, string local) => null;

    /// <inheritdoc/>
    public abstract IGNode? Parent { get; }

    /// <summary>The attributes, filtered by a predicate.</summary>
    protected abstract ISequenceIterator IterateAttributes(INodePredicate? nodeTest);

    /// <summary>The children, filtered by a predicate.</summary>
    protected abstract ISequenceIterator IterateChildren(INodePredicate? nodeTest);

    /// <summary>The siblings after or before this node, filtered by a predicate.</summary>
    protected abstract ISequenceIterator IterateSiblings(INodePredicate? nodeTest, bool forwards);

    /// <summary>The descendants, and the node itself if asked, filtered by a predicate.</summary>
    protected virtual ISequenceIterator IterateDescendants(INodePredicate? predicate, bool includeSelf)
    {
        ISequenceIterator iter = new Navigator.DescendantIterator(this, includeSelf, true);
        if (predicate is not null && !ReferenceEquals(predicate, AnyGNode.Instance))
        {
            iter = Navigator.Filter(iter, predicate);
        }
        return iter;
    }

    /// <inheritdoc/>
    public ISequenceIterator IterateAttributeAxis(INodePredicate? predicate) => IterateAttributes(predicate);

    /// <inheritdoc/>
    public ISequenceIterator IterateChildAxis(INodePredicate? predicate) => IterateChildren(predicate);

    /// <inheritdoc/>
    public ISequenceIterator IterateFollowingSiblingAxis(INodePredicate? predicate) => NodeKind switch
    {
        SaxonType.Document or SaxonType.Attribute or SaxonType.Namespace => EmptyIterator.Instance,
        _ => IterateSiblings(predicate, true),
    };

    /// <inheritdoc/>
    public ISequenceIterator IteratePrecedingSiblingAxis(INodePredicate? predicate) => NodeKind switch
    {
        SaxonType.Document or SaxonType.Attribute or SaxonType.Namespace => EmptyIterator.Instance,
        _ => IterateSiblings(predicate, false),
    };

    /// <inheritdoc/>
    public ISequenceIterator IterateDescendantAxis(INodePredicate? predicate) =>
        NodeKind is SaxonType.Document or SaxonType.Element ? IterateDescendants(predicate, false) : EmptyIterator.Instance;

    /// <inheritdoc/>
    public ISequenceIterator IterateDescendantOrSelfAxis(INodePredicate? predicate) =>
        NodeKind is SaxonType.Document or SaxonType.Element ? IterateDescendants(predicate, true) : EmptyIterator.Instance;

    /// <inheritdoc/>
    public ISequenceIterator IterateFollowingSiblingOrSelfAxis(INodePredicate? predicate) => GNodeDefaults.IterateFollowingSiblingOrSelfAxis(this, predicate);

    /// <inheritdoc/>
    public ISequenceIterator IteratePrecedingSiblingOrSelfAxis(INodePredicate? predicate) => GNodeDefaults.IteratePrecedingSiblingOrSelfAxis(this, predicate);

    /// <inheritdoc/>
    public ISequenceIterator IterateAncestorAxis(INodePredicate? predicate) => GNodeDefaults.IterateAncestorAxis(this, predicate);

    /// <inheritdoc/>
    public ISequenceIterator IterateAncestorOrSelfAxis(INodePredicate? predicate) => GNodeDefaults.IterateAncestorOrSelfAxis(this, predicate);

    /// <inheritdoc/>
    public ISequenceIterator IterateFollowingAxis(INodePredicate? predicate) => GNodeDefaults.IterateFollowingAxis(this, predicate);

    /// <inheritdoc/>
    public ISequenceIterator IterateFollowingOrSelfAxis(INodePredicate? predicate) => GNodeDefaults.IterateFollowingOrSelfAxis(this, predicate);

    /// <inheritdoc/>
    public ISequenceIterator IterateNamespaceAxis(INodePredicate? predicate) => GNodeDefaults.IterateNamespaceAxis(this, predicate);

    /// <inheritdoc/>
    public ISequenceIterator IterateParentAxis(INodePredicate? predicate) => GNodeDefaults.IterateParentAxis(this, predicate);

    /// <inheritdoc/>
    public ISequenceIterator IteratePrecedingAxis(INodePredicate? predicate) => GNodeDefaults.IteratePrecedingAxis(this, predicate);

    /// <inheritdoc/>
    public ISequenceIterator IteratePrecedingOrSelfAxis(INodePredicate? predicate) => GNodeDefaults.IteratePrecedingOrSelfAxis(this, predicate);

    /// <inheritdoc/>
    public ISequenceIterator IterateSelfAxis(INodePredicate? predicate) => GNodeDefaults.IterateSelfAxis(this, predicate);

    /// <summary>The namespaces declared on the element: none here; subclasses read them.</summary>
    public virtual NamespaceBinding[]? GetDeclaredNamespaces(NamespaceBinding[]? buffer) => [];

    /// <summary>The namespaces in scope on an element; subclasses that have elements give them.</summary>
    /// <exception cref="InvalidOperationException">An element, in a subclass that doesn't
    /// give them.</exception>
    public virtual NamespaceMap? AllNamespaces =>
        NodeKind == SaxonType.Element
            ? throw new InvalidOperationException("AllNamespaces not implemented for " + GetType())
            : null;

    /// <summary>The root: the ancestor with no parent.</summary>
    public virtual INodeInfo Root
    {
        get
        {
            INodeInfo p = this;
            while (true)
            {
                if (p.Parent is not INodeInfo q)
                {
                    return p;
                }
                p = q;
            }
        }
    }

    /// <summary>Whether a document or element has children.</summary>
    public virtual bool HasChildNodes => NodeKind switch
    {
        SaxonType.Document or SaxonType.Element => IterateChildAxis(AnyGNode.Instance).Next() is not null,
        _ => false,
    };

    /// <summary>Not supported: wrapped nodes have no fingerprints.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public virtual int Fingerprint => throw new NotSupportedException();

    /// <summary>False: wrapped nodes have no fingerprints.</summary>
    public virtual bool HasFingerprint => false;

    /// <inheritdoc/>
    public abstract void GenerateId(StringBuilder buffer);

    /// <inheritdoc/>
    public virtual bool IsId => false;

    /// <inheritdoc/>
    public bool IsIdref => false;

    /// <inheritdoc/>
    public bool IsNilled => false;

    /// <inheritdoc/>
    public bool IsStreamed => false;

    /// <inheritdoc/>
    public void Copy(IReceiver receiver, int copyOptions, ILocation location) =>
        NodeInfoDefaults.Copy(this, receiver, copyOptions, location);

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
