// Ported from net/sf/saxon/tree/tiny/TinyTextualElement.java (Saxon-HE 13.1).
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
/// An element of a tiny tree stored as a single entry because its only child is a text node
/// and it has no attributes and no namespaces of its own. Its text node is made when asked
/// for (<see cref="TextNode"/>). (Java <c>TinyTextualElement</c>.)
/// </summary>
internal class TinyTextualElement : TinyElementImpl
{
    private TinyTextualElementText? _textNode;

    /// <summary>A textual element of a tree.</summary>
    /// <param name="tree">The tree.</param>
    /// <param name="nodeNr">The node number.</param>
    public TinyTextualElement(TinyTree tree, int nodeNr)
        : base(tree, nodeNr)
    {
    }

    /// <summary>None: a textual element declares no namespaces.</summary>
    /// <param name="buffer">Not used.</param>
    public override NamespaceBinding[]? GetDeclaredNamespaces(NamespaceBinding[]? buffer) => Array.Empty<NamespaceBinding>();

    /// <summary>The parent element's in-scope namespaces (none if the parent is a document).</summary>
    public override NamespaceMap? AllNamespaces
    {
        get
        {
            var parent = Parent;
            if (parent is TinyElementImpl)
            {
                return parent.AllNamespaces;
            }
            return NamespaceMap.Empty;
        }
    }

    /// <summary>Null: a textual element has no attributes.</summary>
    /// <param name="uri">The attribute's namespace.</param>
    /// <param name="local">The attribute's local name.</param>
    public override string? GetAttributeValue(NamespaceUri uri, string local) => null;

    /// <summary>Null: a textual element has no attributes.</summary>
    /// <param name="fp">The attribute name's fingerprint.</param>
    public override string? GetAttributeValue(int fp) => null;

    /// <summary>Copies the element and its text to a receiver.</summary>
    /// <param name="receiver">The receiver.</param>
    /// <param name="copyOptions">What to copy, as <see cref="CopyOptions"/> flags.</param>
    /// <param name="location">The location to give the copied nodes.</param>
    public override void Copy(IReceiver receiver, int copyOptions, ILocation location)
    {
        if (receiver is null)
        {
            throw new ArgumentNullException(nameof(receiver));
        }
        var typed = CopyOptions.Includes(copyOptions, CopyOptions.TypeAnnotations);
        var type = typed ? SchemaType! : Untyped.Instance;
        var disallowNamespaceSensitiveContent =
            ((copyOptions & CopyOptions.TypeAnnotations) != 0) && ((copyOptions & CopyOptions.AllNamespaces) == 0);
        if (disallowNamespaceSensitiveContent)
        {
            try
            {
                CheckNotNamespaceSensitiveElement(type, nodeNr);
            }
            catch (CopyNamespaceSensitiveException e)
            {
                throw e.WithErrorCode(receiver.PipelineConfiguration.IsXslt ? "XTTE0950" : "XQTY0086");
            }
        }
        var informee = receiver.PipelineConfiguration.CopyInformee;
        if (informee is not null)
        {
            if (informee(this) is ILocation loc)
            {
                location = loc;
            }
        }
        NamespaceMap namespaces;
        if ((copyOptions & CopyOptions.AllNamespaces) != 0)
        {
            namespaces = AllNamespaces!;
        }
        else if (!NamespaceUri.IsEmpty)
        {
            // Bug 5616
            namespaces = NamespaceMap.Of(Prefix, NamespaceUri);
        }
        else
        {
            namespaces = NamespaceMap.Empty;
        }
        receiver.StartElement(NameOfNode.MakeName(this), type, EmptyAttributeMap.Instance, namespaces, location,
            ReceiverOption.None);
        receiver.Characters(UnicodeStringValue, location, ReceiverOption.None);
        receiver.EndElement();
    }

    /// <summary>True: it has its text node.</summary>
    public override bool HasChildNodes => true;

    /// <summary>The text.</summary>
    public override UnicodeString UnicodeStringValue => TinyTextImpl.GetStringValue(tree, nodeNr);

    /// <summary>The text node, if it satisfies the predicate.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public override ISequenceIterator IterateChildAxis(INodePredicate? predicate) =>
        Navigator.FilteredSingleton(TextNode, predicate);

    /// <summary>The text node, if it satisfies the predicate.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public override ISequenceIterator IterateDescendantAxis(INodePredicate? predicate) =>
        Navigator.FilteredSingleton(TextNode, predicate);

    /// <summary>Whether <paramref name="d"/> is this element (its text node isn't a tiny-tree node object).</summary>
    /// <param name="d">The possible descendant.</param>
    public override bool IsAncestorOrSelf(TinyNodeImpl d) => Equals(d);

    /// <summary>The element's text node, made when first asked for (Java <c>getTextNode()</c>).</summary>
    public TinyTextualElementText TextNode => _textNode ??= new TinyTextualElementText(this);

