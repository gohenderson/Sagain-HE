// Ported from net/sf/saxon/tree/util/Orphan.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;
using Sagain.Api;
using Sagain.Event;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Str;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Tree.Util;

/// <summary>
/// A node with no parent and no children: a text, comment, processing instruction, attribute
/// or namespace node made on its own (for example by <c>deep-equal()</c> when it merges
/// adjacent text nodes). (Java <c>Orphan</c>.)
/// </summary>
/// <remarks>
/// Of the <see cref="IMutableNodeInfo"/> operations, only those that change the node itself do
/// anything (<see cref="ReplaceStringValue"/>, <see cref="Rename"/>, <see cref="Delete"/>,
/// <see cref="RemoveTypeAnnotation"/>, <see cref="SetTypeAnnotation"/>); the rest do nothing
/// or throw, as an orphan has no parent, children or attributes.
/// </remarks>
internal sealed class Orphan : IMutableNodeInfo
{
    private short _kind;
    private INodeName? _nodeName;
    private UnicodeString _stringValue = EmptyUnicodeString.Instance;
    private ISchemaType? _typeAnnotation;
    private int _options = ReceiverOption.None;
    private readonly GenericTreeInfo _treeInfo;

    /// <summary>A new orphan node; set its kind, name and value next.</summary>
    /// <param name="config">The configuration.</param>
    public Orphan(Configuration config)
    {
        _treeInfo = new GenericTreeInfo(config ?? throw new ArgumentNullException(nameof(config)));
        _treeInfo.RootNode = this;
    }

    /// <inheritdoc/>
    public ITreeInfo TreeInfo => _treeInfo;

    /// <summary>The system identifier, held by the tree.</summary>
    public string? SystemId
    {
        get => _treeInfo.SystemId;
        set => _treeInfo.SystemId = value;
    }

    /// <inheritdoc/>
    public string? PublicId => _treeInfo.PublicId;

    /// <summary>The node kind (a <see cref="SaxonType"/> constant): set it after making the node.</summary>
    public int NodeKind => _kind;

    /// <summary>Sets the node kind.</summary>
    /// <param name="kind">A <see cref="SaxonType"/> node kind.</param>
    public void SetNodeKind(short kind) => _kind = kind;

    /// <summary>Sets the node's name (null for none).</summary>
    /// <param name="nodeName">The name.</param>
    public void SetNodeName(INodeName? nodeName) => _nodeName = nodeName;

    /// <summary>Sets the node's string value.</summary>
    /// <param name="stringValue">The value.</param>
    public void SetStringValue(UnicodeString stringValue) =>
        _stringValue = stringValue ?? throw new ArgumentNullException(nameof(stringValue));

    /// <summary>Sets the node's type annotation.</summary>
    /// <param name="type">The type.</param>
    public void SetTypeAnnotation(ISchemaType? type) => _typeAnnotation = type;

    /// <summary>Sets whether the node is an ID.</summary>
    /// <param name="id">Whether it is.</param>
    public void SetIsId(bool id) => SetOption(ReceiverOption.IsId, id);

    /// <summary>Sets whether the node is an IDREF.</summary>
    /// <param name="idref">Whether it is.</param>
    public void SetIsIdref(bool idref) => SetOption(ReceiverOption.IsIdref, idref);

    /// <summary>Sets whether output escaping is disabled (for a text node).</summary>
    /// <param name="doe">Whether it is.</param>
    public void SetDisableOutputEscaping(bool doe) => SetOption(ReceiverOption.DisableEscaping, doe);

    private void SetOption(int option, bool on)
    {
        if (on)
        {
            _options |= option;
        }
        else
        {
            _options &= ~option;
        }
    }

    private bool IsOption(int option) => (_options & option) == option;

    /// <summary>Throws: an orphan has no fingerprint.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public int Fingerprint => throw new NotSupportedException();

    /// <summary>False.</summary>
    public bool HasFingerprint => false;

