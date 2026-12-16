// Ported from net/sf/saxon/tree/NamespaceNode.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Api;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Str;
using Sagain.Tree.Iter;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Tree;

/// <summary>
/// A namespace node, made on demand for an element's namespace axis: it isn't kept in the
/// tree. (Java <c>NamespaceNode</c>.)
/// </summary>
/// <remarks>
/// As in the Java, a namespace node for the default namespace says it has a fingerprint but
/// gives -1 for it (it has no name). <see cref="Copy"/> always throws, as the Java's does.
/// </remarks>
internal class NamespaceNode : INodeInfo
{
    private readonly INodeInfo _element;
    private readonly NamespaceBinding _nsBinding;
    private readonly int _position;
    private int _fingerprint;

    /// <summary>The namespace node for a binding on an element.</summary>
    /// <param name="element">The element.</param>
    /// <param name="nscode">The namespace binding.</param>
    /// <param name="position">The node's position among the element's namespace nodes, from 0.</param>
    public NamespaceNode(INodeInfo element, NamespaceBinding nscode, int position)
    {
        _element = element ?? throw new ArgumentNullException(nameof(element));
        _nsBinding = nscode ?? throw new ArgumentNullException(nameof(nscode));
        _position = position;
        _fingerprint = -1; // found when first asked for, to avoid using the name pool
    }

    /// <inheritdoc/>
    public ITreeInfo TreeInfo => _element.TreeInfo;

    /// <inheritdoc/>
    public IItem Head() => this;

    /// <summary><see cref="SaxonType.Namespace"/>.</summary>
    public int NodeKind => SaxonType.Namespace;

    /// <summary>Whether <paramref name="obj"/> is the namespace node for the same binding on the same element.</summary>
    public override bool Equals(object? obj) =>
        obj is NamespaceNode other && _element.Equals(other._element) && _nsBinding.Equals(other._nsBinding);

    /// <summary>A hash code from the element and the position.</summary>
    public override int GetHashCode() => _element.GetHashCode() ^ (_position << 13);

    /// <summary>The element's system identifier. Setting it does nothing.</summary>
    public string? SystemId
    {
        get => _element.SystemId;
        set { }
    }

    /// <inheritdoc/>
    public string? PublicId => _element.PublicId;

    /// <summary>Null: a namespace node has no base URI.</summary>
    public string? BaseUri => null;

    /// <inheritdoc/>
    public int LineNumber => _element.LineNumber;

    /// <inheritdoc/>
    public int ColumnNumber => _element.ColumnNumber;

    /// <summary>This node.</summary>
    public ILocation SaveLocation() => this;

    /// <summary>
    /// Document order: namespace nodes of the same element by position; after the element
    /// itself; otherwise as the element.
    /// </summary>
    /// <param name="other">The other node.</param>
    public int CompareOrder(IGNode other)
    {
        if (other is NamespaceNode ns && _element.Equals(ns._element))
        {
            var c = _position - ns._position;
            return c.CompareTo(0);
        }
        if (_element.Equals(other))
        {
            return +1;
        }
        return _element.CompareOrder(other);
    }

    /// <summary>The namespace URI.</summary>
    public UnicodeString UnicodeStringValue => _nsBinding.NamespaceUri.UnicodeString;

    /// <summary>The namespace URI.</summary>
    public string StringValue => _nsBinding.NamespaceUri.ToString();

    /// <summary>True (but see the remarks: the default namespace's node gives -1).</summary>
    public bool HasFingerprint => true;

    /// <summary>
    /// The fingerprint of the prefix as a name in no namespace, allocated in the name pool when
    /// first asked for; -1 for the default namespace.
    /// </summary>
    public int Fingerprint
    {
        get
        {
            if (_fingerprint == -1)
            {
                if (_nsBinding.Prefix.Length == 0)
                {
                    return -1;
                }
                _fingerprint = _element.Configuration.NamePool.AllocateFingerprint(NamespaceUri.Null, _nsBinding.Prefix);
            }
            return _fingerprint;
        }
    }

    /// <summary>The prefix ("" for the default namespace).</summary>
    public string LocalPart => _nsBinding.Prefix;

    /// <summary><see cref="NamespaceUri.Null"/>.</summary>
    public NamespaceUri NamespaceUri => NamespaceUri.Null;

    /// <summary>"".</summary>
    public string Uri => "";

    /// <summary>The prefix.</summary>
    public string DisplayName => LocalPart;

