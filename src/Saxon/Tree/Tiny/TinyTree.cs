// Ported from net/sf/saxon/tree/tiny/TinyTree.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using Sagain.Event;
using Sagain.Om;
using Sagain.Str;
using Sagain.Tree.Linked;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Tree.Tiny;

/// <summary>
/// The tiny tree: one XML tree held in a few arrays rather than as an object for each node,
/// which makes it small and quick to build. It's Saxon's default tree model. The root is
/// always node number 0, a document node or an element. (Java <c>TinyTree</c>.)
/// </summary>
/// <remarks>
/// <para>
/// Every node other than an attribute or namespace has a number, in document order, and an
/// entry in each of the node arrays: its kind, its depth (number of ancestors), its name
/// code, <c>next</c> (the node number of its next sibling, or, for the last child, of its
/// parent, so a pointer that goes backwards leads to the parent) and two numbers whose
/// meaning depends on the kind: for text, comments and processing instructions,
/// <c>alpha</c> is where the text starts in a buffer and <c>beta</c> its length; for an
/// element, <c>alpha</c> is its first attribute (or -1) and <c>beta</c> its namespace map.
/// A long list of siblings has "parent pointer" entries every ten or so, so that finding the
/// parent doesn't have to walk every sibling. Attributes have arrays of their own (parent,
/// name code, value, type); namespace maps are kept once each and shared.
/// </para>
/// <para>
/// Nodes are made when asked for (<see cref="GetNode"/>), as small objects that hold the
/// tree and the node number; two objects for the same node are <see cref="object.Equals(object)"/>.
/// An element whose only child is a text node, and which has no attributes and no namespaces
/// of its own, may be stored as one "textual element" entry (<see cref="TinyTextualElement"/>).
/// A whitespace-only text node may be stored compressed (<see cref="WhitespaceTextImpl"/>).
/// </para>
/// <para>
/// Differences from the Java: the arrays the Java's getters hand out are read-only spans
/// (<see cref="NodeKindArray"/> and so on); Saxon's <c>IntHashSet</c> and <c>IntHashMap</c>
/// are <see cref="HashSet{T}"/> and <see cref="Dictionary{TKey, TValue}"/>;
/// <see cref="DiagnosticDump()"/> writes to a <see cref="TextWriter"/> (standard error by
/// default); the <c>getNamespaceBindings</c> and <c>getNamespaceParentArray</c> that the Java leaves
/// unimplemented, aren't ported. Saxon-HE has no schema processor, so typed values are never
/// cached (the Java caches them only when schema validation is licensed).
/// </para>
/// </remarks>
internal sealed class TinyTree : GenericTreeInfo, INodeVectorTree
{
    /// <summary>
    /// A bit in a type code that marks it as having the IDREF property (Java
    /// <c>TYPECODE_IDREF</c>).
    /// </summary>
    public const int TypeCodeIdref = 1 << 29;

    // Saxon-HE isn't licensed for schema validation, so the Java's
    // config.isLicensedFeature(SCHEMA_VALIDATION) && USE_TYPED_VALUE_CACHE is always false.
    private const bool AllowTypedValueCache = false;

    private readonly object _lock = new();

    // the contents of the document

    internal LargeTextBuffer textBuffer;

    internal UnicodeString? commentBuffer; // created when needed

    internal int numberOfNodes; // excluding attributes and namespaces

    // The following arrays contain one entry for each node other than attribute
    // and namespace nodes, arranged in document order.

    // nodeKind indicates the kind of node, e.g. element, text, or comment
    internal byte[] nodeKind;

    // depth is the depth of the node in the hierarchy, i.e. the number of ancestors
    internal short[] depth;

    // next is the node number of the next sibling
    // - unless it points backwards, in which case it is the node number of the parent
    internal int[] next;

    // alpha: for text nodes, the offset into the text buffer; for comments and processing
    // instructions, the offset into the comment buffer; for elements, the index of the first
    // attribute node, or -1 if this element has no attributes.
    internal int[] alpha;

    // beta: for text nodes, comments and processing instructions, the length of the text;
    // for elements, the index of the namespace map.
    internal int[] beta;

    // nameCode holds the name of the node, as an identifier resolved using the name pool
    internal int[] nameCode;

    // the prior array indexes preceding-siblings; it is constructed only when required
    internal int[]? prior;

    // the type annotations of element nodes; constructed only if at least one element has a
    // type other than untyped.
    internal ISchemaType[]? typeArray;

    // the typed values of element nodes, if the typed value is anything other than string,
    // untypedAtomic, or anyURI (only for schema-validated documents)
    internal IAtomicSequence?[]? typedValueArray;

    // the node numbers of element nodes having the IDREF property
    internal HashSet<int>? idRefElements;

    // the node numbers of attribute nodes having the IDREF property
    internal HashSet<int>? idRefAttributes;

    // the node numbers of elements having the NILLED property
    internal HashSet<int>? nilledElements;

    // the attribute node numbers of attributes that resulted from expansion of schema defaults
    internal HashSet<int>? defaultedAttributes;

    // the node numbers of elements that do not have a parent within the same external entity
    internal HashSet<int>? topWithinEntity;

    // index from local names to fingerprints, built only if a search by local name is done
    private Dictionary<string, HashSet<int>>? _localNameIndex;

    // the following arrays have one entry for each attribute.
    internal int numberOfAttributes;

    // attParent is the index of the parent element node
    internal int[] attParent;

    // attCode is the nameCode representing the attribute name
    internal int[] attCode;

    // attValue is the string value of the attribute
    internal string[] attValue;

    // the typed value of the attribute, kept only if the attribute type is something other
    // than string, untypedAtomic, or anyURI
    internal IAtomicSequence?[]? attTypedValue;

