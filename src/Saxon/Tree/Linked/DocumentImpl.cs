// Ported from net/sf/saxon/tree/linked/DocumentImpl.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Saxon.Api;
using Saxon.Event;
using Saxon.Om;
using Saxon.Pattern.NodeTest;
using Saxon.Str;
using Saxon.Tree.Iter;
using Saxon.Tree.Util;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Tree.Linked;

/// <summary>
/// The document node of a linked tree, which is also the tree's <see cref="ITreeInfo"/>: it
/// keeps the tree's system identifiers, line numbers, IDs, unparsed entities and indexes.
/// A tree built without a document node still has one, marked imaginary, which the tree's
/// navigation doesn't show. (Java <c>DocumentImpl</c>.)
/// </summary>
/// <remarks>
/// The Java's space-stripping rule (<c>setSpaceStrippingRule</c>, <c>getSpaceStrippingRule</c>)
/// isn't ported yet: it comes with whitespace stripping in the push pipeline. A missing public
/// identifier of an unparsed entity is kept as "", as <see cref="ITreeInfo.GetUnparsedEntity"/> says.
/// </remarks>
public sealed class DocumentImpl : ParentNodeImpl, ITreeInfo, IMutableDocumentInfo
{
    private ElementImpl? _documentElement;
    private Dictionary<string, INodeInfo>? _idTable;
    private long _documentNumber;
    private string? _baseUri;
    private Dictionary<string, string[]>? _entityTable;
    private HashSet<ElementImpl>? _nilledElements;
    private HashSet<ElementImpl>? _topWithinEntityElements;
    private Dictionary<int, List<INodeInfo>>? _elementList;
    private Dictionary<string, object>? _userData;
    private Configuration? _config;
    private LineNumberMap? _lineNumberMap;
    private SystemIdMap _systemIdMap = new();
    private Durability _durability = Durability.Undefined;

    /// <summary>An empty document: call <see cref="SetConfiguration"/> before using it.</summary>
    public DocumentImpl()
    {
        RawParent = null;
    }

    /// <summary>The lock for changes to the tree.</summary>
    internal object SyncRoot { get; } = new();

    /// <summary>This document node.</summary>
    public INodeInfo RootNode => this;

    /// <summary>
    /// Sets the configuration, and gives the document a document number from it.
    /// </summary>
    /// <param name="config">The configuration.</param>
    public void SetConfiguration(Configuration config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _documentNumber = config.DocumentNumberAllocator.AllocateDocumentNumber();
    }

    /// <summary>The configuration.</summary>
    public override Configuration Configuration => _config!;

    /// <summary>Whether the tree can be changed.</summary>
    public bool IsMutable => _durability == Durability.Mutable;

    /// <summary>True: names are held as fingerprints in the name pool.</summary>
    public bool IsFingerprinted => true;

    /// <summary>How long the tree is expected to last.</summary>
    public Durability Durability => _durability;

    /// <inheritdoc/>
    public ISpaceStrippingRule SpaceStrippingRule { get; set; } = NoElementsSpaceStrippingRule.Instance;

    /// <summary>Sets whether the tree can be changed.</summary>
    /// <param name="mutable">True if it can be.</param>
    public void SetMutable(bool mutable) => _durability = mutable ? Durability.Mutable : Durability.Lasting;

    /// <summary>The name pool.</summary>
    public override NamePool NamePool => _config!.NamePool;

    /// <summary>A builder for making nodes to insert into this tree (they get no sequence numbers).</summary>
    public override Builder NewBuilder()
    {
        var builder = new LinkedTreeBuilder(_config!.MakePipelineConfiguration(), Durability.Mutable);
        builder.AllocateSequenceNumbers = false;
        return builder;
    }

    /// <summary>
    /// Whether this is a hidden document node, made for a tree whose root is an element: the
    /// tree's navigation doesn't show it.
    /// </summary>
    public bool IsImaginary { get; set; }

    /// <summary>Whether the document element has a type annotation other than xs:untyped.</summary>
    public bool IsTyped =>
        _documentElement is not null && !ReferenceEquals(_documentElement.SchemaType, Untyped.Instance);

    /// <summary>The document's unique number.</summary>
    public long DocumentNumber => _documentNumber;

