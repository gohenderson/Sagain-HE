// Ported from net/sf/saxon/tree/linked/LinkedTreeBuilder.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Api;
using Saxon.Event;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Str;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Tree.Linked;

/// <summary>
/// Builds a linked tree from a stream of receiver events. A tree that starts with an element
/// rather than a document gets a hidden (imaginary) document node. (Java <c>LinkedTreeBuilder</c>.)
/// </summary>
/// <remarks>
/// Java's <c>open()</c> also took the system identifier from a <c>LocationCopier</c> in the
/// pipeline when copying with event locations; that class isn't ported yet, so that step is
/// left out (as in <see cref="Tiny.TinyBuilder"/>).
/// </remarks>
public class LinkedTreeBuilder : Builder
{
    private readonly Stack<NamespaceMap> _namespaceStack = new();
    private ParentNodeImpl? _currentNode;
    private INodeFactory _nodeFactory;
    private int[] _size = new int[100]; // stack of number of children for each open node
    private int _depth;
    private List<NodeImpl[]>? _arrays = new(20); // reusable arrays for creating nodes
    private int _nextNodeNumber = 1;

    /// <summary>A builder for a pipeline.</summary>
    /// <param name="pipe">The pipeline.</param>
    public LinkedTreeBuilder(PipelineConfiguration pipe)
        : base(pipe)
    {
        _nodeFactory = DefaultNodeFactory.Instance;
    }

    /// <summary>A builder for a pipeline, for a tree of a given durability.</summary>
    /// <param name="pipe">The pipeline.</param>
    /// <param name="durability">How long the tree is expected to last (mutable trees can be changed).</param>
    public LinkedTreeBuilder(PipelineConfiguration pipe, Durability durability)
        : base(pipe)
    {
        base.Durability = durability;
        _nodeFactory = DefaultNodeFactory.Instance;
    }

    /// <inheritdoc/>
    protected override string TreeKind => "linked";

    /// <summary>How long the tree is expected to last; a mutable tree stays mutable.</summary>
    public override Durability Durability
    {
        get => base.Durability;
        set
        {
            if (base.Durability != Durability.Mutable)
            {
                base.Durability = value; // TODO: mutability and durability should be orthogonal
            }
        }
    }

    /// <summary>
    /// The root of the tree built: the document node, or, for a tree with a hidden document
    /// node, its element.
    /// </summary>
    public override INodeInfo? CurrentRoot
    {
        get
        {
            var physicalRoot = base.CurrentRoot;
            if (physicalRoot is DocumentImpl doc && doc.IsImaginary)
            {
                return doc.DocumentElement;
            }
            return physicalRoot;
        }
        protected set => base.CurrentRoot = value;
    }

    /// <summary>Clears the builder so it can build another tree.</summary>
    public override void Reset()
    {
        base.Reset();
        _currentNode = null;
        _nodeFactory = DefaultNodeFactory.Instance;
        _depth = 0;
        AllocateSequenceNumbers = true;
        _nextNodeNumber = 1;
    }

    /// <summary>
    /// Whether elements get sequence numbers (true by default): nodes made to be inserted into
    /// an existing tree get none.
    /// </summary>
    public bool AllocateSequenceNumbers { get; set; } = true;

