// New in the port: a LINQ to XML node seen as an XDM node, for SaxonCS's
// DocumentBuilder.Wrap(XDocument). Modelled on net/sf/saxon/dom/DOMNodeWrapper.java.
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using System.Xml.Linq;
using Saxon.Om;
using Saxon.Pattern.NodeTest;
using Saxon.Str;
using Saxon.Tree.Iter;
using Saxon.Tree.Util;
using Saxon.Tree.Wrapper;
using Saxon.Type;
using Saxon.Type.GNode;

namespace Saxon.Linq;

/// <summary>
/// A LINQ to XML node (an <see cref="XNode"/> or <see cref="XAttribute"/>) seen as an XDM
/// node. Adjacent <see cref="XText"/> nodes are one text node, whose wrapper wraps the first and
/// knows how many there are. A document type, and whitespace outside the document element, are
/// passed over.
/// </summary>
/// <remarks>
/// LINQ to XML keeps names as namespace and local name, not prefixes: an element's prefix is
/// the one its namespace is declared with in scope, or none where it is the default namespace
/// or isn't declared; an attribute in a namespace that isn't declared has the prefix
/// <c>ns0</c>. There is no DTD, so no attribute is an ID except <c>xml:id</c>.
/// </remarks>
internal class XObjectWrapper : AbstractNodeWrapper, ISiblingCountingNode, ISteppingNode
{
    private readonly XObject _node;
    private int _nodeKind;
    private XObjectWrapper? _parent;     // null means unknown
    private readonly XDocumentWrapper _docWrapper;
    private int _index;            // -1 means unknown

    // The number of adjacent text nodes wrapped by this wrapper. If more than 1, the node is the
    // first of them.
    private int _span = 1;
    private NamespaceBinding[]? _localNamespaces;
    private NamespaceMap? _inScopeNamespaces;

    private XObjectWrapper(XObject node, XDocumentWrapper docWrapper, XObjectWrapper? parent, int index)
    {
        _node = node;
        _parent = parent;
        _index = index;
        _docWrapper = docWrapper;
    }

    internal static XObjectWrapper MakeWrapper(XObject node, XDocumentWrapper docWrapper)
    {
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        if (docWrapper is null)
        {
            throw new ArgumentNullException(nameof(docWrapper));
        }
        return MakeWrapper(node, docWrapper, null, -1);
    }

    private static XObjectWrapper MakeWrapper(XObject node, XDocumentWrapper docWrapper, XObjectWrapper? parent, int index)
    {
        if (node is XDocument && docWrapper.RootWrapper is { } root)
        {
            return root;
        }
        var kind = node switch
        {
            XDocument => SaxonType.Document,
            XElement => SaxonType.Element,
            XAttribute { IsNamespaceDeclaration: false } => SaxonType.Attribute,
            XText => SaxonType.Text,
            XComment => SaxonType.Comment,
            XProcessingInstruction => SaxonType.ProcessingInstruction,
            _ => throw new ArgumentException("Unsupported node type in LINQ to XML tree: " + node.NodeType, nameof(node)),
        };
        if (!ReferenceEquals(node.Document, docWrapper.DocNode) && node is not XDocument)
        {
            throw new ArgumentException("The node isn't in the wrapped document", nameof(node));
        }
        return new XObjectWrapper(node, docWrapper, parent, index) { _nodeKind = kind, _treeInfo = docWrapper };
    }

    /// <summary>The wrapper of the document.</summary>
    public override ITreeInfo TreeInfo => _docWrapper;

    /// <summary>The LINQ to XML node.</summary>
    public override object UnderlyingNode => _node;

    /// <summary>The LINQ to XML node, typed.</summary>
    public XObject UnderlyingXObject => _node;

    /// <inheritdoc/>
    public override int NodeKind => _nodeKind;

    /// <summary>Whether the other wraps the same node.</summary>
    public override bool Equals(object? obj) => obj is XObjectWrapper other && ReferenceEquals(_node, other._node);

    /// <inheritdoc/>
    public override int GetHashCode() => _node.GetHashCode();

    /// <inheritdoc/>
    public override int CompareOrder(IGNode other)
    {
        if (other is ISiblingCountingNode s)
        {
            return Navigator.CompareOrder(this, s);
        }
        // it's presumably a Namespace Node
        return -(other ?? throw new ArgumentNullException(nameof(other))).CompareOrder(this);
    }