    /// <summary>
    /// The text node child of a textual element, which has no entry of its own in the tree.
    /// (Java <c>TinyTextualElement.TinyTextualElementText</c>.)
    /// </summary>
    public sealed class TinyTextualElementText : INodeInfo
    {
        private readonly TinyTextualElement _element;

        /// <summary>The text node of a textual element.</summary>
        /// <param name="element">The element.</param>
        public TinyTextualElementText(TinyTextualElement element)
        {
            _element = element ?? throw new ArgumentNullException(nameof(element));
        }

        /// <summary>True (its fingerprint is -1).</summary>
        public bool HasFingerprint => true;

        /// <summary>The element's tree.</summary>
        public ITreeInfo TreeInfo => _element.TreeInfo;

        /// <summary>The element's system identifier; setting it does nothing.</summary>
        public string? SystemId
        {
            get => _element.SystemId;
            set { }
        }

        /// <summary><see cref="SaxonType.Text"/>.</summary>
        public int NodeKind => SaxonType.Text;

        /// <summary>The text.</summary>
        public UnicodeString UnicodeStringValue => _element.UnicodeStringValue;

        /// <inheritdoc/>
        public string StringValue => ItemDefaults.StringValue(this);

        /// <summary>Whether <paramref name="obj"/> is the text node of the same element.</summary>
        /// <param name="obj">The other object.</param>
        public override bool Equals(object? obj) =>
            obj is TinyTextualElementText other && Parent.Equals(other.Parent);

        /// <summary>A hash code from the element's.</summary>
        public override int GetHashCode() => Parent.GetHashCode() ^ 0x01010101;

        /// <summary>Appends the element's generated ID followed by "T".</summary>
        /// <param name="buffer">The buffer.</param>
        public void GenerateId(StringBuilder buffer)
        {
            _element.GenerateId(buffer);
            buffer.Append('T');
        }

        /// <summary>The element's base URI.</summary>
        public string? BaseUri => _element.BaseUri;

        /// <summary>-1, 0 or +1 as this node comes before, is, or comes after another.</summary>
        /// <param name="other">The other node.</param>
        public int CompareOrder(IGNode other)
        {
            if (other is null)
            {
                throw new ArgumentNullException(nameof(other));
            }
            if (other.Equals(this))
            {
                return 0;
            }
            else if (other.Equals(Parent))
            {
                return 1;
            }
            else if (other is NamespaceNode nn && ReferenceEquals(nn.Parent, _element))
            {
                return 1;
            }
            return Parent.CompareOrder(other);
        }

        /// <summary>-1: a text node has no name.</summary>
        public int Fingerprint => -1;

        /// <summary>"".</summary>
        public string Prefix => "";

        /// <summary>The null namespace.</summary>
        public NamespaceUri NamespaceUri => NamespaceUri.Null;

        /// <summary>"".</summary>
        public string DisplayName => "";

        /// <summary>"".</summary>
        public string LocalPart => "";

        /// <inheritdoc/>
        public StructuredQName QName => NodeInfoDefaults.QName(this);

        /// <inheritdoc/>
        public string Uri => NodeInfoDefaults.Uri(this);

        /// <summary>False.</summary>
        public bool HasChildNodes => false;

        /// <summary>Null: a text node has no attributes.</summary>
        /// <param name="uri">The attribute's namespace.</param>
        /// <param name="local">The attribute's local name.</param>
        public string? GetAttributeValue(NamespaceUri uri, string local) => null;

        /// <summary>The element's line number, plus the newlines in the text.</summary>
        public int LineNumber
        {
            get
            {
                var line = Parent.LineNumber;
                foreach (var cp in UnicodeStringValue.CodePoints())
                {
                    if (cp == 10)
                    {
                        line++;
                    }
                }
                return line;
            }
        }

        /// <summary>
        /// The element's column number plus one (the end of its start tag), or 1 after the last
        /// newline in the text.
        /// </summary>
        public int ColumnNumber
        {
            get
            {
                var col = Parent.ColumnNumber + 1; // The end of the element's start tag
                foreach (var cp in UnicodeStringValue.CodePoints())
                {
                    if (cp == 10)
                    {
                        col = 1;
                    }
                }
                return col;
            }
        }

        /// <summary>Null.</summary>
        public string? PublicId => null;

        /// <summary>This node.</summary>
        public ILocation SaveLocation() => this;

        /// <summary>Null: a text node has no type annotation.</summary>
        public ISchemaType? SchemaType => null;

        /// <summary>Null.</summary>
        /// <param name="buffer">Not used.</param>
        public NamespaceBinding[]? GetDeclaredNamespaces(NamespaceBinding[]? buffer) => null;

        /// <summary>Null.</summary>
        public NamespaceMap? AllNamespaces => null;

        /// <summary>The text, as xs:untypedAtomic.</summary>
        public IAtomicSequence Atomize() => Value.StringValue.MakeUntypedAtomic(UnicodeStringValue);