    /// <summary>The factory that makes the element and text nodes.</summary>
    public INodeFactory NodeFactory
    {
        get => _nodeFactory;
        set => _nodeFactory = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Starts building.</summary>
    public override void Open()
    {
        Started = true;
        _depth = 0;
        _size[_depth] = 0;
        _arrays ??= new List<NodeImpl[]>(20);
        base.Open();
    }

    /// <summary>Starts the document node.</summary>
    /// <param name="properties">Not used.</param>
    public override void StartDocument(int properties)
    {
        var doc = new DocumentImpl();
        doc.SetMutable(Durability == Durability.Mutable);
        base.CurrentRoot = doc;
        doc.SystemId = SystemId;
        doc.SetBaseUri(BaseUri);
        doc.SetConfiguration(Config);
        _currentNode = doc;
        _depth = 0;
        _size[_depth] = 0;
        _arrays ??= new List<NodeImpl[]>(20);
        doc.RawSequenceNumber = 0;
        if (LineNumbering)
        {
            doc.SetLineNumbering();
        }
    }

    /// <summary>Ends the document node.</summary>
    public override void EndDocument() => _currentNode!.Compact(_size[_depth]);

    /// <summary>Ends building.</summary>
    public override void Close()
    {
        if (_currentNode is null)
        {
            return; // can be called twice on an error path
        }
        _currentNode.Compact(_size[_depth]);
        _currentNode = null;

        // we're not going to use this Builder again so give the garbage collector
        // something to play with
        _arrays = null;

        base.Close();
        _nodeFactory = DefaultNodeFactory.Instance;
    }

    /// <summary>Starts an element; a tree with no document node so far gets a hidden one.</summary>
    /// <param name="elemName">The element's name.</param>
    /// <param name="type">Its type annotation.</param>
    /// <param name="attributes">Its attributes.</param>
    /// <param name="namespaces">Its in-scope namespaces.</param>
    /// <param name="location">Where it is in the source.</param>
    /// <param name="properties">Receiver options.</param>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        if (attributes is null)
        {
            throw new ArgumentNullException(nameof(attributes));
        }
        if (location is null)
        {
            throw new ArgumentNullException(nameof(location));
        }
        if (_currentNode is null)
        {
            StartDocument(ReceiverOption.None);
            ((DocumentImpl)base.CurrentRoot!).IsImaginary = true;
        }
        var isNilled = ReceiverOption.Contains(properties, ReceiverOption.NilledElement);

        _namespaceStack.Push(namespaces);

        var isTopWithinEntity = (properties & ReceiverOption.TopInEntity) != 0;

        var xmlId = attributes.Get(NamespaceUri.Xml, "id");
        if (xmlId is not null && Whitespace.ContainsWhitespace(StringTool.CodePoints(xmlId.Value)))
        {
            attributes = attributes.Put(new AttributeInfo(xmlId.NodeName, xmlId.Type,
                Whitespace.Trim(xmlId.Value), xmlId.Location, xmlId.Properties));
        }

        if (location.SystemId is null)
        {
            location = new Loc(SystemId, location.LineNumber, location.ColumnNumber);
        }

        var elem = _nodeFactory.MakeElementNode(_currentNode!, elemName, type, isNilled, attributes,
            _namespaceStack.Peek(), PipelineConfiguration, location,
            AllocateSequenceNumbers ? _nextNodeNumber++ : -1);

        // the initial array used for pointing to children will be discarded when the exact
        // number of children in known. Therefore, it can be reused. So we allocate an initial
        // array from a pool of reusable arrays. A nesting depth of >20 is so rare that we don't
        // bother.

        while (_depth >= _arrays!.Count)
        {
            _arrays.Add(new NodeImpl[20]);
        }
        elem.SetChildren(_arrays[_depth]);

        _currentNode!.AddChild(elem, _size[_depth]++);
        if (_depth >= _size.Length - 1)
        {
            Array.Resize(ref _size, _size.Length * 2);
        }
        _size[++_depth] = 0;

        if (_currentNode is DocumentImpl doc)
        {
            doc.SetDocumentElement(elem);
        }

        if (isTopWithinEntity)
        {
            _currentNode.PhysicalRoot!.MarkTopWithinEntity(elem);
        }

        _currentNode = elem;
    }

    /// <summary>Ends an element.</summary>
    public override void EndElement()
    {
        _currentNode!.Compact(_size[_depth]);
        _depth--;
        _currentNode = (ParentNodeImpl?)_currentNode.Parent;
        _namespaceStack.Pop();
    }