    /// <summary>Sets the document element (the outermost element).</summary>
    /// <param name="e">The element.</param>
    public void SetDocumentElement(ElementImpl e) => _documentElement = e;

    /// <summary>
    /// Takes the system identifiers and line numbers of another tree, whose elements this
    /// tree's were copied from with the same sequence numbers.
    /// </summary>
    /// <param name="original">The other tree.</param>
    public void GraftLocationMap(DocumentImpl original)
    {
        if (original is null)
        {
            throw new ArgumentNullException(nameof(original));
        }
        _systemIdMap = original._systemIdMap;
        _lineNumberMap = original._lineNumberMap;
    }

    /// <summary>The descendants that satisfy the predicate: elements found by name use an index.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public override ISequenceIterator IterateDescendantAxis(INodePredicate? predicate)
    {
        if (predicate is INamedXNodePredicate fpTest)
        {
            var fp = fpTest.RequiredFingerprint;
            if (fp != -1 && fpTest.NodeKind == SaxonType.Element)
            {
                var all = GetAllElements(fp);
                return fpTest.IsFingerprintSufficient ? all : Navigator.Filter(all, predicate);
            }
        }
        return base.IterateDescendantAxis(predicate);
    }

    /// <summary>Trims the children, and the line-number table, once the tree is built.</summary>
    /// <param name="size">The number of children.</param>
    public override void Compact(int size)
    {
        base.Compact(size);
        _lineNumberMap?.Condense();
    }

    /// <summary>The system identifier of the document; setting null sets "".</summary>
    public override string? SystemId
    {
        get => _systemIdMap.GetSystemId(RawSequenceNumber);
        set => _systemIdMap.SetSystemId(RawSequenceNumber, value ?? "");
    }

    /// <summary>Sets the base URI, where it isn't the system identifier.</summary>
    /// <param name="uri">The base URI.</param>
    public void SetBaseUri(string? uri) => _baseUri = uri;

    /// <summary>The base URI: the one set, or else the system identifier.</summary>
    public override string? BaseUri => _baseUri ?? SystemId;

    /// <summary>Sets the system identifier for the node with a sequence number and those after it.</summary>
    internal void SetSystemId(int seq, string? uri) => _systemIdMap.SetSystemId(seq, uri ?? "");

    /// <summary>The system identifier of the node with a sequence number.</summary>
    internal string? GetSystemId(int seq) => _systemIdMap.GetSystemId(seq);

    /// <summary>Starts keeping line and column numbers.</summary>
    public void SetLineNumbering()
    {
        _lineNumberMap = new LineNumberMap();
        _lineNumberMap.SetLineAndColumn(RawSequenceNumber, 0, -1);
    }

    /// <summary>Records the line and column of the node with a sequence number.</summary>
    internal void SetLineAndColumn(int sequence, int line, int column)
    {
        if (_lineNumberMap is not null && sequence >= 0)
        {
            _lineNumberMap.SetLineAndColumn(sequence, line, column);
        }
    }

    /// <summary>The line number of the node with a sequence number, or -1.</summary>
    internal int GetLineNumber(int sequence)
    {
        if (_lineNumberMap is not null && sequence >= 0)
        {
            return _lineNumberMap.GetLineNumber(sequence);
        }
        return -1;
    }

    /// <summary>The column number of the node with a sequence number, or -1.</summary>
    internal int GetColumnNumber(int sequence)
    {
        if (_lineNumberMap is not null && sequence >= 0)
        {
            return _lineNumberMap.GetColumnNumber(sequence);
        }
        return -1;
    }

    /// <summary>Marks an element as nilled.</summary>
    /// <param name="element">The element.</param>
    public void AddNilledElement(ElementImpl element)
    {
        _nilledElements ??= [];
        _nilledElements.Add(element);
    }

    internal bool IsNilledElement(ElementImpl element) =>
        _nilledElements is not null && _nilledElements.Contains(element);

    /// <summary>Marks an element as the outermost element of an external entity.</summary>
    /// <param name="element">The element.</param>
    public void MarkTopWithinEntity(ElementImpl element)
    {
        _topWithinEntityElements ??= [];
        _topWithinEntityElements.Add(element);
    }