    /// <summary>The typed value: a string for comments, processing instructions and namespaces, untyped atomic for text and untyped nodes, otherwise as the type annotation says.</summary>
    public IAtomicSequence Atomize()
    {
        switch (NodeKind)
        {
            case SaxonType.Comment:
            case SaxonType.ProcessingInstruction:
            case SaxonType.Namespace:
                return new Value.StringValue(_stringValue);
            case SaxonType.Text:
            case SaxonType.Document:
                return Value.StringValue.MakeUntypedAtomic(UnicodeStringValue);
            default:
                if (_typeAnnotation is null || ReferenceEquals(_typeAnnotation, Untyped.Instance) ||
                    ReferenceEquals(_typeAnnotation, BuiltInAtomicType.UntypedAtomic))
                {
                    return Value.StringValue.MakeUntypedAtomic(UnicodeStringValue);
                }
                return _typeAnnotation.Atomize(this);
        }
    }

    /// <summary>The type annotation: if none was set, xs:untyped for an element and xs:untypedAtomic for an attribute.</summary>
    public ISchemaType? SchemaType
    {
        get
        {
            if (_typeAnnotation is null)
            {
                if (_kind == SaxonType.Element)
                {
                    return Untyped.Instance;
                }
                if (_kind == SaxonType.Attribute)
                {
                    return BuiltInAtomicType.UntypedAtomic;
                }
            }
            return _typeAnnotation;
        }
    }

    /// <summary>An orphan is equal only to itself.</summary>
    /// <param name="obj">The other object.</param>
    public override bool Equals(object? obj) => ReferenceEquals(this, obj);