    /// <summary>Adds text: appended to a text node just before, if there is one.</summary>
    /// <param name="chars">The text.</param>
    /// <param name="location">Where it is in the source.</param>
    /// <param name="properties">Receiver options.</param>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if (chars is null)
        {
            throw new ArgumentNullException(nameof(chars));
        }
        if (!chars.IsEmpty)
        {
            var t = chars.Tidy();
            var prev = _currentNode!.GetNthChild(_size[_depth] - 1);
            if (prev is TextImpl text)
            {
                text.AppendStringValue(t);
            }
            else
            {
                var n = _nodeFactory.MakeTextNode(_currentNode, t);
                _currentNode.AddChild(n, _size[_depth]++);
                if (LineNumbering)
                {
                    n.SetLocation(location);
                }
            }
        }
    }

    /// <summary>Adds a processing instruction.</summary>
    /// <param name="name">Its target.</param>
    /// <param name="data">Its data.</param>
    /// <param name="location">Where it is in the source.</param>
    /// <param name="properties">Receiver options.</param>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        if (data is null)
        {
            throw new ArgumentNullException(nameof(data));
        }
        if (location is null)
        {
            throw new ArgumentNullException(nameof(location));
        }
        var pi = new ProcInstImpl(name, data.Tidy());
        _currentNode!.AddChild(pi, _size[_depth]++);
        pi.SetLocation(location.SystemId, location.LineNumber, location.ColumnNumber);
    }

    /// <summary>Adds a comment.</summary>
    /// <param name="content">Its text.</param>
    /// <param name="location">Where it is in the source.</param>
    /// <param name="properties">Receiver options.</param>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
        if (content is null)
        {
            throw new ArgumentNullException(nameof(content));
        }
        if (location is null)
        {
            throw new ArgumentNullException(nameof(location));
        }
        var comment = new CommentImpl(content.Tidy());
        _currentNode!.AddChild(comment, _size[_depth]++);
        comment.SetLocation(location.SystemId, location.LineNumber, location.ColumnNumber);
    }

    /// <summary>The document or element now open (the parent of the next node), or null.</summary>
    public ParentNodeImpl? CurrentParentNode => _currentNode;

    /// <summary>The last node added to the open document or element, or null.</summary>
    /// <remarks>
    /// The Java takes the open node's last child, which while it is being built is the last
    /// slot of its children array, not the last child added, so it is null (and
    /// <see cref="LinkedBuilderMonitor"/> marks no text, comment or processing instruction):
    /// SAXON-BUGS.md, bug 78.
    /// </remarks>
    public NodeImpl? CurrentLeafNode => _currentNode!.GetNthChild(_size[_depth] - 1);

    /// <summary>Adds an existing element (with its subtree) as the next child of the open node.</summary>
    /// <param name="element">The element.</param>
    public void GraftElement(ElementImpl element) => _currentNode!.AddChild(element, _size[_depth]++);

    /// <summary>Records an unparsed entity; the first declaration of a name wins.</summary>
    /// <param name="name">The entity's name.</param>
    /// <param name="systemId">Its system identifier.</param>
    /// <param name="publicId">Its public identifier, or null.</param>
    public override void SetUnparsedEntity(string name, string systemId, string? publicId)
    {
        var doc = (DocumentImpl)base.CurrentRoot!;
        if (doc.GetUnparsedEntity(name) is null)
        {
            // bug 2187
            doc.SetUnparsedEntity(name, systemId, publicId);
        }
    }

    /// <summary>A monitor to put in front of this builder to find the nodes it makes.</summary>
    public override BuilderMonitor GetBuilderMonitor() => new LinkedBuilderMonitor(this);

    // The node factory used when none is set: it makes plain elements and text nodes.
    private sealed class DefaultNodeFactory : INodeFactory
    {
        public static DefaultNodeFactory Instance { get; } = new();

        public ElementImpl MakeElementNode(INodeInfo parent, INodeName nodeName, ISchemaType elementType,
            bool isNilled, IAttributeMap attlist, NamespaceMap namespaces, PipelineConfiguration pipe,
            ILocation locationId, int sequenceNumber)
        {
            var e = new ElementImpl();
            e.SetNamespaceMap(namespaces);
            e.Initialize(nodeName, elementType, attlist, parent, sequenceNumber);
            if (isNilled)
            {
                e.SetNilled();
            }
            if (!ReferenceEquals(locationId, Loc.None) && sequenceNumber >= 0)
            {
                var baseUri = locationId.SystemId;
                var lineNumber = locationId.LineNumber;
                var columnNumber = locationId.ColumnNumber;
                e.SetLocation(baseUri, lineNumber, columnNumber);
            }
            return e;
        }

        public TextImpl MakeTextNode(INodeInfo parent, UnicodeString content) => new(content);
    }
}