    // type annotations of attributes; created only if any attribute has a type annotation
    internal ISimpleType[]? attType;

    // The following arrays have one entry for each distinct namespace map
    internal int numberOfNamespaces;

    internal NamespaceMap[] namespaceMaps;

    private int[]? _lineNumbers;
    private int[]? _columnNumbers;
    private SystemIdMap? _systemIdMap;

    // true if the document declares a namespace other than the XML namespace
    internal bool usesNamespaces;

    internal PrefixPool prefixPool = new();

    private TinyDocumentImpl? _documentRoot;
    private Dictionary<string, INodeInfo>? _idTable;
    internal Dictionary<string, string[]>? entityTable;

    internal Dictionary<int, string?>? knownBaseUris;

    // set if all nodes in the tree have the same base URI; otherwise null.
    private string? _uniformBaseUri;

    /// <summary>A tree with arrays sized from the statistics of earlier trees.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="statistics">The sizes of earlier trees of this family.</param>
    public TinyTree(Configuration config, Statistics statistics)
        : base(config)
    {
        if (statistics is null)
        {
            throw new ArgumentNullException(nameof(statistics));
        }
        var nodes = statistics.AverageNodes + 1;
        var attributes = statistics.AverageAttributes + 1;
        var namespaces = statistics.AverageNamespaces + 1;
        var characters = Math.Min(statistics.AverageCharacters + 10, 65536);

        nodeKind = new byte[nodes];
        depth = new short[nodes];
        next = new int[nodes];
        alpha = new int[nodes];
        beta = new int[nodes];
        nameCode = new int[nodes];

        numberOfAttributes = 0;
        attParent = new int[attributes];
        attCode = new int[attributes];
        attValue = new string[attributes];

        numberOfNamespaces = 0;
        namespaceMaps = new NamespaceMap[namespaces];

        textBuffer = new LargeTextBuffer(characters);
    }

    /// <summary>The object the tree's lazily built indexes are locked on (Java <c>synchronized (tree)</c>).</summary>
    internal object SyncRoot => _lock;

    /// <summary>True: element and attribute names are held as name pool fingerprints.</summary>
    public override bool IsFingerprinted => true;

    private void EnsureNodeCapacity(short kind, int needed)
    {
        if (nodeKind.Length < numberOfNodes + needed)
        {
            var k = kind == SaxonType.Stopper ? numberOfNodes + 1 : Math.Max(numberOfNodes * 2, numberOfNodes + needed);

            Array.Resize(ref nodeKind, k);
            Array.Resize(ref next, k);
            Array.Resize(ref depth, k);
            Array.Resize(ref alpha, k);
            Array.Resize(ref beta, k);
            Array.Resize(ref nameCode, k);

            if (typeArray is not null)
            {
                Array.Resize(ref typeArray, k);
            }

            if (typedValueArray is not null)
            {
                Array.Resize(ref typedValueArray, k);
            }

            if (_lineNumbers is not null)
            {
                Array.Resize(ref _lineNumbers, k);
                Array.Resize(ref _columnNumbers, k);
            }
        }
    }

    private void EnsureAttributeCapacity(int needed)
    {
        if (attParent.Length < numberOfAttributes + needed)
        {
            var k = Math.Max(numberOfAttributes + needed, numberOfAttributes * 2);
            if (k == 0)
            {
                k = 10 + needed;
            }

            Array.Resize(ref attParent, k);
            Array.Resize(ref attCode, k);
            Array.Resize(ref attValue, k);

            if (attType is not null)
            {
                Array.Resize(ref attType, k);
            }

            if (attTypedValue is not null)
            {
                Array.Resize(ref attTypedValue, k);
            }
        }
    }

    private void EnsureNamespaceCapacity(int needed)
    {
        if (namespaceMaps.Length < numberOfNamespaces + needed)
        {
            var k = Math.Max(numberOfNamespaces * 2, numberOfNamespaces + needed);
            if (k == 0)
            {
                k = 10;
            }
            Array.Resize(ref namespaceMaps, k);
        }
    }

    /// <summary>The pool of prefixes used in the tree's name codes.</summary>
    public PrefixPool PrefixPool => prefixPool;

    /// <summary>
    /// The root of the tree this one was copied from, or null if it wasn't a copy (Java
    /// <c>getCopiedFrom</c>/<c>setCopiedFrom</c>).
    /// </summary>
    public INodeInfo? CopiedFrom { get; set; }

    /// <summary>Adds the document node, which must be node 0.</summary>
    internal int AddDocumentNode(TinyDocumentImpl doc)
    {
        RootNode = doc;
        return AddNode(SaxonType.Document, 0, 0, 0, -1);
    }

    /// <summary>
    /// Adds a node (not an attribute or namespace) and returns its node number.
    /// </summary>
    internal int AddNode(short kind, int depth, int alpha, int beta, int nameCode)
    {
        if (depth > short.MaxValue)
        {
            // The depth is held in 16 bits. The Java lets it wrap round, and the tree is then
            // silently wrong (SAXON-BUGS.md 156).
            throw new Trans.XPathException(
                "The document is nested more than 32,767 levels deep, which is more than a tiny tree can hold");
        }
        EnsureNodeCapacity(kind, 1);
        nodeKind[numberOfNodes] = (byte)kind;
        this.depth[numberOfNodes] = (short)depth;
        this.alpha[numberOfNodes] = alpha;
        this.beta[numberOfNodes] = beta;
        this.nameCode[numberOfNodes] = nameCode;
        next[numberOfNodes] = -1; // safety precaution

        if (typeArray is not null)
        {
            typeArray[numberOfNodes] = Untyped.Instance;
        }

        if (numberOfNodes == 0)
        {
            DocumentNumber = Configuration.DocumentNumberAllocator.AllocateDocumentNumber();
        }

        return numberOfNodes++;
    }