    /// <summary>Whether an element is the outermost element of an external entity.</summary>
    /// <param name="element">The element.</param>
    public bool IsTopWithinEntity(ElementImpl element) =>
        _topWithinEntityElements is not null && _topWithinEntityElements.Contains(element);

    /// <summary>0.</summary>
    public override int LineNumber => 0;

    /// <summary><see cref="SaxonType.Document"/>.</summary>
    public override int NodeKind => SaxonType.Document;

    /// <summary>Null: a document has no siblings.</summary>
    public override NodeImpl? NextSibling => null;

    /// <summary>Null: a document has no siblings.</summary>
    public override NodeImpl? PreviousSibling => null;

    /// <summary>The document element (the outermost element), or null.</summary>
    public ElementImpl? DocumentElement => _documentElement;

    /// <summary>This document.</summary>
    public override INodeInfo Root => this;

    /// <summary>This document.</summary>
    public override DocumentImpl? PhysicalRoot => this;

    /// <summary>Appends "d" and the document number.</summary>
    /// <param name="buffer">The buffer.</param>
    public override void GenerateId(StringBuilder buffer)
    {
        if (buffer is null)
        {
            throw new ArgumentNullException(nameof(buffer));
        }
        buffer.Append('d');
        buffer.Append(_documentNumber);
    }

    // The elements with a name, in document order, from an index built when first asked for.
    internal ISequenceIterator GetAllElements(int fingerprint)
    {
        _elementList ??= new Dictionary<int, List<INodeInfo>>(20);
        var eList = _elementList;
        if (!eList.TryGetValue(fingerprint, out var list))
        {
            list = [];
            var next = GetNextInDocument(this);
            while (next is not null)
            {
                if (next.NodeKind == SaxonType.Element && next.Fingerprint == fingerprint)
                {
                    list.Add(next);
                }
                next = next.GetNextInDocument(this);
            }
            eList[fingerprint] = list;
        }
        return new ListIterator<INodeInfo>(list);
    }

    /// <summary>Takes a node out of the indexes, when it is deleted.</summary>
    /// <param name="node">The node.</param>
    public void DeIndex(NodeImpl node)
    {
        if (node is ElementImpl)
        {
            var eList = _elementList;
            if (eList is not null)
            {
                if (!eList.TryGetValue(node.Fingerprint, out var list))
                {
                    return;
                }
                list.Remove(node);
            }
            if (node.IsId)
            {
                DeregisterId(node.StringValue);
            }
        }
        else if (node is AttributeImpl)
        {
            if (node.IsId)
            {
                DeregisterId(node.StringValue);
            }
        }
    }

    // Builds the ID index, from elements of type xs:ID and from ID attributes.
    private void IndexIds()
    {
        if (_idTable is not null)
        {
            return; // ID's are already indexed
        }
        _idTable = new Dictionary<string, INodeInfo>(256);

        NodeImpl? curr = this;
        var root = curr;
        while (curr is not null)
        {
            if (curr.NodeKind == SaxonType.Element)
            {
                var e = (ElementImpl)curr;
                if (e.IsId)
                {
                    RegisterId(e, Whitespace.Trim(e.StringValue));
                }
                var atts = e.Attributes();
                foreach (var att in atts)
                {
                    if (att.IsId && NameChecker.IsValidNCName(Whitespace.Trim(att.Value)))
                    {
                        // don't index any invalid IDs - these can arise when using a
                        // non-validating parser
                        RegisterId(e, Whitespace.Trim(att.Value));
                    }
                }
            }
            curr = curr.GetNextInDocument(root);
        }
    }

    /// <summary>
    /// Records the element with an ID; the first one recorded for an ID is kept. If the index
    /// hasn't been built, it is built first: the Java starts an empty one, so that the IDs
    /// already in the document are never found (SAXON-BUGS.md, bug 77).
    /// </summary>
    internal void RegisterId(INodeInfo e, string id)
    {
        if (_idTable is null)
        {
            IndexIds();
        }
        // the XPath spec (5.2.1) says ignore the second ID if it's not unique
        if (!_idTable!.ContainsKey(id))
        {
            _idTable[id] = e;
        }
    }

