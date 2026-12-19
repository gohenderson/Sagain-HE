// Ported from net/sf/saxon/dom/DOMNodeWrapper.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using System.Xml;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Str;
using Sagain.Tree.Iter;
using Sagain.Tree.Util;
using Sagain.Tree.Wrapper;
using Sagain.Type;
using Sagain.Type.GNode;

namespace Sagain.Dom;

/// <summary>
/// A node of a System.Xml DOM (<see cref="XmlNode"/>) seen as an XDM node. Adjacent text and
/// CDATA nodes are one text node, whose wrapper wraps the first and knows how many there are.
/// The DOM isn't copied, so changes to it show; it must not be changed while a query or
/// transformation reads it. (Java <c>DOMNodeWrapper</c>, over the W3C DOM.)
/// </summary>
/// <remarks>
/// .NET's DOM has node kinds the W3C DOM hasn't: an <see cref="XmlDeclaration"/> is passed
/// over as a document type is, <see cref="XmlWhitespace"/> and
/// <see cref="XmlSignificantWhitespace"/> are text, and whitespace outside the document element
/// is passed over, as a parser doesn't report it. Nodes are the same if they wrap the same DOM
/// node, and their order comes from their positions among their siblings (the Java's DOM level 2
/// order: .NET's DOM has no <c>compareDocumentPosition</c>).
/// </remarks>
internal class DomNodeWrapper : AbstractNodeWrapper, ISiblingCountingNode, ISteppingNode
{
    private readonly XmlNode _node;
    private int _nodeKind;
    private DomNodeWrapper? _parent;     // null means unknown
    private readonly DocumentWrapper _docWrapper;
    private int _index;            // -1 means unknown

    // The number of adjacent text nodes wrapped by this wrapper. If more than 1, the node is the
    // first of them.
    private int _span = 1;
    private NamespaceBinding[]? _localNamespaces;
    private NamespaceMap? _inScopeNamespaces;

    private DomNodeWrapper(XmlNode node, DocumentWrapper docWrapper, DomNodeWrapper? parent, int index)
    {
        _node = node;
        _parent = parent;
        _index = index;
        _docWrapper = docWrapper;
    }