    /// <summary>Appends characters to the text buffer.</summary>
    internal void AppendChars(UnicodeString chars) => textBuffer.AppendUnicodeString(chars);

    /// <summary>
    /// Releases unused space once the tree is built, if it's much smaller than the space
    /// allocated, and records its size in the statistics.
    /// </summary>
    internal void Condense(Statistics statistics)
    {
        if (numberOfNodes * 3 < nodeKind.Length || (nodeKind.Length - numberOfNodes > 20000))
        {
            Array.Resize(ref nodeKind, numberOfNodes);
            Array.Resize(ref next, numberOfNodes);
            Array.Resize(ref depth, numberOfNodes);
            Array.Resize(ref alpha, numberOfNodes);
            Array.Resize(ref beta, numberOfNodes);
            Array.Resize(ref nameCode, numberOfNodes);

            if (typeArray is not null)
            {
                Array.Resize(ref typeArray, numberOfNodes);
            }
            if (_lineNumbers is not null)
            {
                Array.Resize(ref _lineNumbers, numberOfNodes);
                Array.Resize(ref _columnNumbers, numberOfNodes);
            }
        }

        if ((numberOfAttributes * 3 < attParent.Length) || (attParent.Length - numberOfAttributes > 1000))
        {
            if (numberOfAttributes == 0)
            {
                attParent = [];
                attCode = [];
                attValue = [];
                attType = null;
            }
            else
            {
                Array.Resize(ref attParent, numberOfAttributes);
                Array.Resize(ref attCode, numberOfAttributes);
                Array.Resize(ref attValue, numberOfAttributes);
            }

            if (attType is not null)
            {
                Array.Resize(ref attType, numberOfAttributes);
            }
        }

        if (numberOfNamespaces * 3 < namespaceMaps.Length)
        {
            Array.Resize(ref namespaceMaps, numberOfNamespaces);
        }

        prefixPool.Condense();

        statistics.UpdateStatistics(numberOfNodes, numberOfAttributes, numberOfNamespaces, textBuffer);
    }

    /// <summary>Sets the type annotation of an element.</summary>
    internal void SetElementAnnotation(int nodeNr, ISchemaType type)
    {
        if (!type.Equals(Untyped.Instance))
        {
            if (typeArray is null)
            {
                typeArray = new ISchemaType[nodeKind.Length];
                for (var i = 0; i < typeArray.Length; i++)
                {
                    typeArray[i] = Untyped.Instance;
                }
            }
            typeArray[nodeNr] = type;
        }
    }

    /// <summary>The fingerprint of a node's type annotation (for a document, element, text, comment or processing instruction).</summary>
    /// <param name="nodeNr">The node number.</param>
    public int GetTypeAnnotation(int nodeNr) =>
        typeArray is null ? StandardNames.XsUntyped : typeArray[nodeNr].Fingerprint;

    /// <summary>A node's type annotation (for a document, element, text, comment or processing instruction).</summary>
    /// <param name="nodeNr">The node number.</param>
    public ISchemaType GetSchemaType(int nodeNr) => typeArray is null ? Untyped.Instance : typeArray[nodeNr];

    /// <summary>The typed value of an element.</summary>
    /// <param name="element">The element.</param>
    /// <exception cref="Trans.XPathException">The element has no typed value (for example, its type has element-only content).</exception>
    public IAtomicSequence GetTypedValueOfElement(TinyElementImpl element)
    {
        if (element is null)
        {
            throw new ArgumentNullException(nameof(element));
        }
        var nodeNr = element.nodeNr;
        if (typeArray is null)
        {
            return StringValue.MakeUntypedAtomic(TinyParentNodeImpl.GetStringValue(this, nodeNr));
        }
        if (typedValueArray?[nodeNr] is { } cached)
        {
            return cached;
        }
        var stype = GetSchemaType(nodeNr);
        var annotation = stype.Fingerprint;
        if (annotation is StandardNames.XsUntyped or StandardNames.XsUntypedAtomic or StandardNames.XsAnyType)
        {
            return StringValue.MakeUntypedAtomic(TinyParentNodeImpl.GetStringValue(this, nodeNr));
        }
        else if (annotation == StandardNames.XsString)
        {
            return new StringValue(TinyParentNodeImpl.GetStringValue(this, nodeNr));
        }
        else if (annotation == StandardNames.XsAnyUri)
        {
            return new AnyUriValue(TinyParentNodeImpl.GetStringValue(this, nodeNr));
        }
        else
        {
            var value = stype.Atomize(element);
            CacheTypedValue(nodeNr, value);
            return value;
        }
    }

    /// <summary>The typed value of an element, given its node number.</summary>
    /// <param name="nodeNr">The element's node number.</param>
    /// <exception cref="Trans.XPathException">The element has no typed value.</exception>
    public IAtomicSequence GetTypedValueOfElement(int nodeNr)
    {
        if (typedValueArray?[nodeNr] is { } cached)
        {
            return cached;
        }
        var stype = GetSchemaType(nodeNr);
        var annotation = stype.Fingerprint;
        if (annotation is StandardNames.XsUntypedAtomic or StandardNames.XsUntyped)
        {
            return StringValue.MakeUntypedAtomic(TinyParentNodeImpl.GetStringValue(this, nodeNr));
        }
        else if (annotation == StandardNames.XsString)
        {
            return new StringValue(TinyParentNodeImpl.GetStringValue(this, nodeNr).Tidy());
        }
        else if (annotation == StandardNames.XsAnyUri)
        {
            return new AnyUriValue(TinyParentNodeImpl.GetStringValue(this, nodeNr));
        }
        else if (annotation == StandardNames.XsId)
        {
            return new StringValue(TinyParentNodeImpl.GetStringValue(this, nodeNr).Tidy(), BuiltInAtomicType.Id);
        }
        else
        {
            var element = GetNode(nodeNr);
            var value = stype.Atomize(element);
            CacheTypedValue(nodeNr, value);
            return value;
        }
    }