    /// <summary>The object's identity hash code.</summary>
    public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);

    /// <summary>The system identifier for a processing instruction; otherwise null.</summary>
    public string? BaseUri => _kind == SaxonType.ProcessingInstruction ? SystemId : null;

    /// <inheritdoc/>
    public int LineNumber => -1;

    /// <inheritdoc/>
    public int ColumnNumber => -1;

    /// <summary>This node.</summary>
    public ILocation SaveLocation() => this;

    /// <summary>0 for the same node; otherwise an arbitrary but consistent order, by hash code (as in the Java).</summary>
    /// <param name="other">The other node.</param>
    public int CompareOrder(IGNode other)
    {
        if (Equals(other))
        {
            return 0;
        }
        return GetHashCode() < (other ?? throw new ArgumentNullException(nameof(other))).GetHashCode() ? -1 : +1;
    }

    /// <inheritdoc/>
    public UnicodeString UnicodeStringValue => _stringValue;

    /// <inheritdoc/>
    public string StringValue => _stringValue.ToString();

    /// <summary>The local part of the name, or "" if it has none.</summary>
    public string LocalPart => _nodeName is null ? "" : _nodeName.LocalPart;

    /// <summary>The namespace of the name, or <see cref="NamespaceUri.Null"/> if it has none.</summary>
    public NamespaceUri NamespaceUri => _nodeName is null ? NamespaceUri.Null : _nodeName.NamespaceUri;

    /// <inheritdoc/>
    public string Uri => NodeInfoDefaults.Uri(this);

    /// <summary>The prefix of the name, or "" if it has none.</summary>
    public string Prefix => _nodeName is null ? "" : _nodeName.Prefix;

    /// <summary>The display name, or "" if it has none.</summary>
    public string DisplayName => _nodeName is null ? "" : _nodeName.DisplayName;

    /// <inheritdoc/>
    public StructuredQName QName => NodeInfoDefaults.QName(this);

    /// <inheritdoc/>
    public Configuration Configuration => _treeInfo.Configuration;

    /// <summary>Null: an orphan has no parent.</summary>
    public IGNode? Parent => null;

    /// <summary>None.</summary>
    /// <param name="predicate">Ignored.</param>
    public ISequenceIterator IterateChildAxis(INodePredicate? predicate) => EmptyIterator.Instance;

    /// <summary>None.</summary>
    /// <param name="predicate">Ignored.</param>
    public ISequenceIterator IterateFollowingSiblingAxis(INodePredicate? predicate) => EmptyIterator.Instance;

    /// <summary>None.</summary>
    /// <param name="predicate">Ignored.</param>
    public ISequenceIterator IteratePrecedingSiblingAxis(INodePredicate? predicate) => EmptyIterator.Instance;

    /// <inheritdoc/>
    public ISequenceIterator IterateDescendantAxis(INodePredicate? predicate) => GNodeDefaults.IterateDescendantAxis(this, predicate);

    /// <inheritdoc/>
    public ISequenceIterator IterateDescendantOrSelfAxis(INodePredicate? predicate) => GNodeDefaults.IterateDescendantOrSelfAxis(this, predicate);

    /// <inheritdoc/>
    public ISequenceIterator IterateFollowingSiblingOrSelfAxis(INodePredicate? predicate) => GNodeDefaults.IterateFollowingSiblingOrSelfAxis(this, predicate);

    /// <inheritdoc/>
    public ISequenceIterator IteratePrecedingSiblingOrSelfAxis(INodePredicate? predicate) => GNodeDefaults.IteratePrecedingSiblingOrSelfAxis(this, predicate);

    /// <inheritdoc/>
    public ISequenceIterator IterateAncestorAxis(INodePredicate? predicate) => GNodeDefaults.IterateAncestorAxis(this, predicate);

    /// <inheritdoc/>
    public ISequenceIterator IterateAncestorOrSelfAxis(INodePredicate? predicate) => GNodeDefaults.IterateAncestorOrSelfAxis(this, predicate);

    /// <inheritdoc/>
    public ISequenceIterator IterateAttributeAxis(INodePredicate? predicate) => GNodeDefaults.IterateAttributeAxis(this, predicate);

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

    /// <summary>Null: an orphan has no attributes.</summary>
    /// <param name="uri">Ignored.</param>
    /// <param name="local">Ignored.</param>
    public string? GetAttributeValue(NamespaceUri uri, string local) => null;

    /// <summary>This node.</summary>
    public INodeInfo Root => this;

    /// <summary>False.</summary>
    public bool HasChildNodes => false;

    /// <summary>"Q" followed by the hash code.</summary>
    /// <param name="buffer">Where to append it.</param>
    public void GenerateId(StringBuilder buffer)
    {
        if (buffer is null)
        {
            throw new ArgumentNullException(nameof(buffer));
        }
        buffer.Append('Q');
        buffer.Append(GetHashCode().ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Null: it isn't an element.</summary>
    /// <param name="buffer">Ignored.</param>
    public NamespaceBinding[]? GetDeclaredNamespaces(NamespaceBinding[]? buffer) => null;

    /// <summary>Null: it isn't an element.</summary>
    public NamespaceMap? AllNamespaces => null;

    /// <summary>False.</summary>
    public bool IsStreamed => false;

    /// <inheritdoc/>
    public void Copy(IReceiver receiver, int copyOptions, ILocation location) =>
        NodeInfoDefaults.Copy(this, receiver, copyOptions, location);

    /// <summary>Whether it was marked as an ID, or is an <c>xml:id</c> attribute.</summary>
    public bool IsId =>
        IsOption(ReceiverOption.IsId) || (_kind == SaxonType.Attribute && StandardNames.XmlIdName.Equals(_nodeName));

    /// <summary>Whether it was marked as an IDREF.</summary>
    public bool IsIdref => IsOption(ReceiverOption.IsIdref);

    /// <summary>False.</summary>
    public bool IsNilled => false;

    /// <summary>Whether output escaping is disabled.</summary>
    public bool IsDisableOutputEscaping => IsOption(ReceiverOption.DisableEscaping);

    /// <summary>Marks the node deleted (it has no parent to be taken from).</summary>
    public void Delete() => _kind = -1;

    /// <summary>Whether <see cref="Delete"/> has been called.</summary>
    public bool IsDeleted => _kind == -1;

    /// <summary>Replaces the string value.</summary>
    /// <param name="stringValue">The new value.</param>
    public void ReplaceStringValue(UnicodeString stringValue) => SetStringValue(stringValue);

    /// <summary>Renames an attribute or processing instruction; does nothing to other kinds.</summary>
    /// <param name="newName">The new name.</param>
    /// <param name="inherit">Ignored.</param>
    public void Rename(INodeName newName, bool inherit)
    {
        if (_kind == SaxonType.Attribute || _kind == SaxonType.ProcessingInstruction)
        {
            _nodeName = newName;
        }
    }

    /// <summary>Sets the type annotation to xs:untypedAtomic.</summary>
    public void RemoveTypeAnnotation() => _typeAnnotation = BuiltInAtomicType.UntypedAtomic;

    /// <summary>Does nothing: an orphan has no children.</summary>
    /// <param name="source">Ignored.</param>
    /// <param name="atStart">Ignored.</param>
    /// <param name="inherit">Ignored.</param>
    public void InsertChildren(INodeInfo[] source, bool atStart, bool inherit)
    {
    }

    /// <summary>Does nothing: an orphan has no siblings.</summary>
    /// <param name="source">Ignored.</param>
    /// <param name="before">Ignored.</param>
    /// <param name="inherit">Ignored.</param>
    public void InsertSiblings(INodeInfo[] source, bool before, bool inherit)
    {
    }

    /// <summary>Throws: an orphan has no attributes.</summary>
    /// <param name="attributes">Ignored.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void SetAttributes(IAttributeMap attributes) => throw new NotSupportedException();

    /// <summary>Does nothing: an orphan has no attributes.</summary>
    /// <param name="attribute">Ignored.</param>
    public void RemoveAttribute(INodeInfo attribute)
    {
    }

    /// <summary>Does nothing: an orphan has no attributes.</summary>
    /// <param name="name">Ignored.</param>
    /// <param name="attType">Ignored.</param>
    /// <param name="value">Ignored.</param>
    /// <param name="properties">Ignored.</param>
    /// <param name="inheritNamespaces">Ignored.</param>
    public void AddAttribute(INodeName name, ISimpleType attType, string value, int properties, bool inheritNamespaces)
    {
    }

    /// <summary>Does nothing: an orphan has no namespaces.</summary>
    /// <param name="prefix">Ignored.</param>
    public void RemoveNamespace(string prefix)
    {
    }

    /// <summary>Does nothing: an orphan has no namespaces.</summary>
    /// <param name="prefix">Ignored.</param>
    /// <param name="uri">Ignored.</param>
    public void AddNamespace(string prefix, NamespaceUri uri)
    {
    }

    /// <summary>Does nothing: an orphan has no namespaces.</summary>
    /// <param name="binding">Ignored.</param>
    /// <param name="inherit">Ignored.</param>
    public void AddNamespace(NamespaceBinding binding, bool inherit)
    {
    }

    /// <summary>Throws: an orphan has no parent to hold its replacement.</summary>
    /// <param name="replacement">Ignored.</param>
    /// <param name="inherit">Ignored.</param>
    /// <exception cref="InvalidOperationException">Always.</exception>
    public void Replace(INodeInfo[] replacement, bool inherit) =>
        throw new InvalidOperationException("Cannot replace a parentless node");

    /// <summary>Throws: an orphan can't have children.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public Builder NewBuilder() => throw new NotSupportedException("Cannot create children for an Orphan node");

    /// <inheritdoc/>
    public Genre Genre => Genre.XNode;

    /// <summary>Null: the item has no label. (Java <c>Item.getLabel()</c>'s default.)</summary>
    public Ma.Map.MapItem? Label => null;

    /// <inheritdoc/>
    public IEnumerable<INodeInfo> Children() => NodeInfoDefaults.Children(this);

    /// <inheritdoc/>
    public IEnumerable<INodeInfo> Children(INodePredicate filter) => NodeInfoDefaults.Children(this, filter);

    /// <inheritdoc/>
    public IAttributeMap Attributes() => NodeInfoDefaults.Attributes(this);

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

    /// <summary>True: a node's effective boolean value.</summary>
    public bool EffectiveBooleanValue() => true;

    /// <inheritdoc/>
    public IGroundedValue Reduce() => this;

    /// <inheritdoc/>
    public IGroundedValue Concatenate(params IGroundedValue[] others) => GroundedValueDefaults.Concatenate(this, others);
}