    /// <inheritdoc/>
    public override UnicodeString UnicodeStringValue
    {
        get
        {
            lock (_docWrapper.DocNode)
            {
                switch (_node)
                {
                    case XDocument d:
                        return StringView.Of(d.Root?.Value ?? "").Tidy();
                    case XElement e:
                        return StringView.Of(e.Value).Tidy();
                    case XAttribute a:
                        return StringView.Of(a.Value).Tidy();
                    case XText t:
                        if (_span == 1)
                        {
                            return StringView.Of(t.Value).Tidy();
                        }
                        var fsb = new StringBuilder();
                        XNode? textNode = t;
                        for (var i = 0; i < _span; i++)
                        {
                            fsb.Append(((XText)textNode!).Value);
                            textNode = textNode.NextNode;
                        }
                        return StringView.Of(fsb.ToString()).Tidy();
                    case XComment c:
                        return StringView.Of(c.Value).Tidy();
                    case XProcessingInstruction pi:
                        return StringView.Of(pi.Data).Tidy();
                    default:
                        return EmptyUnicodeString.Instance;
                }
            }
        }
    }

    // Nodes that aren't XDM nodes: a document type, and whitespace outside the document element
    private static bool IsPassedOver(XNode node) => node is XDocumentType || (node is XText && node.Parent is null);

    private static bool IsText(XNode node) => node is XText && node.Parent is not null;

    /// <inheritdoc/>
    public override string LocalPart
    {
        get
        {
            lock (_docWrapper.DocNode)
            {
                return _node switch
                {
                    XElement e => e.Name.LocalName,
                    XAttribute a => a.Name.LocalName,
                    XProcessingInstruction pi => pi.Target,
                    _ => "",
                };
            }
        }
    }

    /// <inheritdoc/>
    public override NamespaceUri NamespaceUri
    {
        get
        {
            lock (_docWrapper.DocNode)
            {
                return _node switch
                {
                    XElement e => NamespaceUri.Of(e.Name.NamespaceName),
                    XAttribute a => NamespaceUri.Of(a.Name.NamespaceName),
                    _ => NamespaceUri.Null,
                };
            }
        }
    }

    /// <inheritdoc/>
    public override string Prefix
    {
        get
        {
            lock (_docWrapper.DocNode)
            {
                return _node switch
                {
                    XElement e => ElementPrefix(e),
                    XAttribute a => AttributePrefix(a),
                    _ => "",
                };
            }
        }
    }

    private static string ElementPrefix(XElement e)
    {
        var ns = e.Name.Namespace;
        if (ns == XNamespace.None || e.GetDefaultNamespace() == ns)
        {
            return "";
        }
        return e.GetPrefixOfNamespace(ns) ?? "";
    }

    private static string AttributePrefix(XAttribute a)
    {
        var ns = a.Name.Namespace;
        if (ns == XNamespace.None)
        {
            return "";
        }
        if (ns == XNamespace.Xml)
        {
            return "xml";
        }
        return a.Parent?.GetPrefixOfNamespace(ns) ?? "ns0";
    }

    /// <inheritdoc/>
    public override IGNode? Parent => ParentWrapper;

    ISteppingNode? ISteppingNode.Parent => ParentWrapper;

    private XObjectWrapper? ParentWrapper
    {
        get
        {
            if (_parent is null)
            {
                lock (_docWrapper.DocNode)
                {
                    XObject? p = _node is XDocument ? null : (XObject?)_node.Parent ?? _node.Document;
                    if (p is null)
                    {
                        return null;
                    }
                    _parent = MakeWrapper(p, _docWrapper);
                }
            }
            return _parent;
        }
    }

    /// <inheritdoc/>
    public int SiblingPosition
    {
        get
        {
            if (_index == -1)
            {
                lock (_docWrapper.DocNode)
                {
                    _index = _node switch
                    {
                        XAttribute a => AttributeIndex(a),
                        XNode n and not XDocument => SiblingIndex(n),
                        _ => 0,
                    };
                }
            }
            return _index;
        }
    }

    /// <inheritdoc/>
    protected override ISequenceIterator IterateAttributes(INodePredicate? nodeTest)
    {
        ISequenceIterator iter = new AttributeEnumeration(this);
        if (nodeTest is not null && !ReferenceEquals(nodeTest, AnyGNodeType.Instance))
        {
            iter = Navigator.Filter(iter, nodeTest);
        }
        return iter;
    }

    private static bool IsElementOnly(INodePredicate? predicate) =>
        predicate is not null && Navigator.GetPotentialNodeKinds(predicate).Equals(UType.Element);