    private void CacheTypedValue(int nodeNr, IAtomicSequence value)
    {
#pragma warning disable CS0162 // unreachable in Saxon-HE, kept to match the Java
        if (AllowTypedValueCache)
        {
            typedValueArray ??= new IAtomicSequence?[nodeKind.Length];
            typedValueArray[nodeNr] = value;
        }
#pragma warning restore CS0162
    }

    /// <summary>
    /// The typed value of an attribute, without making the attribute node unless it's needed.
    /// </summary>
    /// <param name="att">The attribute node if there is one, or null.</param>
    /// <param name="nodeNr">The attribute's number.</param>
    /// <exception cref="Trans.XPathException">The attribute has no typed value.</exception>
    public IAtomicSequence GetTypedValueOfAttribute(TinyAttributeImpl? att, int nodeNr)
    {
        if (attType is null)
        {
            // it's an untyped tree
            return new StringValue(attValue[nodeNr], BuiltInAtomicType.UntypedAtomic);
        }
        if (attTypedValue?[nodeNr] is { } cached)
        {
            return cached;
        }
        var type = GetAttributeType(nodeNr);
        if (type.Equals(BuiltInAtomicType.UntypedAtomic))
        {
            return new StringValue(attValue[nodeNr], BuiltInAtomicType.UntypedAtomic);
        }
        else if (type.Equals(BuiltInAtomicType.String))
        {
            return new StringValue(attValue[nodeNr]);
        }
        else if (type.Equals(BuiltInAtomicType.AnyUri))
        {
            return new AnyUriValue(attValue[nodeNr]);
        }
        else
        {
            att ??= new TinyAttributeImpl(this, nodeNr);
            var value = type.Atomize(att);
#pragma warning disable CS0162 // unreachable in Saxon-HE, kept to match the Java
            if (AllowTypedValueCache)
            {
                attTypedValue ??= new IAtomicSequence?[attParent.Length];
                attTypedValue[nodeNr] = value;
            }
#pragma warning restore CS0162
            return value;
        }
    }

    /// <summary>The kind of a node (whitespace text nodes count as text nodes).</summary>
    /// <param name="nodeNr">The node number.</param>
    public int GetNodeKind(int nodeNr)
    {
        int kind = nodeKind[nodeNr];
        return kind == SaxonType.WhitespaceText ? SaxonType.Text : kind;
    }

    /// <summary>The name code of a node (prefix code in the top bits, fingerprint below), or -1.</summary>
    /// <param name="nodeNr">The node number.</param>
    public int GetNameCode(int nodeNr) => nameCode[nodeNr];

    /// <summary>The fingerprint of a node's name, or -1 for an unnamed node.</summary>
    /// <param name="nodeNr">The node number.</param>
    public int GetFingerprint(int nodeNr)
    {
        var nc = nameCode[nodeNr];
        return nc == -1 ? -1 : nc & NamePool.FpMask;
    }

    /// <summary>The prefix of an element's name: "" if it has none, null for an unnamed node.</summary>
    /// <param name="nodeNr">The node number.</param>
    public string? GetPrefix(int nodeNr)
    {
        var code = nameCode[nodeNr] >> 20;
        if (code <= 0)
        {
            return code == 0 ? "" : null;
        }
        return prefixPool.GetPrefix(code);
    }

    /// <summary>Makes the index of preceding siblings, if it isn't already made.</summary>
    internal void EnsurePriorIndex()
    {
        var p = prior;
        if (p is null || p.Length < numberOfNodes)
        {
            // bug 3665
            MakePriorIndex();
        }
    }

    private void MakePriorIndex()
    {
        lock (_lock)
        {
            var p = new int[numberOfNodes];
            for (var i = 0; i < numberOfNodes; i++)
            {
                p[i] = -1;
            }
            for (var i = 0; i < numberOfNodes; i++)
            {
                var nextNode = next[i];
                if (nextNode > i)
                {
                    p[nextNode] = i;
                }
            }
            prior = p;
        }
    }

    /// <summary>Adds an attribute to an element.</summary>
    internal void AddAttribute(INodeInfo root, int parent, int nameCode, ISimpleType type, string attValue, int properties)
    {
        EnsureAttributeCapacity(1);
        attParent[numberOfAttributes] = parent;
        attCode[numberOfAttributes] = nameCode;
        this.attValue[numberOfAttributes] = attValue;

        if (!type.Equals(BuiltInAtomicType.UntypedAtomic))
        {
            InitializeAttributeTypeCodes();
        }

        if (attType is not null)
        {
            attType[numberOfAttributes] = type;
        }

        if (alpha[parent] == -1)
        {
            alpha[parent] = numberOfAttributes;
        }

        if (root is TinyDocumentImpl)
        {
            HandleRootTinyDoc(parent, type, nameCode, attValue, properties);
        }

        // Note: IDREF attributes are not indexed at this stage; that happens only if and when
        // the idref() function is called.

        numberOfAttributes++;
    }

