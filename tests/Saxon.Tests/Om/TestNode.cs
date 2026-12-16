// New in the port: a small tree model for testing the node model, the same as the Java
// reference program's SimpleNode (tools/reference/NodeReference.java). It has nothing but a
// parent, children, attributes and in-scope namespaces, and leaves every other axis to the
// INodeInfo defaults (GNodeDefaults, Navigator): the code being tested.

using System.Text;
using System.Xml;
using Sagain.Api;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Str;
using Sagain.Tree.Iter;
using Sagain.Tree.Util;
using Sagain.Tree.Wrapper;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Tests.Om;

internal sealed class TestNode : INodeInfo, ISiblingCountingNode
{
    private readonly int _kind;
    private readonly string _prefix;
    private readonly NamespaceUri _uri;
    private readonly string _local;
    private readonly TestNode? _parent;
    private readonly List<TestNode> _children = [];
    private readonly List<TestNode> _attributes = [];
    private string _value = "";
    private NamespaceMap? _namespaces;
    private int _siblingPosition;
    private int _order;
    private ITreeInfo? _tree;

    private TestNode(int kind, string prefix, NamespaceUri uri, string local, TestNode? parent)
    {
        _kind = kind;
        _prefix = prefix;
        _uri = uri;
        _local = local;
        _parent = parent;
        _tree = parent?._tree;
    }

    /// <summary>
    /// Parses a document into a test tree, as Saxon's parser would see it: adjacent text
    /// merged, whitespace outside the document element left out, namespace declarations as
    /// in-scope namespaces rather than attributes.
    /// </summary>
    public static TestNode Parse(string xml, Configuration config)
    {
        var root = new TestNode(SaxonType.Document, "", NamespaceUri.Null, "", null);
        root._tree = new GenericTreeInfo(config, root);
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit };
        using var reader = XmlReader.Create(new StringReader(xml), settings);
        var current = root;
        var text = new StringBuilder();

        void Flush()
        {
            if (text.Length > 0)
            {
                current.AddChild(new TestNode(SaxonType.Text, "", NamespaceUri.Null, "", current) { _value = text.ToString() });
                text.Clear();
            }
        }

