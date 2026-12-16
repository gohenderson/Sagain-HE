// Ported from net/sf/saxon/value/TextFragmentValue.java (Saxon-HE 13.1).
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
using Sagain.Tree.Linked;
using Sagain.Tree.Util;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>
/// A temporary tree whose document node holds a single text node: the document node is this
/// class, and the text node, made when first asked for, is a nested one. It's lighter than a
/// tree built by a builder, and <see cref="Expr.Instruct.DocumentInstr"/> makes one for an XSLT
/// temporary tree whose content is text only, such as <c>&lt;xsl:variable name="v"&gt;abc&lt;/xsl:variable&gt;</c>.
/// </summary>
internal sealed class TextFragmentValue : INodeInfo
{
    private readonly UnicodeString _text;
    private readonly string? _baseUri;
    private string? _documentUri;
    private readonly GenericTreeInfo _treeInfo;
    private TextFragmentTextNode? _textNode; // made when first asked for

    /// <summary>Makes a document node holding a text node.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="value">The text.</param>
    /// <param name="baseUri">The base URI of the document node.</param>
    public TextFragmentValue(Configuration config, UnicodeString value, string? baseUri)
    {
        _text = value ?? throw new ArgumentNullException(nameof(value));
        _baseUri = baseUri;
        _treeInfo = new GenericTreeInfo(config);
        _treeInfo.RootNode = this;
    }