    private void HandleRootTinyDoc(int parent, ISimpleType type, int nameCode, string attValue, int properties)
    {
        var isId = false;
        try
        {
            if (ReceiverOption.Contains(properties, ReceiverOption.IsId))
            {
                isId = true;
            }
            else if ((nameCode & NamePool.FpMask) == StandardNames.XmlId)
            {
                isId = true;
            }
            else if (type.IsIdType)
            {
                isId = true;
            }
        }
        catch (MissingComponentException)
        {
            // isId = false;
        }
        if (isId)
        {
            // The attribute is marked as being an ID. But we don't trust it - it might come
            // from a non-validating parser. Before adding it to the index, we check that it
            // really is an ID.

            var id = Whitespace.Trim(attValue);

            // Make an exception to our usual policy of storing the original string value.
            // This is because xml:id processing applies whitespace trimming at an earlier stage
            this.attValue[numberOfAttributes] = id;

            if (NameChecker.IsValidNCName(id))
            {
                var e = GetNode(parent);
                RegisterId(e, id);
            }
            else if (attType is not null)
            {
                attType[numberOfAttributes] = BuiltInAtomicType.UntypedAtomic;
            }
        }
        var isIdref = false;
        try
        {
            if (ReceiverOption.Contains(properties, ReceiverOption.IsIdref))
            {
                isIdref = true;
            }
            else if (ReferenceEquals(type, BuiltInAtomicType.IdRef) || ReferenceEquals(type, BuiltInListType.Idrefs))
            {
                isIdref = true;
            }
            else if (type.IsIdRefType)
            {
                // The attribute has the idref property only if at least one item in its typed
                // value is an IDREF: see Saxon bug 2331
                try
                {
                    var values = type.GetTypedValue(StringView.Of(attValue).Tidy(), null, Configuration.ConversionRules);
                    foreach (var v in values)
                    {
                        if (v.ItemType.IsIdRefType)
                        {
                            isIdref = true;
                            break;
                        }
                    }
                }
                catch (ValidationException)
                {
                    // isIdref = false
                }
            }
        }
        catch (MissingComponentException)
        {
            // isIdref = false
        }
        if (isIdref)
        {
            idRefAttributes ??= [];
            idRefAttributes.Add(numberOfAttributes);
        }
    }

    private void InitializeAttributeTypeCodes()
    {
        if (attType is null)
        {
            // this is the first typed attribute; create an array for the types, and set all
            // previous attributes to untyped
            attType = new ISimpleType[attParent.Length];
            for (var i = 0; i < numberOfAttributes; i++)
            {
                attType[i] = BuiltInAtomicType.UntypedAtomic;
            }
        }
    }

    /// <summary>Marks an attribute as having got its value from a default in a DTD or schema.</summary>
    /// <param name="attNr">The attribute's number.</param>
    public void MarkDefaultedAttribute(int attNr)
    {
        defaultedAttributes ??= [];
        defaultedAttributes.Add(attNr);
    }

    /// <summary>
    /// Whether an attribute got its value from a default in a DTD or schema (recorded only if
    /// <see cref="Configuration.MarkDefaultedAttributes"/> is set).
    /// </summary>
    /// <param name="attNr">The attribute's number.</param>
    public bool IsDefaultedAttribute(int attNr) => defaultedAttributes is not null && defaultedAttributes.Contains(attNr);

    /// <summary>Indexes an element of type xs:ID under its value.</summary>
    /// <param name="root">The root of the tree.</param>
    /// <param name="nodeNr">The element's node number.</param>
    public void IndexIdElement(INodeInfo root, int nodeNr)
    {
        if (root is null)
        {
            throw new ArgumentNullException(nameof(root));
        }
        var id = Whitespace.Trim(TinyParentNodeImpl.GetStringValue(this, nodeNr).Tidy()).ToString();
        if (root.NodeKind == SaxonType.Document && NameChecker.IsValidNCName(id))
        {
            var e = GetNode(nodeNr);
            RegisterId(e, id);
        }
    }