        while (reader.Read())
        {
            switch (reader.NodeType)
            {
                case XmlNodeType.Element:
                    Flush();
                    var el = new TestNode(SaxonType.Element, reader.Prefix, NamespaceUri.Of(reader.NamespaceURI), reader.LocalName, current);
                    var ns = current._namespaces ?? NamespaceMap.Empty;
                    if (reader.MoveToFirstAttribute())
                    {
                        do
                        {
                            if (reader.NamespaceURI == "http://www.w3.org/2000/xmlns/")
                            {
                                var prefix = reader.Prefix == "xmlns" ? reader.LocalName : "";
                                ns = reader.Value.Length == 0 ? ns.Remove(prefix) : ns.Put(prefix, NamespaceUri.Of(reader.Value));
                            }
                            else
                            {
                                var att = new TestNode(SaxonType.Attribute, reader.Prefix, NamespaceUri.Of(reader.NamespaceURI), reader.LocalName, el)
                                {
                                    _value = reader.Value,
                                    _siblingPosition = el._attributes.Count,
                                };
                                el._attributes.Add(att);
                            }
                        }
                        while (reader.MoveToNextAttribute());
                        reader.MoveToElement();
                    }
                    el._namespaces = ns;
                    current.AddChild(el);
                    if (!reader.IsEmptyElement)
                    {
                        current = el;
                    }
                    break;
                case XmlNodeType.EndElement:
                    Flush();
                    current = current._parent!;
                    break;
                case XmlNodeType.Text:
                case XmlNodeType.CDATA:
                case XmlNodeType.Whitespace:
                case XmlNodeType.SignificantWhitespace:
                    if (!ReferenceEquals(current, root))
                    {
                        text.Append(reader.Value);
                    }
                    break;
                case XmlNodeType.Comment:
                    Flush();
                    current.AddChild(new TestNode(SaxonType.Comment, "", NamespaceUri.Null, "", current) { _value = reader.Value });
                    break;
                case XmlNodeType.ProcessingInstruction:
                    Flush();
                    current.AddChild(new TestNode(SaxonType.ProcessingInstruction, "", NamespaceUri.Null, reader.Name, current) { _value = reader.Value });
                    break;
            }
        }
        SetStringValues(root);
        var next = 0;
        Number(root, ref next);
        return root;
    }

    private void AddChild(TestNode child)
    {
        child._siblingPosition = _children.Count;
        _children.Add(child);
    }

    private static string SetStringValues(TestNode n)
    {
        if (n._kind is SaxonType.Document or SaxonType.Element)
        {
            var sb = new StringBuilder();
            foreach (var c in n._children)
            {
                var v = SetStringValues(c);
                if (c._kind is SaxonType.Text or SaxonType.Element)
                {
                    sb.Append(v);
                }
            }
            n._value = sb.ToString();
        }
        return n._value;
    }

    private static void Number(TestNode n, ref int next)
    {
        n._order = next++;
        foreach (var a in n._attributes)
        {
            a._order = next++;
        }
        foreach (var c in n._children)
        {
            Number(c, ref next);
        }
    }

    public ITreeInfo TreeInfo => _tree!;

    public Configuration Configuration => NodeInfoDefaults.Configuration(this);

    public int NodeKind => _kind;

    public override bool Equals(object? obj) => ReferenceEquals(this, obj);

    public override int GetHashCode() => _order;

    public string? SystemId
    {
        get => null;
        set { }
    }

    public string? PublicId => null;

    public int LineNumber => -1;

    public int ColumnNumber => -1;

    public ILocation SaveLocation() => this;

    public string? BaseUri => null;

    public int CompareOrder(IGNode other) =>
        other is TestNode s ? Navigator.CompareOrder(this, s) : -other.CompareOrder(this);

    public bool HasFingerprint => false;

    public int Fingerprint => -1;

    public StructuredQName QName => NodeInfoDefaults.QName(this);

    public string LocalPart => _local;

    public NamespaceUri NamespaceUri => _uri;

    public string Uri => NodeInfoDefaults.Uri(this);

    public string DisplayName => _prefix.Length == 0 ? _local : _prefix + ":" + _local;

    public string Prefix => _prefix;

    public ISchemaType? SchemaType => NodeInfoDefaults.SchemaType(this);

    public UnicodeString UnicodeStringValue => StringView.Of(_value);

    public string StringValue => ItemDefaults.StringValue(this);

    public IAtomicSequence Atomize() =>
        _kind is SaxonType.Comment or SaxonType.ProcessingInstruction
            ? new global::Sagain.Value.StringValue(_value)
            : global::Sagain.Value.StringValue.MakeUntypedAtomic(StringView.Of(_value));

    public IGNode? Parent => _parent;

    public string? GetAttributeValue(NamespaceUri uri, string local)
    {
        foreach (var a in _attributes)
        {
            if (a._uri.Equals(uri) && a._local == local)
            {
                return a._value;
            }
        }
        return null;
    }

    public INodeInfo Root => _parent is null ? this : _parent.Root;

    public bool HasChildNodes => _children.Count > 0;

    public NamespaceBinding[]? GetDeclaredNamespaces(NamespaceBinding[]? buffer) =>
        _kind == SaxonType.Element ? [] : null;

    public NamespaceMap? AllNamespaces => _kind == SaxonType.Element ? _namespaces : null;

    public bool IsId => false;

    public bool IsIdref => false;

    public bool IsNilled => false;

    public bool IsStreamed => false;

    public void Copy(Sagain.Event.IReceiver receiver, int copyOptions, ILocation location) => NodeInfoDefaults.Copy(this, receiver, copyOptions, location);

    public Genre Genre => Genre.XNode;

    public Sagain.Ma.Map.MapItem? Label => null;

    public int SiblingPosition => _siblingPosition;

    public void GenerateId(StringBuilder buffer) => buffer.Append('N').Append(_order);

    public ISequenceIterator IterateAttributeAxis(INodePredicate? predicate) =>
        Navigator.Filter(new ListIterator<TestNode>(_attributes), predicate);

    public ISequenceIterator IterateChildAxis(INodePredicate? predicate) =>
        Navigator.Filter(new ListIterator<TestNode>(_children), predicate);

    public ISequenceIterator IterateFollowingSiblingAxis(INodePredicate? predicate)
    {
        if (_parent is null || _kind == SaxonType.Attribute)
        {
            return EmptyIterator.Instance;
        }
        var sibs = _parent._children;
        return Navigator.Filter(new ListIterator<TestNode>(sibs.GetRange(_siblingPosition + 1, sibs.Count - _siblingPosition - 1)), predicate);
    }

    public ISequenceIterator IteratePrecedingSiblingAxis(INodePredicate? predicate)
    {
        if (_parent is null || _kind == SaxonType.Attribute)
        {
            return EmptyIterator.Instance;
        }
        var before = _parent._children.GetRange(0, _siblingPosition);
        before.Reverse();
        return Navigator.Filter(new ListIterator<TestNode>(before), predicate);
    }

    public ISequenceIterator IterateAncestorAxis(INodePredicate? predicate) => GNodeDefaults.IterateAncestorAxis(this, predicate);

    public ISequenceIterator IterateAncestorOrSelfAxis(INodePredicate? predicate) => GNodeDefaults.IterateAncestorOrSelfAxis(this, predicate);

    public ISequenceIterator IterateDescendantAxis(INodePredicate? predicate) => GNodeDefaults.IterateDescendantAxis(this, predicate);

    public ISequenceIterator IterateDescendantOrSelfAxis(INodePredicate? predicate) => GNodeDefaults.IterateDescendantOrSelfAxis(this, predicate);

    public ISequenceIterator IterateFollowingAxis(INodePredicate? predicate) => GNodeDefaults.IterateFollowingAxis(this, predicate);

    public ISequenceIterator IterateFollowingOrSelfAxis(INodePredicate? predicate) => GNodeDefaults.IterateFollowingOrSelfAxis(this, predicate);

    public ISequenceIterator IterateFollowingSiblingOrSelfAxis(INodePredicate? predicate) => GNodeDefaults.IterateFollowingSiblingOrSelfAxis(this, predicate);

    public ISequenceIterator IterateNamespaceAxis(INodePredicate? predicate) => GNodeDefaults.IterateNamespaceAxis(this, predicate);

    public ISequenceIterator IterateParentAxis(INodePredicate? predicate) => GNodeDefaults.IterateParentAxis(this, predicate);

    public ISequenceIterator IteratePrecedingAxis(INodePredicate? predicate) => GNodeDefaults.IteratePrecedingAxis(this, predicate);

    public ISequenceIterator IteratePrecedingOrSelfAxis(INodePredicate? predicate) => GNodeDefaults.IteratePrecedingOrSelfAxis(this, predicate);

    public ISequenceIterator IteratePrecedingSiblingOrSelfAxis(INodePredicate? predicate) => GNodeDefaults.IteratePrecedingSiblingOrSelfAxis(this, predicate);

    public ISequenceIterator IterateSelfAxis(INodePredicate? predicate) => GNodeDefaults.IterateSelfAxis(this, predicate);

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