    /// <inheritdoc/>
    protected override ISequenceIterator IterateChildren(INodePredicate? nodeTest)
    {
        ISequenceIterator iter = new Navigator.EmptyTextFilter(new ChildEnumeration(this, true, true, IsElementOnly(nodeTest)));
        if (nodeTest is not null && !ReferenceEquals(nodeTest, AnyGNodeType.Instance))
        {
            iter = Navigator.Filter(iter, nodeTest);
        }
        return iter;
    }

    /// <inheritdoc/>
    protected override ISequenceIterator IterateSiblings(INodePredicate? nodeTest, bool forwards)
    {
        ISequenceIterator iter = new Navigator.EmptyTextFilter(new ChildEnumeration(this, false, forwards, IsElementOnly(nodeTest)));
        if (nodeTest is not null && !ReferenceEquals(nodeTest, AnyGNodeType.Instance))
        {
            iter = Navigator.Filter(iter, nodeTest);
        }
        return iter;
    }

    /// <inheritdoc/>
    protected override ISequenceIterator IterateDescendants(INodePredicate? predicate, bool includeSelf) =>
        new SteppingNavigator.DescendantAxisIterator(this, includeSelf, predicate);

    /// <inheritdoc/>
    public override string? GetAttributeValue(NamespaceUri uri, string local)
    {
        lock (_docWrapper.DocNode)
        {
            if (_node is not XElement e)
            {
                return null;
            }
            var a = e.Attribute(XName.Get(local, uri.ToString()));
            return a is null || a.IsNamespaceDeclaration ? null : a.Value;
        }
    }

    /// <inheritdoc/>
    public override INodeInfo Root => _docWrapper.RootNode;

    /// <inheritdoc/>
    public override bool HasChildNodes
    {
        get
        {
            lock (_docWrapper.DocNode)
            {
                if (_node is XContainer c)
                {
                    foreach (var n in c.Nodes())
                    {
                        if (!IsPassedOver(n))
                        {
                            return true;
                        }
                    }
                }
                return false;
            }
        }
    }

    /// <inheritdoc/>
    public override void GenerateId(StringBuilder buffer) => Navigator.AppendSequentialKey(this, buffer, true);

    /// <inheritdoc/>
    public override NamespaceBinding[]? GetDeclaredNamespaces(NamespaceBinding[]? buffer)
    {
        lock (_docWrapper.DocNode)
        {
            if (_node is not XElement e)
            {
                return null;
            }
            if (_localNamespaces is null)
            {
                var bindings = new List<NamespaceBinding>();
                foreach (var a in e.Attributes())
                {
                    if (a.IsNamespaceDeclaration)
                    {
                        bindings.Add(Binding(a));
                    }
                }
                _localNamespaces = bindings.ToArray();
            }
            return _localNamespaces;
        }
    }

    // The position of an attribute among its element's attributes that aren't namespace declarations.
    private static int AttributeIndex(XAttribute attribute)
    {
        var index = 0;
        foreach (var x in attribute.Parent!.Attributes())
        {
            if (x.IsNamespaceDeclaration)
            {
                continue;
            }
            if (x == attribute)
            {
                break;
            }
            index++;
        }
        return index;
    }

    // The number of nodes before a node among its parent's children.
    private static int SiblingIndex(XNode node)
    {
        var index = 0;
        for (var n = node.PreviousNode; n is not null; n = n.PreviousNode)
        {
            index++;
        }
        return index;
    }

    private static NamespaceBinding Binding(XAttribute declaration) =>
        new(declaration.Name.Namespace == XNamespace.None ? "" : declaration.Name.LocalName,
            NamespaceUri.Of(declaration.Value));