    /// <summary>Whether some element in the tree has <c>xml:space="preserve"</c>.</summary>
    public bool HasXmlSpacePreserveAttribute()
    {
        for (var i = 0; i < numberOfAttributes; i++)
        {
            if ((attCode[i] & NamePool.FpMask) == StandardNames.XmlSpace && attValue[i] == "preserve")
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Sets an element's in-scope namespaces, sharing an equal map already in the tree.</summary>
    internal void AddNamespaces(int parent, NamespaceMap nsMap)
    {
        usesNamespaces = true;
        // reuse existing entry if possible
        for (var i = 0; i < numberOfNamespaces; i++)
        {
            if (namespaceMaps[i].Equals(nsMap))
            {
                beta[parent] = i;
                return;
            }
        }
        EnsureNamespaceCapacity(1);
        namespaceMaps[numberOfNamespaces] = nsMap;
        beta[parent] = numberOfNamespaces;
        numberOfNamespaces++;
    }

    /// <summary>The node with a given number (not an attribute or namespace).</summary>
    /// <param name="nr">The node number.</param>
    /// <exception cref="ArgumentException">The entry is one of the tree's internal entries, not a node.</exception>
    public TinyNodeImpl GetNode(int nr) => (short)nodeKind[nr] switch
    {
        SaxonType.Document => (TinyDocumentImpl)RootNode,
        SaxonType.Element => new TinyElementImpl(this, nr),
        SaxonType.TextualElement => new TinyTextualElement(this, nr),
        SaxonType.Text => new TinyTextImpl(this, nr),
        SaxonType.WhitespaceText => new WhitespaceTextImpl(this, nr),
        SaxonType.Comment => new TinyCommentImpl(this, nr),
        SaxonType.ProcessingInstruction => new TinyProcInstImpl(this, nr),
        SaxonType.ParentPointer => throw new ArgumentException("Attempting to treat a parent pointer as a node"),
        SaxonType.Stopper => throw new ArgumentException("Attempting to treat a stopper entry as a node"),
        _ => throw new InvalidOperationException("Unknown node kind " + nodeKind[nr]),
    };

    INodeInfo INodeVectorTree.GetNode(int nodeNr) => GetNode(nodeNr);

    /// <summary>
    /// The typed value of a node with no type annotation (a document, element, text, comment
    /// or processing instruction), without making the node object.
    /// </summary>
    internal AtomicValue GetAtomizedValueOfUntypedNode(int nodeNr)
    {
        switch ((short)nodeKind[nodeNr])
        {
            case SaxonType.Element:
            case SaxonType.Document:
                {
                    int level = depth[nodeNr];
                    var next = nodeNr + 1;

                    // we optimize two special cases: firstly, where the node has no children, and
                    // secondly, where it has a single text node as a child.

                    if (depth[next] <= level)
                    {
                        return StringValue.ZeroLengthUntyped;
                    }
                    else if (nodeKind[next] == SaxonType.Text && depth[next + 1] <= level)
                    {
                        var length = beta[next];
                        var start = alpha[next];
                        return StringValue.MakeUntypedAtomic(textBuffer.Substring(start, start + length));
                    }
                    else if (nodeKind[next] == SaxonType.WhitespaceText && depth[next + 1] <= level)
                    {
                        return StringValue.MakeUntypedAtomic(new CompressedWhitespace(WhitespaceTextImpl.GetLongValue(this, next)));
                    }

                    // Now handle the general case

                    var sb = new UnicodeBuilder();
                    while (next < numberOfNodes && depth[next] > level)
                    {
                        if (nodeKind[next] == SaxonType.Text)
                        {
                            sb.Accept(TinyTextImpl.GetStringValue(this, next));
                        }
                        else if (nodeKind[next] == SaxonType.WhitespaceText)
                        {
                            WhitespaceTextImpl.AppendStringValue(this, next, sb);
                        }
                        next++;
                    }
                    return sb.ToStringItem(BuiltInAtomicType.UntypedAtomic);
                }
            case SaxonType.Text:
                return new StringValue(TinyTextImpl.GetStringValue(this, nodeNr));
            case SaxonType.WhitespaceText:
                return StringValue.MakeUntypedAtomic(new CompressedWhitespace(WhitespaceTextImpl.GetLongValue(this, nodeNr)));
            case SaxonType.Comment:
            case SaxonType.ProcessingInstruction:
                {
                    var start2 = alpha[nodeNr];
                    var len2 = beta[nodeNr];
                    if (len2 == 0)
                    {
                        return StringValue.ZeroLengthUntyped;
                    }
                    return new StringValue(commentBuffer!.Substring(start2, start2 + len2));
                }
            default:
                throw new InvalidOperationException("Unknown node kind");
        }
    }

    /// <summary>Makes a node for an attribute.</summary>
    internal TinyAttributeImpl GetAttributeNode(int nr) => new(this, nr);

    /// <summary>The fingerprint of an attribute's type annotation (xs:untypedAtomic if it has none).</summary>
    internal int GetAttributeAnnotation(int nr) =>
        attType is null ? StandardNames.XsUntypedAtomic : attType[nr].Fingerprint;

    /// <summary>An attribute's type annotation (xs:untypedAtomic if it has none).</summary>
    internal ISimpleType GetAttributeType(int nr) =>
        attType is null ? BuiltInAtomicType.UntypedAtomic : attType[nr];

    /// <summary>Whether an attribute has the is-id property.</summary>
    /// <param name="nr">The attribute's number.</param>
    public bool IsIdAttribute(int nr)
    {
        try
        {
            return attType is not null && GetAttributeType(nr).IsIdType;
        }
        catch (MissingComponentException)
        {
            return false;
        }
    }

    /// <summary>Whether an attribute has the is-idref property.</summary>
    /// <param name="nr">The attribute's number.</param>
    public bool IsIdrefAttribute(int nr) => idRefAttributes is not null && idRefAttributes.Contains(nr);

    /// <summary>Whether an element has the is-id property.</summary>
    /// <param name="nr">The element's node number.</param>
    public bool IsIdElement(int nr)
    {
        try
        {
            return GetSchemaType(nr).IsIdType && GetTypedValueOfElement(nr).Length == 1;
        }
        catch (Trans.XPathException)
        {
            return false;
        }
    }

    /// <summary>Whether an element has the is-idref property.</summary>
    /// <param name="nr">The element's node number.</param>
    public bool IsIdrefElement(int nr)
    {
        var type = GetSchemaType(nr);
        try
        {
            if (type.IsIdRefType)
            {
                if (ReferenceEquals(type, BuiltInAtomicType.IdRef) || ReferenceEquals(type, BuiltInListType.Idrefs))
                {
                    return true;
                }
                try
                {
                    foreach (var av in GetTypedValueOfElement(nr))
                    {
                        if (av.ItemType.IsIdRefType)
                        {
                            return true;
                        }
                    }
                }
                catch (Trans.XPathException)
                {
                    // no action
                }
            }
        }
        catch (MissingComponentException)
        {
            return false;
        }
        return false;
    }

    /// <summary>
    /// Sets the system identifier of a node and those after it: the external entity it's in,
    /// which isn't necessarily its base URI.
    /// </summary>
    internal void SetSystemId(int seq, string? uri)
    {
        _systemIdMap ??= new SystemIdMap();
        _systemIdMap.SetSystemId(seq, uri ?? "");
    }

    /// <summary>The base URI every node has, or null if they don't all have the same one.</summary>
    internal string? UniformBaseUri
    {
        get => _uniformBaseUri;
        set => _uniformBaseUri = value;
    }

    /// <summary>The system identifier of a node, or null.</summary>
    /// <param name="seq">The node number.</param>
    public string? GetSystemId(int seq) => _systemIdMap?.GetSystemId(seq);

    /// <summary>The root: the document node, or the root element if the tree has no document node.</summary>
    public override INodeInfo RootNode
    {
        get
        {
            if (GetNodeKind(0) == SaxonType.Document)
            {
                return _documentRoot ??= new TinyDocumentImpl(this);
            }
            return GetNode(0);
        }
        set => base.RootNode = value;
    }

    /// <summary>Turns on the keeping of line and column numbers.</summary>
    public void SetLineNumbering()
    {
        _lineNumbers = new int[nodeKind.Length];
        _columnNumbers = new int[nodeKind.Length];
        for (var i = 0; i < _lineNumbers.Length; i++)
        {
            _lineNumbers[i] = -1;
            _columnNumbers[i] = -1;
        }
    }

    /// <summary>Sets a node's line and column numbers, if they're being kept.</summary>
    internal void SetLineNumber(int sequence, int line, int column)
    {
        if (_lineNumbers is not null)
        {
            _lineNumbers[sequence] = line;
            _columnNumbers![sequence] = column;
        }
    }

    /// <summary>
    /// A node's line number: that of the nearest node at or before it that has one, or -1 if
    /// line numbers aren't kept.
    /// </summary>
    /// <param name="sequence">The node number.</param>
    public int GetLineNumber(int sequence)
    {
        if (_lineNumbers is not null)
        {
            // find the nearest preceding node that has a known line number, and return it
            for (var i = sequence; i >= 0; i--)
            {
                var c = _lineNumbers[i];
                if (c > 0)
                {
                    return c;
                }
            }
        }
        return -1;
    }

    /// <summary>
    /// A node's column number: that of the nearest node at or before it that has one, or -1
    /// if column numbers aren't kept.
    /// </summary>
    /// <param name="sequence">The node number.</param>
    public int GetColumnNumber(int sequence)
    {
        if (_columnNumbers is not null)
        {
            // find the nearest preceding node that has a known column number, and return it
            for (var i = sequence; i >= 0; i--)
            {
                var c = _columnNumbers[i];
                if (c > 0)
                {
                    return c;
                }
            }
        }
        return -1;
    }

    /// <summary>Marks an element as nilled.</summary>
    /// <param name="nodeNr">The element's node number.</param>
    public void SetNilled(int nodeNr)
    {
        nilledElements ??= [];
        nilledElements.Add(nodeNr);
    }

    /// <summary>Whether an element is nilled.</summary>
    /// <param name="nodeNr">The element's node number.</param>
    public bool IsNilled(int nodeNr) => nilledElements is not null && nilledElements.Contains(nodeNr);

    /// <summary>
    /// Registers an element under an ID; the first element with an ID keeps it (XPath 5.2.1).
    /// The caller checks the ID is a valid NCName.
    /// </summary>
    internal void RegisterId(INodeInfo e, string id)
    {
        _idTable ??= new Dictionary<string, INodeInfo>(256);
        // the XPath spec (5.2.1) says ignore the second ID if it's not unique
        if (!_idTable.ContainsKey(id))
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
    public override INodeInfo? SelectId(string id, bool getParent)
    {
        if (_idTable is null)
        {
            return null; // no ID values found
        }
        if (!_idTable.TryGetValue(id, out var node))
        {
            return null;
        }
        if (getParent && node.IsId && node.StringValue == id)
        {
            node = (INodeInfo?)node.Parent;
        }
        return node;
    }

    /// <summary>Records an unparsed entity declared in the document's DTD; a missing public identifier is kept as "".</summary>
    internal void SetUnparsedEntity(string name, string uri, string? publicId)
    {
        entityTable ??= new Dictionary<string, string[]>(20);
        entityTable[name] = [uri, publicId ?? string.Empty];
    }

    /// <summary>The names of the unparsed entities declared in the document.</summary>
    public override IEnumerable<string> GetUnparsedEntityNames() =>
        entityTable is null ? [] : entityTable.Keys;

    /// <summary>
    /// An unparsed entity's system identifier and public identifier (which may be null), or
    /// null if there's no entity of that name.
    /// </summary>
    /// <param name="name">The entity's name.</param>
    public override IReadOnlyList<string>? GetUnparsedEntity(string name) =>
        entityTable is not null && entityTable.TryGetValue(name, out var ids) ? ids : null;

    /// <summary>The name pool.</summary>
    public NamePool NamePool => Configuration.NamePool;

    /// <summary>Marks an element as having no parent in the same external entity.</summary>
    /// <param name="nodeNr">The element's node number.</param>
    public void MarkTopWithinEntity(int nodeNr)
    {
        topWithinEntity ??= [];
        topWithinEntity.Add(nodeNr);
    }

    /// <summary>Whether an element has no parent in the same external entity.</summary>
    /// <param name="nodeNr">The element's node number.</param>
    public bool IsTopWithinEntity(int nodeNr) => topWithinEntity is not null && topWithinEntity.Contains(nodeNr);

    /// <summary>Writes the tree's arrays to standard error, for diagnostics.</summary>
    public void DiagnosticDump() => DiagnosticDump(Console.Error);

    /// <summary>Writes the tree's arrays, for diagnostics.</summary>
    /// <param name="output">Where to write them.</param>
    public void DiagnosticDump(TextWriter output)
    {
        if (output is null)
        {
            throw new ArgumentNullException(nameof(output));
        }
        var pool = NamePool;
        output.WriteLine("    node    kind   depth    next   alpha    beta    name    type");
        for (var i = 0; i < numberOfNodes; i++)
        {
            var eqName = "";
            if (nameCode[i] != -1)
            {
                try
                {
                    eqName = pool.GetEQName(nameCode[i]);
                }
                catch (Exception)
                {
                    eqName = "#" + nameCode[1];
                }
            }
            output.WriteLine(N8(i) + N8(nodeKind[i]) + N8(depth[i]) + N8(next[i]) +
                             N8(alpha[i]) + N8(beta[i]) + N8(nameCode[i]) +
                             N8(GetTypeAnnotation(i)) + " " + eqName);
        }
        output.WriteLine("    attr  parent    name    value");
        for (var i = 0; i < numberOfAttributes; i++)
        {
            output.WriteLine(N8(i) + N8(attParent[i]) + N8(attCode[i]) + "    " + attValue[i]);
        }
        output.WriteLine("      ns  parent  prefix     uri");
        for (var i = 0; i < numberOfNamespaces; i++)
        {
            output.WriteLine(N8(i) + "  " + namespaceMaps[i]);
        }
    }

    /// <summary>Writes the arrays of the tree a node is in to standard error, for diagnostics.</summary>
    /// <param name="node">The node.</param>
    public static void DiagnosticDump(INodeInfo node)
    {
        if (node is TinyNodeImpl tiny)
        {
            Console.Error.WriteLine("Tree containing node " + tiny.nodeNr);
            tiny.tree.DiagnosticDump();
        }
        else
        {
            Console.Error.WriteLine("Node is not in a TinyTree");
        }
    }

    private static string N8(int val)
    {
        var s = "        " + val.ToString(CultureInfo.InvariantCulture);
        return s.Substring(s.Length - 8);
    }

    /// <summary>Whether any node has a type annotation other than xs:untyped.</summary>
    public override bool IsTyped => typeArray is not null;

    /// <summary>The number of nodes, not counting attributes and namespaces.</summary>
    public int NumberOfNodes => numberOfNodes;

    /// <summary>The number of attributes.</summary>
    public int NumberOfAttributes => numberOfAttributes;

    /// <summary>Logs the size of the tree: its nodes, characters and attributes.</summary>
    /// <param name="logger">Where to write.</param>
    public void ShowSize(Lib.Logger logger)
    {
        if (logger is null)
        {
            throw new ArgumentNullException(nameof(logger));
        }
        logger.LogInfo("Tree size: " + numberOfNodes + " nodes, " + textBuffer.Length + " characters, " +
                       numberOfAttributes + " attributes");
    }

    /// <summary>The number of distinct namespace maps (Java <c>getNumberOfNamespaces</c>).</summary>
    public int NumberOfNamespaces => numberOfNamespaces;

    /// <summary>The kind of each node, by node number, including the tree's internal kinds.</summary>
    public ReadOnlySpan<byte> NodeKindArray => nodeKind;

    /// <summary>The depth of each node, by node number.</summary>
    public ReadOnlySpan<short> NodeDepthArray => depth;

    /// <summary>The name code of each node, by node number.</summary>
    public ReadOnlySpan<int> NameCodeArray => nameCode;

    /// <summary>The type annotation of each node, by node number; empty if the tree is untyped.</summary>
    public ReadOnlySpan<ISchemaType> TypeArray => typeArray;

    /// <summary>The next-sibling (or, for a last child, parent) pointer of each node, by node number.</summary>
    public ReadOnlySpan<int> NextPointerArray => next;

    /// <summary>
    /// The "alpha" of each node: an element's first attribute, or where a text, comment or
    /// processing instruction's content starts.
    /// </summary>
    public ReadOnlySpan<int> AlphaArray => alpha;

    /// <summary>
    /// The "beta" of each node: an element's namespace map, or the length of a text, comment
    /// or processing instruction's content.
    /// </summary>
    public ReadOnlySpan<int> BetaArray => beta;

    /// <summary>The buffer holding the text of all text nodes.</summary>
    public LargeTextBuffer CharacterBuffer => textBuffer;

    /// <summary>The text of all comments and processing instructions, or null.</summary>
    public UnicodeString? CommentBuffer => commentBuffer;

    /// <summary>The name code of each attribute, by attribute number.</summary>
    public ReadOnlySpan<int> AttributeNameCodeArray => attCode;

    /// <summary>The type annotation of each attribute, by attribute number; empty if no attribute has one.</summary>
    public ReadOnlySpan<ISimpleType> AttributeTypeArray => attType;

    /// <summary>The parent element of each attribute, by attribute number.</summary>
    public ReadOnlySpan<int> AttributeParentArray => attParent;

    /// <summary>The value of each attribute, by attribute number.</summary>
    public ReadOnlySpan<string> AttributeValueArray => attValue;

    /// <summary>The distinct namespace maps, indexed by the "beta" of elements.</summary>
    public ReadOnlySpan<NamespaceMap> NamespaceMaps => namespaceMaps;

    /// <summary>Whether any element declares a namespace (Java <c>isUsesNamespaces</c>).</summary>
    public bool UsesNamespaces => usesNamespaces;

    /// <summary>
    /// An index from local names to the fingerprints of element names with that local name
    /// (usually one), built when first asked for.
    /// </summary>
    public IReadOnlyDictionary<string, HashSet<int>> GetLocalNameIndex()
    {
        lock (_lock)
        {
            if (_localNameIndex is null)
            {
                var index = new Dictionary<string, HashSet<int>>();
                var indexed = new HashSet<int>();
                for (var i = 0; i < numberOfNodes; i++)
                {
                    if ((nodeKind[i] & 0xf) == SaxonType.Element)
                    {
                        var fp = nameCode[i] & NamePool.FpMask;
                        if (indexed.Add(fp))
                        {
                            var local = NamePool.GetLocalName(fp);
                            if (!index.TryGetValue(local, out var existing))
                            {
                                index[local] = [fp];
                            }
                            else
                            {
                                existing.Add(fp);
                            }
                        }
                    }
                }
                _localNameIndex = index;
            }
            return _localNameIndex;
        }
    }
}