    /// <summary>The element with an ID, or null.</summary>
    /// <param name="id">The ID.</param>
    /// <param name="getParent">
    /// Whether to return the parent of the element with the ID, when the ID belongs to an
    /// element of type xs:ID rather than an attribute.
    /// </param>
    public INodeInfo? SelectId(string id, bool getParent)
    {
        if (_idTable is null)
        {
            IndexIds();
        }
        if (!_idTable!.TryGetValue(id, out var node))
        {
            return null;
        }
        if (getParent && node.IsId && node.StringValue == id)
        {
            node = (INodeInfo?)node.Parent;
        }
        return node;
    }

    /// <summary>Takes an ID out of the index.</summary>
    internal void DeregisterId(string id)
    {
        id = Whitespace.Trim(id);
        _idTable?.Remove(id);
    }

    /// <summary>Records an unparsed entity declared in the document's DTD; a missing public identifier is kept as "".</summary>
    /// <param name="name">The entity's name.</param>
    /// <param name="uri">Its system identifier.</param>
    /// <param name="publicId">Its public identifier, or null.</param>
    public void SetUnparsedEntity(string name, string uri, string? publicId)
    {
        _entityTable ??= new Dictionary<string, string[]>(10);
        _entityTable[name] = [uri, publicId ?? string.Empty];
    }

    /// <summary>The names of the unparsed entities declared in the document.</summary>
    public IEnumerable<string> GetUnparsedEntityNames() =>
        _entityTable is null ? [] : _entityTable.Keys;

    /// <summary>
    /// An unparsed entity's system identifier and public identifier ("" if it has none), or
    /// null if there's no entity of that name.
    /// </summary>
    /// <param name="name">The entity's name.</param>
    public IReadOnlyList<string>? GetUnparsedEntity(string name) =>
        _entityTable is not null && _entityTable.TryGetValue(name, out var ids) ? ids : null;

    /// <summary>xs:untyped, unless the document element has a type annotation, then xs:anyType.</summary>
    public override ISchemaType? SchemaType =>
        _documentElement is null || ReferenceEquals(_documentElement.SchemaType, Untyped.Instance)
            ? Untyped.Instance
            : AnyType.Instance;

    /// <summary>Copies the document and its subtree to a receiver.</summary>
    /// <param name="receiver">The receiver.</param>
    /// <param name="copyOptions">Which namespaces and types to copy (<see cref="CopyOptions"/>).</param>
    /// <param name="location">The location to give the copies.</param>
    public override void Copy(IReceiver receiver, int copyOptions, ILocation location)
    {
        if (receiver is null)
        {
            throw new ArgumentNullException(nameof(receiver));
        }
        receiver.StartDocument(CopyOptions.GetStartDocumentProperties(copyOptions));

        // copy any unparsed entities
        foreach (var name in GetUnparsedEntityNames())
        {
            var details = GetUnparsedEntity(name)!;
            receiver.SetUnparsedEntity(name, details[0], details[1]);
        }

        // copy the children
        var next = FirstChild;
        while (next is not null)
        {
            next.Copy(receiver, copyOptions, location);
            next = next.NextSibling;
        }

        receiver.EndDocument();
    }

    /// <summary>Throws: a document's value can't be replaced.</summary>
    /// <param name="stringValue">Not used.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override void ReplaceStringValue(UnicodeString stringValue) =>
        throw new NotSupportedException("Cannot replace the value of a document node");

    /// <summary>Drops the ID and element-name indexes, to be rebuilt when next needed.</summary>
    public void ResetIndexes()
    {
        _idTable = null;
        _elementList = null;
    }

    /// <summary>Attaches a value to the document under a key; null removes it.</summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value, or null.</param>
    public void SetUserData(string key, object? value)
    {
        _userData ??= new Dictionary<string, object>(4);
        if (value is null)
        {
            _userData.Remove(key);
        }
        else
        {
            _userData[key] = value;
        }
    }

    /// <summary>The value attached under a key, or null.</summary>
    /// <param name="key">The key.</param>
    public object? GetUserData(string key) =>
        _userData is not null && _userData.TryGetValue(key, out var v) ? v : null;
}