    /// <inheritdoc/>
    public override NamespaceMap? AllNamespaces
    {
        get
        {
            if (_node is not XElement elem)
            {
                return null;
            }
            if (_inScopeNamespaces is not null)
            {
                return _inScopeNamespaces;
            }
            lock (_docWrapper.DocNode)
            {
                var parent = ParentWrapper;
                var nsMap = parent is not null && parent.NodeKind == SaxonType.Element
                    ? parent.AllNamespaces!
                    : NamespaceMap.Empty;
                foreach (var att in elem.Attributes())
                {
                    if (att.IsNamespaceDeclaration)
                    {
                        var b = Binding(att);
                        nsMap = nsMap.Bind(b.Prefix, b.NamespaceUri);
                    }
                }
                // As the DOM wrapper does: LINQ to XML trees made in code need not declare the
                // namespaces of their names, so bindings come from the names as well
                foreach (var att in elem.Attributes())
                {
                    if (!att.IsNamespaceDeclaration && att.Name.Namespace != XNamespace.None && att.Name.Namespace != XNamespace.Xml)
                    {
                        var prefix = AttributePrefix(att);
                        if (nsMap.GetNamespaceUri(prefix) is null)
                        {
                            nsMap = nsMap.Put(prefix, NamespaceUri.Of(att.Name.NamespaceName));
                        }
                    }
                }
                if (elem.Name.Namespace != XNamespace.None)
                {
                    var prefix = ElementPrefix(elem);
                    if (nsMap.GetNamespaceUri(prefix) is null)
                    {
                        nsMap = nsMap.Put(prefix, NamespaceUri.Of(elem.Name.NamespaceName));
                    }
                }
                return _inScopeNamespaces = nsMap;
            }
        }
    }

    /// <summary>Whether this is an <c>xml:id</c> attribute.</summary>
    public override bool IsId => _node is XAttribute a && a.Name == XNamespace.Xml + "id";

    /// <inheritdoc/>
    public ISteppingNode? NextSibling
    {
        get
        {
            lock (_docWrapper.DocNode)
            {
                if (_node is not XNode n || _node is XDocument)
                {
                    return null;
                }
                XNode? currNode = n;
                for (var i = 0; i < _span; i++)
                {
                    currNode = currNode!.NextNode;
                }
                while (currNode is not null && IsPassedOver(currNode))
                {
                    currNode = currNode.NextNode;
                }
                if (currNode is null)
                {
                    return null;
                }
                return IsText(currNode) ? SpannedWrapper(currNode) : MakeWrapper(currNode, _docWrapper);
            }
        }
    }

    private XObjectWrapper SpannedWrapper(XNode currNode)
    {
        var thisSpan = 1;
        var currText = currNode.NextNode;
        while (currText is not null && IsText(currText))
        {
            thisSpan++;
            currText = currText.NextNode;
        }
        var spannedText = MakeWrapper(currNode, _docWrapper);
        spannedText._span = thisSpan;
        return spannedText;
    }

    /// <inheritdoc/>
    public ISteppingNode? FirstChild
    {
        get
        {
            lock (_docWrapper.DocNode)
            {
                var currNode = (_node as XContainer)?.FirstNode;
                while (currNode is not null && IsPassedOver(currNode))
                {
                    currNode = currNode.NextNode;
                }
                if (currNode is null)
                {
                    return null;
                }
                return IsText(currNode) ? SpannedWrapper(currNode) : MakeWrapper(currNode, _docWrapper);
            }
        }
    }

    /// <inheritdoc/>
    public ISteppingNode? PreviousSibling
    {
        get
        {
            lock (_docWrapper.DocNode)
            {
                if (_node is not XNode n || _node is XDocument)
                {
                    return null;
                }
                var currNode = n.PreviousNode;
                while (currNode is not null && IsPassedOver(currNode))
                {
                    currNode = currNode.PreviousNode;
                }
                if (currNode is null)
                {
                    return null;
                }
                if (IsText(currNode))
                {
                    var span = 1;
                    while (currNode.PreviousNode is { } prev && IsText(prev))
                    {
                        span++;
                        currNode = prev;
                    }
                    var wrapper = MakeWrapper(currNode, _docWrapper);
                    wrapper._span = span;
                    return wrapper;
                }
                return MakeWrapper(currNode, _docWrapper);
            }
        }
    }

    /// <inheritdoc/>
    public ISteppingNode? GetSuccessorElement(ISteppingNode? anchor, NamespaceUri? uri, string? local)
    {
        var uriStr = uri?.ToString();
        lock (_docWrapper.DocNode)
        {
            if (_node is not XNode start)
            {
                return null;
            }
            var stop = (anchor as XObjectWrapper)?._node as XNode;
            XNode? next = start;
            do
            {
                next = GetSuccessorNode(next!, stop);
            }
            while (next is not null &&
                   !(next is XElement e &&
                     (local is null || local == e.Name.LocalName) &&
                     (uri is null || uriStr == e.Name.NamespaceName)));
            return next is null ? null : MakeWrapper(next, _docWrapper);
        }
    }