    /// <summary>"".</summary>
    public string Prefix => "";

    /// <inheritdoc/>
    public StructuredQName QName => NodeInfoDefaults.QName(this);

    /// <inheritdoc/>
    public Configuration Configuration => _element.Configuration;

    /// <summary>The configuration's name pool.</summary>
    public NamePool NamePool => Configuration.NamePool;

    /// <summary>xs:string.</summary>
    public ISchemaType? SchemaType => BuiltInAtomicType.String;

    /// <summary>The element.</summary>
    public IGNode? Parent => _element;

    /// <summary>None.</summary>
    /// <param name="predicate">Ignored.</param>
    public ISequenceIterator IterateDescendantAxis(INodePredicate? predicate) => EmptyIterator.Instance;

    /// <summary>This node, if it satisfies the predicate.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public ISequenceIterator IterateDescendantOrSelfAxis(INodePredicate? predicate) => Navigator.FilteredSingleton(this, predicate);

    /// <summary>This node, if it satisfies the predicate.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public ISequenceIterator IterateFollowingSiblingOrSelfAxis(INodePredicate? predicate) => Navigator.FilteredSingleton(this, predicate);

    /// <summary>This node, if it satisfies the predicate.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public ISequenceIterator IteratePrecedingSiblingOrSelfAxis(INodePredicate? predicate) => Navigator.FilteredSingleton(this, predicate);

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

    /// <summary>Null: a namespace node has no attributes.</summary>
    /// <param name="uri">Ignored.</param>
    /// <param name="local">Ignored.</param>
    public string? GetAttributeValue(NamespaceUri uri, string local) => null;

    /// <inheritdoc/>
    public INodeInfo Root => _element.Root;

    /// <summary>False.</summary>
    public bool HasChildNodes => false;

    /// <summary>The element's id followed by "n" and the position.</summary>
    /// <param name="buffer">Where to append it.</param>
    public void GenerateId(StringBuilder buffer)
    {
        if (buffer is null)
        {
            throw new ArgumentNullException(nameof(buffer));
        }
        _element.GenerateId(buffer);
        buffer.Append('n');
        buffer.Append(_position.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>Null: it isn't an element.</summary>
    /// <param name="buffer">Ignored.</param>
    public NamespaceBinding[]? GetDeclaredNamespaces(NamespaceBinding[]? buffer) => null;

    /// <summary>Null: it isn't an element.</summary>
    public NamespaceMap? AllNamespaces => null;

    /// <summary>The namespace URI as an xs:string.</summary>
    public IAtomicSequence Atomize() => new StringValue(StringValue);

    /// <summary>Whether the element is streamed.</summary>
    public bool IsStreamed => _element.IsStreamed;

    /// <summary>Throws: a namespace node can't be copied to a receiver on its own.</summary>
    /// <param name="receiver">The receiver.</param>
    /// <param name="copyOptions">What to copy.</param>
    /// <param name="location">The location.</param>
    /// <exception cref="ArgumentException">Always.</exception>
    public void Copy(Event.IReceiver receiver, int copyOptions, ILocation location) =>
        throw new ArgumentException("copy() applied to namespace node");

    /// <inheritdoc/>
    public bool IsId => false;

    /// <inheritdoc/>
    public bool IsIdref => false;

    /// <inheritdoc/>
    public bool IsNilled => false;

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

    /// <summary>
    /// The namespace nodes of an element that satisfy a test: one for each binding in scope,
    /// in the order the element's namespace map gives them, then one for the XML namespace if
    /// the map hasn't got it.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="test">The condition, or null for none.</param>
    public static ISequenceIterator MakeIterator(INodeInfo element, INodePredicate? test)
    {
        var nodes = new List<INodeInfo>();
        var position = 0;
        var foundXml = false;
        var all = (element ?? throw new ArgumentNullException(nameof(element))).AllNamespaces;
        if (all is not null)
        {
            foreach (var binding in all)
            {
                if (binding.Prefix == "xml")
                {
                    foundXml = true;
                }
                var node = new NamespaceNode(element, binding, position++);
                if (test is null || test.Test(node))
                {
                    nodes.Add(node);
                }
            }
        }
        if (!foundXml)
        {
            var node = new NamespaceNode(element, NamespaceBinding.Xml, position);
            if (test is null || test.Test(node))
            {
                nodes.Add(node);
            }
        }
        return new ListIterator<INodeInfo>(nodes);
    }
}