        /// <summary>The element and its ancestors, nearest first, that satisfy the predicate.</summary>
        /// <param name="predicate">The condition, or null for none.</param>
        public ISequenceIterator IterateAncestorAxis(INodePredicate? predicate) =>
            _element.IterateAncestorOrSelfAxis(predicate);

        /// <summary>None.</summary>
        /// <param name="predicate">The condition.</param>
        public ISequenceIterator IterateChildAxis(INodePredicate? predicate) => EmptyIterator.Instance;

        /// <summary>None.</summary>
        /// <param name="predicate">The condition.</param>
        public ISequenceIterator IterateDescendantAxis(INodePredicate? predicate) => EmptyIterator.Instance;

        /// <summary>None: it's the element's only child.</summary>
        /// <param name="predicate">The condition.</param>
        public ISequenceIterator IterateFollowingSiblingAxis(INodePredicate? predicate) => EmptyIterator.Instance;

        /// <summary>None: it's the element's only child.</summary>
        /// <param name="predicate">The condition.</param>
        public ISequenceIterator IteratePrecedingSiblingAxis(INodePredicate? predicate) => EmptyIterator.Instance;

        /// <summary>The element.</summary>
        public INodeInfo Parent => _element;

        IGNode? IGNode.Parent => _element;

        /// <summary>The element's root.</summary>
        public INodeInfo Root => _element.Root;

        /// <summary>Copies the text to a receiver.</summary>
        /// <param name="receiver">The receiver.</param>
        /// <param name="copyOptions">What to copy.</param>
        /// <param name="location">The location to give the copy.</param>
        public void Copy(IReceiver receiver, int copyOptions, ILocation location)
        {
            if (receiver is null)
            {
                throw new ArgumentNullException(nameof(receiver));
            }
            receiver.Characters(UnicodeStringValue, location, ReceiverOption.None);
        }

        /// <summary><see cref="Om.Genre.XNode"/>.</summary>
        public Genre Genre => Genre.XNode;

        /// <summary>Null: the item has no label. (Java <c>Item.getLabel()</c>'s default.)</summary>
        public Ma.Map.MapItem? Label => null;

        /// <inheritdoc/>
        public Configuration Configuration => NodeInfoDefaults.Configuration(this);

        /// <summary>False.</summary>
        public bool IsId => false;

        /// <summary>False.</summary>
        public bool IsIdref => false;

        /// <summary>False.</summary>
        public bool IsNilled => false;

        /// <summary>False.</summary>
        public bool IsStreamed => false;

        /// <inheritdoc/>
        public ISequenceIterator IterateAncestorOrSelfAxis(INodePredicate? predicate) =>
            GNodeDefaults.IterateAncestorOrSelfAxis(this, predicate);

        /// <inheritdoc/>
        public ISequenceIterator IterateAttributeAxis(INodePredicate? predicate) =>
            GNodeDefaults.IterateAttributeAxis(this, predicate);

        /// <inheritdoc/>
        public ISequenceIterator IterateDescendantOrSelfAxis(INodePredicate? predicate) =>
            GNodeDefaults.IterateDescendantOrSelfAxis(this, predicate);

        /// <inheritdoc/>
        public ISequenceIterator IterateFollowingAxis(INodePredicate? predicate) =>
            GNodeDefaults.IterateFollowingAxis(this, predicate);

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
        public ISequenceIterator IteratePrecedingAxis(INodePredicate? predicate) =>
            GNodeDefaults.IteratePrecedingAxis(this, predicate);

        /// <inheritdoc/>
        public ISequenceIterator IteratePrecedingOrSelfAxis(INodePredicate? predicate) =>
            GNodeDefaults.IteratePrecedingOrSelfAxis(this, predicate);

        /// <inheritdoc/>
        public ISequenceIterator IteratePrecedingSiblingOrSelfAxis(INodePredicate? predicate) =>
            GNodeDefaults.IteratePrecedingSiblingOrSelfAxis(this, predicate);

        /// <inheritdoc/>
        public ISequenceIterator IterateSelfAxis(INodePredicate? predicate) =>
            GNodeDefaults.IterateSelfAxis(this, predicate);

        /// <inheritdoc/>
        public IEnumerable<INodeInfo> Children() => NodeInfoDefaults.Children(this);

        /// <inheritdoc/>
        public IEnumerable<INodeInfo> Children(INodePredicate filter) => NodeInfoDefaults.Children(this, filter);

        /// <inheritdoc/>
        public IAttributeMap Attributes() => NodeInfoDefaults.Attributes(this);

        /// <inheritdoc/>
        public string ToShortString() => NodeInfoDefaults.ToShortString(this);

        /// <summary>This node.</summary>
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

        /// <summary>1.</summary>
        public int Length => 1;

        /// <summary>True.</summary>
        public bool EffectiveBooleanValue() => true;

        /// <inheritdoc/>
        public IGroundedValue Reduce() => this;

        /// <inheritdoc/>
        public IGroundedValue Concatenate(params IGroundedValue[] others) => GroundedValueDefaults.Concatenate(this, others);
    }
}