    private static XNode? GetSuccessorNode(XNode start, XNode? anchor)
    {
        if (start is XContainer { FirstNode: { } first })
        {
            return first;
        }
        if (anchor is not null && ReferenceEquals(start, anchor))
        {
            return null;
        }
        var p = start;
        while (true)
        {
            var s = p.NextNode;
            if (s is not null)
            {
                return s;
            }
            p = (XNode?)p.Parent ?? (p is XDocument ? null : p.Document);
            if (p is null || p is XDocument || (anchor is not null && ReferenceEquals(p, anchor)))
            {
                return null;
            }
        }
    }

    private sealed class AttributeEnumeration : ILookaheadIterator
    {
        private readonly List<XAttribute> _attList = [];
        private int _ix;
        private readonly XObjectWrapper _start;

        public AttributeEnumeration(XObjectWrapper start)
        {
            lock (start._docWrapper.DocNode)
            {
                _start = start;
                if (start._node is XElement e)
                {
                    foreach (var a in e.Attributes())
                    {
                        if (!a.IsNamespaceDeclaration)
                        {
                            _attList.Add(a);
                        }
                    }
                }
            }
        }

        public bool SupportsHasNext => true;

        public bool HasNext => _ix < _attList.Count;

        public IItem? Next()
        {
            if (_ix >= _attList.Count)
            {
                return null;
            }
            var current = MakeWrapper(_attList[_ix], _start._docWrapper, _start, _ix);
            _ix++;
            return current;
        }

        public void Dispose()
        {
        }
    }

    // As the DOM wrapper's: the children of the parent are listed when the iterator is made
    private sealed class ChildEnumeration : ILookaheadIterator
    {
        private readonly XObjectWrapper _start;
        private readonly XObjectWrapper _commonParent;
        private readonly bool _forwards;
        private readonly bool _elementsOnly;
        private readonly XNode[] _childNodes;
        private int _ix;
        private int _currentSpan;

        public ChildEnumeration(XObjectWrapper start, bool downwards, bool forwards, bool elementsOnly)
        {
            lock (start._docWrapper.DocNode)
            {
                _start = start;
                _forwards = forwards;
                _elementsOnly = elementsOnly;
                _currentSpan = 1;
                _commonParent = downwards ? start : start.ParentWrapper!;
                _childNodes = _commonParent._node is XContainer c ? [.. c.Nodes()] : [];
                if (downwards)
                {
                    _ix = forwards ? -1 : _childNodes.Length;
                }
                else
                {
                    _ix = start.SiblingPosition;
                    _currentSpan = start._span;
                }
            }
        }

        private int SkipPrecedingTextNodes(int ix)
        {
            var count = 0;
            while (ix >= count && IsText(_childNodes[ix - count]))
            {
                count++;
            }
            return count == 0 ? 1 : count;
        }

        private int SkipFollowingTextNodes(int ix)
        {
            var count = 0;
            var pos = ix;
            while (pos < _childNodes.Length && IsText(_childNodes[pos]))
            {
                pos++;
                count++;
            }
            return count == 0 ? 1 : count;
        }

        public bool SupportsHasNext => true;

        public bool HasNext
        {
            get
            {
                var ix = _ix;
                var span = _currentSpan;
                return Advance(ref ix, ref span) is not null;
            }
        }

        public IItem? Next()
        {
            lock (_start._docWrapper.DocNode)
            {
                var node = Advance(ref _ix, ref _currentSpan);
                if (node is null)
                {
                    return null;
                }
                var wrapper = MakeWrapper(node, _start._docWrapper, _commonParent, _ix);
                wrapper._span = _currentSpan;
                return wrapper;
            }
        }

        private XNode? Advance(ref int ix, ref int currentSpan)
        {
            while (true)
            {
                if (_forwards)
                {
                    ix += currentSpan;
                    if (ix >= _childNodes.Length)
                    {
                        ix = _childNodes.Length;
                        currentSpan = 0;
                        return null;
                    }
                    currentSpan = SkipFollowingTextNodes(ix);
                }
                else
                {
                    ix--;
                    if (ix < 0)
                    {
                        ix = 0;
                        currentSpan = 0;
                        return null;
                    }
                    currentSpan = SkipPrecedingTextNodes(ix);
                    ix -= currentSpan - 1;
                }
                var current = _childNodes[ix];
                if (IsPassedOver(current) || (_elementsOnly && current is not XElement))
                {
                    continue;
                }
                return current;
            }
        }

        public void Dispose()
        {
        }
    }
}