    /// <summary>Wraps a DOM node of a document.</summary>
    /// <param name="node">The node.</param>
    /// <param name="docWrapper">The wrapper of its document.</param>
    /// <returns>The wrapper.</returns>
    internal static DomNodeWrapper MakeWrapper(XmlNode node, DocumentWrapper docWrapper)
    {
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node), "NodeWrapper#makeWrapper: Node must not be null");
        }
        if (docWrapper is null)
        {
            throw new ArgumentNullException(nameof(docWrapper), "NodeWrapper#makeWrapper: DocumentWrapper must not be null");
        }
        return MakeWrapper(node, docWrapper, null, -1);
    }

    private static DomNodeWrapper MakeWrapper(XmlNode node, DocumentWrapper docWrapper, DomNodeWrapper? parent, int index)
    {
        DomNodeWrapper wrapper;
        switch (node.NodeType)
        {
            case XmlNodeType.Document:
            case XmlNodeType.DocumentFragment:
                wrapper = docWrapper.RootWrapper ?? new DomNodeWrapper(node, docWrapper, parent, index)
                {
                    _nodeKind = SaxonType.Document,
                };
                break;
            case XmlNodeType.Element:
                wrapper = new DomNodeWrapper(node, docWrapper, parent, index) { _nodeKind = SaxonType.Element };
                break;
            case XmlNodeType.Attribute:
                wrapper = new DomNodeWrapper(node, docWrapper, parent, index) { _nodeKind = SaxonType.Attribute };
                break;
            case XmlNodeType.Text:
            case XmlNodeType.CDATA:
            case XmlNodeType.Whitespace:
            case XmlNodeType.SignificantWhitespace:
                wrapper = new DomNodeWrapper(node, docWrapper, parent, index) { _nodeKind = SaxonType.Text };
                break;
            case XmlNodeType.Comment:
                wrapper = new DomNodeWrapper(node, docWrapper, parent, index) { _nodeKind = SaxonType.Comment };
                break;
            case XmlNodeType.ProcessingInstruction:
                wrapper = new DomNodeWrapper(node, docWrapper, parent, index) { _nodeKind = SaxonType.ProcessingInstruction };
                break;
            case XmlNodeType.EntityReference:
                throw new InvalidOperationException("DOM contains entity reference nodes, which Saxon does not support. The DOM should be built with entity references expanded");
            default:
                throw new ArgumentException("Unsupported node type in DOM! " + node.NodeType + " instance " + node, nameof(node));
        }
        wrapper._treeInfo = docWrapper;
        return wrapper;
    }

    /// <summary>The wrapper of the document.</summary>
    public override ITreeInfo TreeInfo => _docWrapper;

    /// <summary>The DOM node.</summary>
    public override object UnderlyingNode => _node;

    /// <summary>The DOM node, typed.</summary>
    public XmlNode UnderlyingXmlNode => _node;

    /// <inheritdoc/>
    public override int NodeKind => _nodeKind;

    /// <summary>Whether the other wraps the same DOM node.</summary>
    public override bool Equals(object? obj)
    {
        if (obj is not DomNodeWrapper other)
        {
            return false;
        }
        return ReferenceEquals(_node, other._node);
    }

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
                switch (_nodeKind)
                {
                    case SaxonType.Document:
                    case SaxonType.Element:
                        var sb1 = new UnicodeBuilder();
                        ExpandStringValue(_node.ChildNodes, sb1);
                        return sb1.ToUnicodeString();
                    case SaxonType.Attribute:
                        return EmptyIfNull(((XmlAttribute)_node).Value).Tidy();
                    case SaxonType.Text:
                        if (_span == 1)
                        {
                            return EmptyIfNull(_node.Value).Tidy();
                        }
                        var fsb = new UnicodeBuilder();
                        XmlNode? textNode = _node;
                        for (var i = 0; i < _span; i++)
                        {
                            fsb.Accept(EmptyIfNull(textNode!.Value));
                            textNode = textNode.NextSibling;
                        }
                        return fsb.ToUnicodeString();
                    case SaxonType.Comment:
                    case SaxonType.ProcessingInstruction:
                        return EmptyIfNull(_node.Value).Tidy();
                    default:
                        return EmptyUnicodeString.Instance;
                }
            }
        }
    }

    private static UnicodeString EmptyIfNull(string? s) => s is null ? EmptyUnicodeString.Instance : StringView.Of(s);

    /// <summary>Appends the string values of the nodes in a list to a buffer.</summary>
    /// <param name="list">The nodes.</param>
    /// <param name="sb">The buffer.</param>
    public static void ExpandStringValue(XmlNodeList list, UnicodeBuilder sb)
    {
        if (list is null)
        {
            throw new ArgumentNullException(nameof(list));
        }
        if (sb is null)
        {
            throw new ArgumentNullException(nameof(sb));
        }
        var len = list.Count;
        for (var i = 0; i < len; i++)
        {
            var child = list[i]!;
            switch (child.NodeType)
            {
                case XmlNodeType.Element:
                    ExpandStringValue(child.ChildNodes, sb);
                    break;
                case XmlNodeType.Comment:
                case XmlNodeType.ProcessingInstruction:
                case XmlNodeType.DocumentType:
                case XmlNodeType.XmlDeclaration:
                    break;
                default:
                    if (!IsPassedOver(child))
                    {
                        sb.Accept(EmptyIfNull(child.Value));
                    }
                    break;
            }
        }
    }

    // DOM nodes that aren't XDM nodes: a document type and an XML declaration, and the
    // whitespace .NET keeps outside the document element
    private static bool IsPassedOver(XmlNode node) => node.NodeType switch
    {
        XmlNodeType.DocumentType or XmlNodeType.XmlDeclaration => true,
        XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace =>
            node.ParentNode is XmlDocument,
        _ => false,
    };

    private static bool IsText(XmlNode node) => node.NodeType switch
    {
        XmlNodeType.Text or XmlNodeType.CDATA => true,
        XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace => !IsPassedOver(node),
        _ => false,
    };

    /// <inheritdoc/>
    public override string LocalPart
    {
        get
        {
            lock (_docWrapper.DocNode)
            {
                return NodeKind switch
                {
                    SaxonType.Element or SaxonType.Attribute => GetLocalName(_node),
                    SaxonType.ProcessingInstruction => _node.Name,
                    _ => "",
                };
            }
        }
    }

    /// <summary>The local name of an element or attribute.</summary>
    /// <param name="node">The node.</param>
    /// <returns>Its local name.</returns>
    public static string GetLocalName(XmlNode node)
    {
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        var s = node.LocalName;
        if (string.IsNullOrEmpty(s))
        {
            var n = node.Name;
            var colon = n.IndexOf(':');
            return colon >= 0 ? n.Substring(colon + 1) : n;
        }
        return s;
    }

    /// <inheritdoc/>
    public override NamespaceUri NamespaceUri
    {
        get
        {
            lock (_docWrapper.DocNode)
            {
                if (_nodeKind == SaxonType.Element)
                {
                    return NamespaceUri.Of(GetElementUri((XmlElement)_node));
                }
                if (_nodeKind == SaxonType.Attribute)
                {
                    return NamespaceUri.Of(GetAttributeUri((XmlAttribute)_node));
                }
                return NamespaceUri.Null;
            }
        }
    }

    // .NET's DOM gives an empty namespace URI where the W3C DOM gives null: for a name in no
    // namespace, and for a name made without one. As in the Java, a declaration is then
    // looked for.
    private static string GetElementUri(XmlElement element)
    {
        var uri = element.NamespaceURI;
        if (uri.Length != 0)
        {
            return uri;
        }
        // Otherwise we have to work it out the hard way...
        var displayName = element.Name;
        var colon = displayName.IndexOf(':');
        var attName = colon < 0 ? "xmlns" : "xmlns:" + displayName.Substring(0, colon);
        if (attName == "xmlns:xml")
        {
            return Lib.NamespaceConstant.Xml;
        }
        XmlNode? node = element;
        do
        {
            if (((XmlElement)node).HasAttribute(attName))
            {
                return ((XmlElement)node).GetAttribute(attName);
            }
            node = node.ParentNode;
        }
        while (node is not null && node.NodeType == XmlNodeType.Element);
        if (colon < 0)
        {
            return "";
        }
        throw new InvalidOperationException("Undeclared namespace prefix in element name " + displayName + " in DOM input");
    }

    private static string GetAttributeUri(XmlAttribute attr)
    {
        var uri = attr.NamespaceURI;
        if (uri.Length != 0)
        {
            return uri;
        }
        // Otherwise we have to work it out the hard way...
        var displayName = attr.Name;
        var colon = displayName.IndexOf(':');
        if (colon < 0)
        {
            return "";
        }
        var attName = "xmlns:" + displayName.Substring(0, colon);
        if (attName == "xmlns:xml")
        {
            return Lib.NamespaceConstant.Xml;
        }
        XmlNode? node = attr.OwnerElement;
        do
        {
            if (((XmlElement)node!).HasAttribute(attName))
            {
                return ((XmlElement)node).GetAttribute(attName);
            }
            node = node.ParentNode;
        }
        while (node is not null && node.NodeType == XmlNodeType.Element);
        throw new InvalidOperationException("Undeclared namespace prefix in attribute name " + displayName + " in DOM input");
    }

    /// <inheritdoc/>
    public override string Prefix
    {
        get
        {
            lock (_docWrapper.DocNode)
            {
                var kind = NodeKind;
                if (kind == SaxonType.Element || kind == SaxonType.Attribute)
                {
                    var name = _node.Name;
                    var colon = name.IndexOf(':');
                    return colon < 0 ? "" : name.Substring(0, colon);
                }
                return "";
            }
        }
    }

    /// <inheritdoc/>
    public override string DisplayName
    {
        get
        {
            switch (_nodeKind)
            {
                case SaxonType.Element:
                case SaxonType.Attribute:
                case SaxonType.ProcessingInstruction:
                    lock (_docWrapper.DocNode)
                    {
                        return _node.Name;
                    }
                default:
                    return "";
            }
        }
    }

    /// <inheritdoc/>
    public override IGNode? Parent => ParentWrapper;

    ISteppingNode? ISteppingNode.Parent => ParentWrapper;

    private DomNodeWrapper? ParentWrapper
    {
        get
        {
            if (_parent is null)
            {
                lock (_docWrapper.DocNode)
                {
                    if (NodeKind == SaxonType.Attribute)
                    {
                        _parent = MakeWrapper(((XmlAttribute)_node).OwnerElement!, _docWrapper);
                    }
                    else
                    {
                        var p = _node.ParentNode;
                        if (p is null)
                        {
                            return null;
                        }
                        _parent = MakeWrapper(p, _docWrapper);
                    }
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
                    int ix;
                    switch (_nodeKind)
                    {
                        case SaxonType.Element:
                        case SaxonType.Text:
                        case SaxonType.Comment:
                        case SaxonType.ProcessingInstruction:
                            ix = 0;
                            var start = _node;
                            while (true)
                            {
                                start = start.PreviousSibling;
                                if (start is null)
                                {
                                    _index = ix;
                                    return ix;
                                }
                                ix++;
                            }
                        case SaxonType.Attribute:
                            ix = 0;
                            var iter = ParentWrapper!.IterateAttributeAxis(AnyGNode.Instance);
                            while (true)
                            {
                                var n = (INodeInfo?)iter.Next();
                                if (n is null || Navigator.HaveSameName(this, n))
                                {
                                    _index = ix;
                                    return ix;
                                }
                                ix++;
                            }
                        case SaxonType.Namespace:
                            ix = 0;
                            iter = ParentWrapper!.IterateNamespaceAxis(AnyGNode.Instance);
                            while (true)
                            {
                                var n = (INodeInfo?)iter.Next();
                                if (n is null || Navigator.HaveSameName(this, n))
                                {
                                    _index = ix;
                                    return ix;
                                }
                                ix++;
                            }
                        default:
                            _index = 0;
                            return _index;
                    }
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
        var elementOnly = nodeTest is not null && IsElementOnly(nodeTest);
        ISequenceIterator iter = new Navigator.EmptyTextFilter(new ChildEnumeration(this, true, true, elementOnly));
        if (nodeTest is not null && !ReferenceEquals(nodeTest, AnyGNodeType.Instance))
        {
            iter = Navigator.Filter(iter, nodeTest);
        }
        return iter;
    }

    /// <inheritdoc/>
    protected override ISequenceIterator IterateSiblings(INodePredicate? nodeTest, bool forwards)
    {
        var elementOnly = IsElementOnly(nodeTest);
        ISequenceIterator iter = new Navigator.EmptyTextFilter(new ChildEnumeration(this, false, forwards, elementOnly));
        if (!ReferenceEquals(nodeTest, AnyGNodeType.Instance))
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
        var test = NamedXNodeType.Make(SaxonType.Attribute, uri, local, Configuration);
        var iterator = IterateAttributeAxis(test);
        return iterator.Next() is INodeInfo attribute ? attribute.StringValue : null;
    }

    /// <inheritdoc/>
    public override INodeInfo Root => _docWrapper.RootNode;

    /// <inheritdoc/>
    public override bool HasChildNodes
    {
        get
        {
            // An attribute node has child text nodes
            lock (_docWrapper.DocNode)
            {
                return _node.NodeType != XmlNodeType.Attribute && _node.HasChildNodes;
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
            if (_node.NodeType != XmlNodeType.Element)
            {
                return null;
            }
            if (_localNamespaces is not null)
            {
                return _localNamespaces;
            }
            var atts = _node.Attributes;
            if (atts is null)
            {
                _localNamespaces = [];
                return _localNamespaces;
            }
            var result = new List<NamespaceBinding>();
            foreach (XmlAttribute att in atts)
            {
                var attName = att.Name;
                if (attName == "xmlns")
                {
                    result.Add(new NamespaceBinding("", NamespaceUri.Of(att.Value)));
                }
                else if (attName.StartsWith("xmlns:", StringComparison.Ordinal))
                {
                    result.Add(new NamespaceBinding(attName.Substring(6), NamespaceUri.Of(att.Value)));
                }
            }
            _localNamespaces = [.. result];
            return _localNamespaces;
        }
    }

    /// <inheritdoc/>
    public override NamespaceMap? AllNamespaces
    {
        get
        {
            if (NodeKind != SaxonType.Element)
            {
                // not an element node
                return null;
            }
            if (_inScopeNamespaces is not null)
            {
                return _inScopeNamespaces;
            }
            var parent = ParentWrapper;
            var nsMap = parent is not null && parent.NodeKind == SaxonType.Element
                ? parent.AllNamespaces!
                : NamespaceMap.Empty;
            var elem = (XmlElement)_node;
            foreach (XmlAttribute att in elem.Attributes)
            {
                var attName = att.Name;
                if (attName.StartsWith("xmlns", StringComparison.Ordinal))
                {
                    if (attName.Length == 5)
                    {
                        nsMap = nsMap.Bind("", NamespaceUri.Of(att.Value));
                    }
                    else if (attName[5] == ':')
                    {
                        nsMap = nsMap.Bind(attName.Substring(6), NamespaceUri.Of(att.Value));
                    }
                }
                else
                {
                    // Bug 5859: with a programmatically-constructed DOM, we can never be sure that
                    // all namespace declarations are present and correct. So we extract bindings from the
                    // names of the element and its attributes as well.
                    var prefix = att.Prefix;
                    if (prefix.Length != 0)
                    {
                        var declaredNs = nsMap.GetNamespaceUri(prefix);
                        if (declaredNs is null)
                        {
                            // if there's a binding present, assume it's OK
                            nsMap = nsMap.Put(prefix, NamespaceUri.Of(att.NamespaceURI));
                        }
                    }
                }
            }
            // Ensure the namespace binding of the element name is present in the map
            var nsUri = elem.NamespaceURI;
            if (nsUri.Length != 0)
            {
                var prefix = elem.Prefix;
                var declaredNs = nsMap.GetNamespaceUri(prefix);
                if (declaredNs is null)
                {
                    // if there's a binding present, assume it's OK
                    nsMap = nsMap.Put(prefix, NamespaceUri.Of(nsUri));
                }
            }
            return _inScopeNamespaces = nsMap;
        }
    }

    /// <summary>
    /// Whether this is an ID attribute: one that a DTD declares as an ID, so that the
    /// document's <see cref="XmlDocument.GetElementById"/> finds its element by it.
    /// </summary>
    public override bool IsId
    {
        get
        {
            lock (_docWrapper.DocNode)
            {
                return _node is XmlAttribute { OwnerElement: { } owner } attr &&
                       ReferenceEquals(owner.OwnerDocument?.GetElementById(attr.Value), owner);
            }
        }
    }

    /// <inheritdoc/>
    public ISteppingNode? NextSibling
    {
        get
        {
            lock (_docWrapper.DocNode)
            {
                var currNode = _node;
                for (var i = 0; i < _span; i++)
                {
                    currNode = currNode!.NextSibling;
                }
                while (currNode is not null && IsPassedOver(currNode))
                {
                    currNode = currNode.NextSibling;
                }
                if (currNode is null)
                {
                    return null;
                }
                return IsText(currNode) ? SpannedWrapper(currNode) : MakeWrapper(currNode, _docWrapper);
            }
        }
    }

    private DomNodeWrapper SpannedWrapper(XmlNode currNode)
    {
        var currText = currNode;
        var thisSpan = 1;
        while (true)
        {
            currText = currText.NextSibling;
            if (currText is not null && IsText(currText))
            {
                thisSpan++;
            }
            else
            {
                break;
            }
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
                var currNode = _node.NodeType == XmlNodeType.Attribute ? null : _node.FirstChild;
                while (currNode is not null && IsPassedOver(currNode))
                {
                    currNode = currNode.NextSibling;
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
                var currNode = _node.PreviousSibling;
                while (currNode is not null && IsPassedOver(currNode))
                {
                    currNode = currNode.PreviousSibling;
                }
                if (currNode is null)
                {
                    return null;
                }
                if (IsText(currNode))
                {
                    var span = 1;
                    while (true)
                    {
                        var prev = currNode.PreviousSibling;
                        if (prev is not null && IsText(prev))
                        {
                            span++;
                            currNode = prev;
                        }
                        else
                        {
                            break;
                        }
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
            var stop = (anchor as DomNodeWrapper)?._node;
            XmlNode? next = _node;
            do
            {
                next = GetSuccessorNode(next!, stop);
            }
            while (next is not null &&
                   !(next.NodeType == XmlNodeType.Element &&
                     (local is null || local == GetLocalName(next)) &&
                     (uri is null || uriStr == GetElementUri((XmlElement)next))));
            return next is null ? null : MakeWrapper(next, _docWrapper);
        }
    }

    private static XmlNode? GetSuccessorNode(XmlNode start, XmlNode? anchor)
    {
        if (start.HasChildNodes)
        {
            return start.FirstChild;
        }
        if (anchor is not null && ReferenceEquals(start, anchor))
        {
            return null;
        }
        var p = start;
        while (true)
        {
            var s = p.NextSibling;
            if (s is not null)
            {
                return s;
            }
            p = p.ParentNode;
            if (p is null || (anchor is not null && ReferenceEquals(p, anchor)))
            {
                return null;
            }
        }
    }

    private sealed class AttributeEnumeration : ILookaheadIterator
    {
        private readonly List<XmlNode> _attList = new(10);
        private int _ix;
        private readonly DomNodeWrapper _start;

        public AttributeEnumeration(DomNodeWrapper start)
        {
            lock (start._docWrapper.DocNode)
            {
                _start = start;
                var atts = start._node.Attributes;
                if (atts is not null)
                {
                    foreach (XmlAttribute att in atts)
                    {
                        var name = att.Name;
                        if (!(name.StartsWith("xmlns", StringComparison.Ordinal) &&
                              (name.Length == 5 || name[5] == ':')))
                        {
                            _attList.Add(att);
                        }
                    }
                }
                _ix = 0;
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

    private sealed class ChildEnumeration : ILookaheadIterator
    {
        private readonly DomNodeWrapper _start;
        private readonly DomNodeWrapper _commonParent;
        private readonly bool _forwards;
        private readonly bool _elementsOnly;
        private readonly XmlNodeList _childNodes;
        private readonly int _childNodesLength;

        // index of the current DOM node within childNodes; in the case of adjacent text nodes,
        // index of the first in the group
        private int _ix;

        // number of DOM nodes mapping to the current XPath node
        private int _currentSpan;

        public ChildEnumeration(DomNodeWrapper start, bool downwards, bool forwards, bool elementsOnly)
        {
            lock (start._docWrapper.DocNode)
            {
                _start = start;
                _forwards = forwards;
                _elementsOnly = elementsOnly;
                _currentSpan = 1;
                _commonParent = downwards ? start : start.ParentWrapper!;
                _childNodes = _commonParent._node.ChildNodes;
                _childNodesLength = _commonParent._node.NodeType == XmlNodeType.Attribute ? 0 : _childNodes.Count;
                if (downwards)
                {
                    _currentSpan = 1;
                    _ix = forwards ? -1 : _childNodesLength;
                }
                else
                {
                    _ix = start.SiblingPosition;    // at current node
                    _currentSpan = start._span;
                }
            }
        }

        private int SkipPrecedingTextNodes(int ix)
        {
            var count = 0;
            while (ix >= count)
            {
                if (IsText(_childNodes[ix - count]!))
                {
                    count++;
                }
                else
                {
                    break;
                }
            }
            return count == 0 ? 1 : count;
        }

        private int SkipFollowingTextNodes(int ix)
        {
            var count = 0;
            var pos = ix;
            while (pos < _childNodesLength)
            {
                if (IsText(_childNodes[pos]!))
                {
                    pos++;
                    count++;
                }
                else
                {
                    break;
                }
            }
            return count == 0 ? 1 : count;
        }

        public bool SupportsHasNext => true;

        // The Java answers from the position alone, which is wrong when only a node that is
        // passed over (a document type, or .NET's whitespace after the document element) is left
        public bool HasNext
        {
            get
            {
                lock (_start._docWrapper.DocNode)
                {
                    var ix = _ix;
                    var span = _currentSpan;
                    return Advance(ref ix, ref span) is not null;
                }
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

        // Moves to the next DOM node to wrap, or past the end
        private XmlNode? Advance(ref int ix, ref int currentSpan)
        {
            while (true)
            {
                if (_forwards)
                {
                    ix += currentSpan;
                    if (ix >= _childNodesLength)
                    {
                        currentSpan = 0;
                        ix = _childNodesLength;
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
                var currentDomNode = _childNodes[ix]!;
                if (IsPassedOver(currentDomNode))
                {
                    continue;
                }
                if (currentDomNode.NodeType != XmlNodeType.Element && _elementsOnly)
                {
                    continue;
                }
                return currentDomNode;
            }
        }

        public void Dispose()
        {
        }
    }
}