    /// <summary>A document node holding the text, or a childless document node if the text is
    /// empty (Saxon bug 4246: an empty text node isn't allowed).</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="value">The text.</param>
    /// <param name="baseUri">The base URI of the document node.</param>
    /// <returns>The document node.</returns>
    public static INodeInfo MakeTextFragment(Configuration config, UnicodeString value, string? baseUri)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        if (value.Length == 0)
        {
            // Create a childless document node: bug 4246
            var doc = new DocumentImpl();
            doc.SystemId = baseUri;
            doc.SetBaseUri(baseUri);
            doc.SetConfiguration(config);
            return doc;
        }
        return new TextFragmentValue(config, value, baseUri);
    }

    /// <inheritdoc/>
    public ITreeInfo TreeInfo => _treeInfo;

    /// <summary>The root node: this one.</summary>
    public INodeInfo RootNode => this;

    /// <summary>Whether the tree has type annotations: no.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "An instance member, as in the Java, which gives a document node the members of a tree.")]
    public bool IsTyped => false;

    /// <inheritdoc/>
    public int NodeKind => SaxonType.Document;

    /// <inheritdoc/>
    public UnicodeString UnicodeStringValue => _text;

    /// <inheritdoc/>
    public string StringValue => ItemDefaults.StringValue(this);

    /// <inheritdoc/>
    public bool HasFingerprint => true;

    /// <inheritdoc/>
    public void GenerateId(StringBuilder buffer)
    {
        if (buffer is null)
        {
            throw new ArgumentNullException(nameof(buffer));
        }
        buffer.Append("tt");
        buffer.Append(_treeInfo.DocumentNumber.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>The document URI: null unless set.</summary>
    public string? SystemId
    {
        get => _documentUri;
        set => _documentUri = value;
    }

    /// <inheritdoc/>
    public string? BaseUri => _baseUri;

    /// <summary>The document node comes before every other node.</summary>
    /// <param name="other">The other node.</param>
    /// <returns>0 for this node, otherwise -1.</returns>
    public int CompareOrder(IGNode other) => ReferenceEquals(this, other) ? 0 : -1;

    /// <inheritdoc/>
    public int Fingerprint => -1;

    /// <inheritdoc/>
    public string Prefix => "";

    /// <inheritdoc/>
    public NamespaceUri NamespaceUri => NamespaceUri.Null;

    /// <inheritdoc/>
    public string DisplayName => "";

    /// <inheritdoc/>
    public string LocalPart => "";

    /// <inheritdoc/>
    public StructuredQName QName => NodeInfoDefaults.QName(this);

    /// <inheritdoc/>
    public string Uri => NodeInfoDefaults.Uri(this);

    /// <inheritdoc/>
    public bool HasChildNodes => _text.Length != 0;

    /// <inheritdoc/>
    public ILocation SaveLocation() => this;

    /// <inheritdoc/>
    public int LineNumber => -1;

    /// <inheritdoc/>
    public int ColumnNumber => -1;

    /// <inheritdoc/>
    public string? PublicId => null;

    /// <inheritdoc/>
    public ISchemaType? SchemaType => Untyped.Instance;

    /// <inheritdoc/>
    public NamespaceBinding[]? GetDeclaredNamespaces(NamespaceBinding[]? buffer) => null;

    /// <inheritdoc/>
    public NamespaceMap? AllNamespaces => null;

    /// <inheritdoc/>
    public IAtomicSequence Atomize() => Value.StringValue.MakeUntypedAtomic(_text);

    /// <inheritdoc/>
    public string? GetAttributeValue(NamespaceUri uri, string local) => null;

    /// <inheritdoc/>
    public ISequenceIterator IterateChildAxis(INodePredicate? predicate) =>
        Navigator.FilteredSingleton(GetTextNode(), predicate);

    /// <inheritdoc/>
    public ISequenceIterator IterateDescendantAxis(INodePredicate? predicate) =>
        Navigator.FilteredSingleton(GetTextNode(), predicate);

    /// <inheritdoc/>
    public ISequenceIterator IterateDescendantOrSelfAxis(INodePredicate? predicate) =>
        Navigator.OrSelf(this, IterateDescendantAxis(predicate), predicate);

    /// <inheritdoc/>
    public ISequenceIterator IterateFollowingSiblingAxis(INodePredicate? predicate) => EmptyIterator.Instance;

    /// <inheritdoc/>
    public ISequenceIterator IteratePrecedingSiblingAxis(INodePredicate? predicate) => EmptyIterator.Instance;

    /// <summary>The parent: none.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "An instance member, as in the Java, where every node answers it.")]
    public INodeInfo? Parent => null;

    IGNode? IGNode.Parent => null;

    /// <inheritdoc/>
    public INodeInfo Root => this;

    /// <inheritdoc/>
    public void Copy(IReceiver receiver, int copyOptions, ILocation location)
    {
        if (receiver is null)
        {
            throw new ArgumentNullException(nameof(receiver));
        }
        receiver.Characters(_text, location, ReceiverOption.None);
    }

    /// <summary>The element with an ID: none.</summary>
    /// <param name="id">The ID.</param>
    /// <param name="getParent">Whether to return the parent of an element marked as an ID.</param>
    /// <returns>Null.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "An instance member, as in the Java, which gives a document node the members of a tree.")]
    public INodeInfo? SelectId(string id, bool getParent) => null;

    /// <summary>The names of the unparsed entities: none.</summary>
    /// <returns>An empty sequence.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "An instance member, as in the Java, which gives a document node the members of a tree.")]
    public IEnumerable<string> GetUnparsedEntityNames() => [];

    /// <summary>An unparsed entity: none.</summary>
    /// <param name="name">The entity's name.</param>
    /// <returns>Null.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "An instance member, as in the Java, which gives a document node the members of a tree.")]
    public string[]? GetUnparsedEntity(string name) => null;

    private TextFragmentTextNode GetTextNode() => _textNode ??= new TextFragmentTextNode(this);

    /// <inheritdoc/>
    public Genre Genre => Genre.XNode;

    /// <summary>Null: the item has no label. (Java <c>Item.getLabel()</c>'s default.)</summary>
    public Ma.Map.MapItem? Label => null;

    /// <inheritdoc/>
    public Configuration Configuration => _treeInfo.Configuration;

    /// <inheritdoc/>
    public bool IsId => false;

    /// <inheritdoc/>
    public bool IsIdref => false;

    /// <inheritdoc/>
    public bool IsNilled => false;

    /// <inheritdoc/>
    public bool IsStreamed => false;

    /// <inheritdoc/>
    public ISequenceIterator IterateAncestorAxis(INodePredicate? predicate) =>
        GNodeDefaults.IterateAncestorAxis(this, predicate);

    /// <inheritdoc/>
    public ISequenceIterator IterateAncestorOrSelfAxis(INodePredicate? predicate) =>
        GNodeDefaults.IterateAncestorOrSelfAxis(this, predicate);

    /// <inheritdoc/>
    public ISequenceIterator IterateAttributeAxis(INodePredicate? predicate) =>
        GNodeDefaults.IterateAttributeAxis(this, predicate);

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

    /// <summary>The text node of a <see cref="TextFragmentValue"/>.</summary>
    private sealed class TextFragmentTextNode : INodeInfo
    {
        private readonly TextFragmentValue _fragment;

        public TextFragmentTextNode(TextFragmentValue fragment)
        {
            _fragment = fragment;
        }

        public bool HasFingerprint => true;

        public ITreeInfo TreeInfo => _fragment._treeInfo;

        // The Java's setSystemId does nothing, and getSystemId is null.
        public string? SystemId
        {
            get => null;
            set { }
        }

        public int NodeKind => SaxonType.Text;

        public UnicodeString UnicodeStringValue => _fragment._text;

        public string StringValue => ItemDefaults.StringValue(this);

        public void GenerateId(StringBuilder buffer)
        {
            if (buffer is null)
            {
                throw new ArgumentNullException(nameof(buffer));
            }
            buffer.Append("tt");
            buffer.Append(_fragment._treeInfo.DocumentNumber.ToString(CultureInfo.InvariantCulture));
            buffer.Append("t1");
        }

        public string? BaseUri => _fragment._baseUri;

        // The text node comes after every other node.
        public int CompareOrder(IGNode other) => ReferenceEquals(this, other) ? 0 : +1;

        public int Fingerprint => -1;

        public string Prefix => "";

        public NamespaceUri NamespaceUri => NamespaceUri.Null;

        public string DisplayName => "";

        public string LocalPart => "";

        public StructuredQName QName => NodeInfoDefaults.QName(this);

        public string Uri => NodeInfoDefaults.Uri(this);

        public bool HasChildNodes => false;

        public string? GetAttributeValue(NamespaceUri uri, string local) => null;

        public ILocation SaveLocation() => this;

        public int LineNumber => -1;

        public int ColumnNumber => -1;

        public string? PublicId => null;

        public ISchemaType? SchemaType => null;

        public NamespaceBinding[]? GetDeclaredNamespaces(NamespaceBinding[]? buffer) => null;

        public NamespaceMap? AllNamespaces => null;

        public IAtomicSequence Atomize() => Value.StringValue.MakeUntypedAtomic(_fragment._text);

        public ISequenceIterator IterateAncestorAxis(INodePredicate? predicate) =>
            Navigator.FilteredSingleton(_fragment, predicate);

        public ISequenceIterator IterateAncestorOrSelfAxis(INodePredicate? predicate)
        {
            var matchesDoc = predicate is null || predicate.Test(_fragment);
            var matchesText = predicate is null || predicate.Test(this);
            if (matchesDoc && matchesText)
            {
                INodeInfo[] nodes = [this, _fragment];
                return new ArrayIterator<INodeInfo>(nodes);
            }
            else if (matchesDoc)
            {
                return SingletonIterator.MakeIterator(_fragment);
            }
            else if (matchesText)
            {
                return SingletonIterator.MakeIterator(this);
            }
            else
            {
                return EmptyIterator.Instance;
            }
        }

        public ISequenceIterator IterateAttributeAxis(INodePredicate? predicate) => EmptyIterator.Instance;

        public ISequenceIterator IterateChildAxis(INodePredicate? predicate) => EmptyIterator.Instance;

        public ISequenceIterator IterateDescendantAxis(INodePredicate? predicate) => EmptyIterator.Instance;

        public ISequenceIterator IterateDescendantOrSelfAxis(INodePredicate? predicate) =>
            Navigator.FilteredSingleton(this, predicate);

        public ISequenceIterator IterateFollowingAxis(INodePredicate? predicate) => EmptyIterator.Instance;

        public ISequenceIterator IterateFollowingOrSelfAxis(INodePredicate? predicate) =>
            Navigator.FilteredSingleton(this, predicate);

        public ISequenceIterator IterateFollowingSiblingAxis(INodePredicate? predicate) => EmptyIterator.Instance;

        public ISequenceIterator IterateFollowingSiblingOrSelfAxis(INodePredicate? predicate) =>
            Navigator.FilteredSingleton(this, predicate);

        public ISequenceIterator IterateParentAxis(INodePredicate? predicate) =>
            Navigator.FilteredSingleton(_fragment, predicate);

        public ISequenceIterator IteratePrecedingAxis(INodePredicate? predicate) => EmptyIterator.Instance;

        public ISequenceIterator IteratePrecedingOrSelfAxis(INodePredicate? predicate) =>
            Navigator.FilteredSingleton(this, predicate);

        public ISequenceIterator IteratePrecedingSiblingAxis(INodePredicate? predicate) => EmptyIterator.Instance;

        public ISequenceIterator IteratePrecedingSiblingOrSelfAxis(INodePredicate? predicate) =>
            Navigator.FilteredSingleton(this, predicate);

        public ISequenceIterator IterateSelfAxis(INodePredicate? predicate) =>
            Navigator.FilteredSingleton(this, predicate);

        public ISequenceIterator IterateNamespaceAxis(INodePredicate? predicate) =>
            GNodeDefaults.IterateNamespaceAxis(this, predicate);

        public INodeInfo Parent => _fragment;

        IGNode? IGNode.Parent => _fragment;

        public INodeInfo Root => _fragment;

        public void Copy(IReceiver receiver, int copyOptions, ILocation location)
        {
            if (receiver is null)
            {
                throw new ArgumentNullException(nameof(receiver));
            }
            receiver.Characters(_fragment._text, location, ReceiverOption.None);
        }

        public Genre Genre => Genre.XNode;

        /// <summary>Null: the item has no label. (Java <c>Item.getLabel()</c>'s default.)</summary>
        public Ma.Map.MapItem? Label => null;

        public Configuration Configuration => _fragment.Configuration;

        public bool IsId => false;

        public bool IsIdref => false;

        public bool IsNilled => false;

        public bool IsStreamed => false;

        public IEnumerable<INodeInfo> Children() => NodeInfoDefaults.Children(this);

        public IEnumerable<INodeInfo> Children(INodePredicate filter) => NodeInfoDefaults.Children(this, filter);

        public IAttributeMap Attributes() => NodeInfoDefaults.Attributes(this);

        public string ToShortString() => NodeInfoDefaults.ToShortString(this);

        public IItem Head() => this;

        public ISequenceIterator Iterate() => ItemDefaults.Iterate(this);

        public IGroundedValue Materialize() => this;

        public ISequence MakeRepeatable() => this;

        public IItem? ItemAt(int n) => ItemDefaults.ItemAt(this, n);

        public IGroundedValue Subsequence(int start, int length) => ItemDefaults.Subsequence(this, start, length);

        public int Length => 1;

        public bool EffectiveBooleanValue() => true;

        public IGroundedValue Reduce() => this;

        public IGroundedValue Concatenate(params IGroundedValue[] others) => GroundedValueDefaults.Concatenate(this, others);
    }
}
