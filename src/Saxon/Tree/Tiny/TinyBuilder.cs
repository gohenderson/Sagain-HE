// Ported from net/sf/saxon/tree/tiny/TinyBuilder.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Diagnostics;
using Saxon.Api;
using Saxon.Event;
using Saxon.Om;
using Saxon.Str;
using Saxon.Type;

namespace Saxon.Tree.Tiny;

/// <summary>
/// Builds a tiny tree (<see cref="TinyTree"/>) from a stream of receiver events.
/// </summary>
/// <remarks>
/// Java's <c>open()</c> also took the system identifier from a <c>LocationCopier</c> in the
/// pipeline when copying with event locations; that class isn't ported yet, so that step is
/// left out.
/// </remarks>
public class TinyBuilder : Builder
{
    private enum Eligibility
    {
        Ineligible,
        Primed,
        Eligible,
    }

    // A lower value allocates more parent pointers, which takes more space but makes searches
    // for a parent shorter.
    private const int ParentPointerInterval = 10;

    private readonly Stack<NamespaceMap> _namespaceStack = new();
    private readonly bool _markDefaultedAttributes;
    private readonly UnicodeBuilder _commentBuilder = new();
    private TinyTree? _tree;
    private int _nodeNr; // the local sequence within this document
    private bool _ended;
    private bool _noNewNamespaces = true;
    private Statistics _statistics;
    private Eligibility _textualElementEligibilityState = Eligibility.Ineligible;

    // Scaffolding used while building, not kept in the tree: for each level, the node number of
    // the most recent node at that level.
    private int[] _prevAtDepth = new int[100];

    // More scaffolding: for each level, the number of siblings seen at that level. Past a
    // threshold a dummy node holding a parent pointer is added, so that finding a parent never
    // means scanning a long run of siblings; the count then starts again.
    private int[] _siblingsAtDepth = new int[100];

    private bool _isIdElement;

    /// <summary>Creates a tiny tree builder.</summary>
    /// <param name="pipe">The pipeline leading up to this builder.</param>
    public TinyBuilder(PipelineConfiguration pipe)
        : base(pipe)
    {
        var config = pipe.Configuration;
        _statistics = config.TreeStatistics.TemporaryTreeStatistics;
        _markDefaultedAttributes = config.ExpandAttributeDefaults && config.MarkDefaultedAttributes;
    }

    /// <inheritdoc/>
    protected override string TreeKind => "tiny";

    /// <summary>
    /// The expected sizes of the tree (nodes, attributes, namespaces and characters), used to
    /// size its arrays.
    /// </summary>
    public Statistics Statistics
    {
        get => _statistics;
        set => _statistics = value;
    }

    /// <summary>The tree being built, or null before the stream is opened.</summary>
    public TinyTree? Tree => _tree;

    /// <summary>The current depth in the tree.</summary>
    public int CurrentDepth { get; private set; }

    private TinyTree T => _tree ?? throw new InvalidOperationException("The tiny builder has not been opened");

    /// <inheritdoc/>
    public override void Open()
    {
        if (Started)
        {
            // this happens when using an identity transformer
            return;
        }

        if (_tree is null)
        {
            _tree = new TinyTree(Config, _statistics);
            CurrentDepth = 0;
            if (LineNumbering)
            {
                _tree.SetLineNumbering();
            }

            UniformBaseUri = true;
            _tree.UniformBaseUri = BaseUri;
            _tree.Durability = Durability;
        }

        base.Open();
    }

    /// <inheritdoc/>
    public override void StartDocument(int properties)
    {
        if ((Started && !_ended) || CurrentDepth > 0)
        {
            // this happens when using an identity transformer, or when copying a document node to
            // form the content of an element
            return;
        }

        Started = true;
        _ended = false;
        var tt = T;
        var doc = new TinyDocumentImpl(tt);
        CurrentRoot = doc;
        doc.SystemId = SystemId;
        doc.SetBaseUri(BaseUri);
        CurrentDepth = 0;
        var nodeNr = tt.AddDocumentNode(doc);
        _prevAtDepth[0] = nodeNr;
        _prevAtDepth[1] = -1;
        _siblingsAtDepth[0] = 0;
        _siblingsAtDepth[1] = 0;
        tt.next[nodeNr] = -1;
        CurrentDepth++;
    }

    /// <inheritdoc/>
    public override void EndDocument()
    {
        var tt = T;
        tt.commentBuffer = _commentBuilder.ToUnicodeString();

        // Add a stopper node so no-one walks off the end of the array, but decrement
        // numberOfNodes so the next node overwrites it.
        tt.AddNode(SaxonType.Stopper, 0, 0, 0, -1);
        tt.numberOfNodes--;
        if (CurrentDepth > 1)
        {
            // happens when copying a document node as the child of an element
            return;
        }

        if (_ended)
        {
            return; // happens when using an identity transformer
        }

        _ended = true;
        _prevAtDepth[CurrentDepth] = -1;
        CurrentDepth--;
    }

    /// <inheritdoc/>
    public override void Reset()
    {
        base.Reset();
        _tree = null;
        CurrentDepth = 0;
        _nodeNr = 0;
        _ended = false;
        _statistics = Config.TreeStatistics.TemporaryTreeStatistics;
    }

    /// <inheritdoc/>
    public override void Close()
    {
        var tt = _tree;
        if (tt is not null)
        {
            tt.commentBuffer = _commentBuilder.ToUnicodeString();
            tt.AddNode(SaxonType.Stopper, 0, 0, 0, -1);
            tt.Condense(_statistics);
        }

        base.Close();
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        var tree = T;
        _textualElementEligibilityState = Eligibility.Ineligible;
        StartElementSetupNamespaces(namespaces);
        StartElementSetupSiblings(tree);
        StartElementAddNode(tree, elemName, type, properties);
        StartElementCalculateDepth(tree);
        StartElementLocalSystemId(tree, location);
        if (LineNumbering)
        {
            tree.SetLineNumber(_nodeNr, location.LineNumber, location.ColumnNumber);
        }

        if ((properties & ReceiverOption.TopInEntity) != 0 && CurrentDepth >= 1)
        {
            tree.MarkTopWithinEntity(_nodeNr);
        }

        foreach (var att in attributes)
        {
            AddAttributeToTree(tree, att.NodeName, att.Type, GetAttValue(att), att.Properties);
        }

        _textualElementEligibilityState = _noNewNamespaces && !LineNumbering ? Eligibility.Primed : Eligibility.Ineligible;
        tree.AddNamespaces(_nodeNr, _namespaceStack.Peek());
        _nodeNr++;
    }

    private void StartElementSetupNamespaces(NamespaceMap namespaces)
    {
        _noNewNamespaces = _namespaceStack.Count > 0 && ReferenceEquals(namespaces, _namespaceStack.Peek());
        _namespaceStack.Push(namespaces);
    }

    private void StartElementSetupSiblings(TinyTree tree)
    {
        var depth = CurrentDepth;
        if (_siblingsAtDepth[depth] > ParentPointerInterval)
        {
            _nodeNr = tree.AddNode(SaxonType.ParentPointer, depth, _prevAtDepth[depth - 1], 0, 0);
            var prev = _prevAtDepth[depth];
            if (prev > 0)
            {
                tree.next[prev] = _nodeNr;
            }

            tree.next[_nodeNr] = _prevAtDepth[depth - 1];
            _prevAtDepth[depth] = _nodeNr;
            _siblingsAtDepth[depth] = 0;
        }
    }

    private void StartElementAddNode(TinyTree tree, INodeName elemName, ISchemaType type, int properties)
    {
        int nameCode;
        if (elemName is NoNamespaceName)
        {
            nameCode = elemName.ObtainFingerprint(NamePool);
        }
        else
        {
            var fp = elemName.ObtainFingerprint(NamePool);
            var prefixCode = tree.prefixPool.ObtainPrefixCode(elemName.Prefix);
            nameCode = (prefixCode << 20) | fp;
        }

        _nodeNr = tree.AddNode(SaxonType.Element, CurrentDepth, -1, -1, nameCode);
        _isIdElement = ReceiverOption.Contains(properties, ReceiverOption.IsId);
        if (!ReferenceEquals(type, Untyped.Instance))
        {
            tree.SetElementAnnotation(_nodeNr, type);
            if (ReceiverOption.Contains(properties, ReceiverOption.NilledElement))
            {
                tree.SetNilled(_nodeNr);
            }

            if (!_isIdElement && type.IsIdType)
            {
                _isIdElement = true;
            }
        }
    }

    private void StartElementCalculateDepth(TinyTree tree)
    {
        if (CurrentDepth == 0)
        {
            _prevAtDepth[0] = _nodeNr;
            _prevAtDepth[1] = -1;
            CurrentRoot = tree.GetNode(_nodeNr);
        }
        else
        {
            var prev = _prevAtDepth[CurrentDepth];
            if (prev > 0)
            {
                tree.next[prev] = _nodeNr;
            }

            tree.next[_nodeNr] = _prevAtDepth[CurrentDepth - 1]; // owner pointer in last sibling
            _prevAtDepth[CurrentDepth] = _nodeNr;
            _siblingsAtDepth[CurrentDepth]++;
        }

        CurrentDepth++;
        if (CurrentDepth == _prevAtDepth.Length)
        {
            Array.Resize(ref _prevAtDepth, CurrentDepth * 2);
            Array.Resize(ref _siblingsAtDepth, CurrentDepth * 2);
        }

        _prevAtDepth[CurrentDepth] = -1;
        _siblingsAtDepth[CurrentDepth] = 0;
    }

    private void StartElementLocalSystemId(TinyTree tree, ILocation location)
    {
        var localSystemId = location.SystemId;
        if (UseEventLocation && localSystemId is not null)
        {
            tree.SetSystemId(_nodeNr, localSystemId);
        }
        else if (CurrentDepth == 1)
        {
            tree.SetSystemId(_nodeNr, SystemId);
        }

        if (UniformBaseUri && localSystemId is not null && localSystemId != BaseUri)
        {
            UniformBaseUri = false;
            tree.UniformBaseUri = null;
        }
    }

    /// <summary>The value to store for an attribute.</summary>
    /// <param name="att">The attribute.</param>
    protected virtual string GetAttValue(AttributeInfo att) => att.Value;

    private void AddAttributeToTree(TinyTree tree, INodeName attName, ISimpleType type, string value, int properties)
    {
        var fp = attName.ObtainFingerprint(NamePool);
        var prefix = attName.Prefix;
        var nameCode = prefix.Length == 0 ? fp : (tree.prefixPool.ObtainPrefixCode(prefix) << 20) | fp;
        Debug.Assert(CurrentRoot is not null, "the root exists before any attribute");
        tree.AddAttribute(CurrentRoot!, _nodeNr, nameCode, type, value, properties);
        if (_markDefaultedAttributes && ReceiverOption.Contains(properties, ReceiverOption.DefaultedValue))
        {
            tree.MarkDefaultedAttribute(tree.numberOfAttributes - 1);
        }

        if (fp == StandardNames.XmlBase)
        {
            UniformBaseUri = false;
            tree.UniformBaseUri = null;
        }
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
        var tree = T;
        var eligibleAsTextualElement = _textualElementEligibilityState == Eligibility.Eligible;
        _textualElementEligibilityState = Eligibility.Ineligible;
        _prevAtDepth[CurrentDepth] = -1;
        _siblingsAtDepth[CurrentDepth] = 0;
        CurrentDepth--;
        _namespaceStack.Pop();
        if (_isIdElement)
        {
            // this relies on an ID element having no element children
            tree.IndexIdElement(CurrentRoot!, _prevAtDepth[CurrentDepth]);
            _isIdElement = false;
        }
        else if (_noNewNamespaces &&
                 eligibleAsTextualElement &&
                 tree.nodeKind[_nodeNr] == SaxonType.Text &&
                 tree.nodeKind[_nodeNr - 1] == SaxonType.Element &&
                 tree.alpha[_nodeNr - 1] == -1)
        {
            // Collapse a simple element with text content and no attributes or namespaces into a
            // single textual element node.
            tree.nodeKind[_nodeNr - 1] = (byte)SaxonType.TextualElement;
            tree.alpha[_nodeNr - 1] = tree.alpha[_nodeNr];
            tree.beta[_nodeNr - 1] = tree.beta[_nodeNr];
            _nodeNr--;
            tree.numberOfNodes--;
            if (CurrentDepth == 0)
            {
                CurrentRoot = tree.GetNode(_nodeNr);
            }
        }
    }

    /// <summary>
    /// The element whose end tag was the most recent end tag reported, or null if there is no
    /// tree. Used while the tree is still being built.
    /// </summary>
    public TinyNodeImpl? GetLastCompletedElement() =>
        _tree?.GetNode(CurrentDepth >= 0 ? _prevAtDepth[CurrentDepth] : 0);

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if (chars is CompressedWhitespace cw &&
            ReceiverOption.Contains(properties, ReceiverOption.WholeTextNode))
        {
            var tt = T;
            var lvalue = cw.CompressedValue;
            _nodeNr = tt.AddNode(SaxonType.WhitespaceText, CurrentDepth, (int)(lvalue >> 32), (int)lvalue, -1);
            LinkSibling(tt);
            if (LineNumbering)
            {
                tt.SetLineNumber(_nodeNr, location.LineNumber, location.ColumnNumber);
            }

            return;
        }

        if (!chars.IsEmpty)
        {
            _nodeNr = MakeTextNode(chars.Tidy());
            if (LineNumbering)
            {
                T.SetLineNumber(_nodeNr, location.LineNumber, location.ColumnNumber);
            }

            _textualElementEligibilityState = _textualElementEligibilityState == Eligibility.Primed
                ? Eligibility.Eligible
                : Eligibility.Ineligible;
        }
    }

    // Links the node just added as the latest sibling at the current depth.
    private void LinkSibling(TinyTree tt)
    {
        var prev = _prevAtDepth[CurrentDepth];
        if (prev > 0)
        {
            tt.next[prev] = _nodeNr;
        }

        tt.next[_nodeNr] = _prevAtDepth[CurrentDepth - 1]; // owner pointer in last sibling
        _prevAtDepth[CurrentDepth] = _nodeNr;
        _siblingsAtDepth[CurrentDepth]++;
    }

    /// <summary>
    /// Makes a text node, or adds the text to the current node if that is already a text node.
    /// </summary>
    /// <param name="chars">The text.</param>
    /// <returns>The number of the text node made or added to.</returns>
    protected virtual int MakeTextNode(UnicodeString chars)
    {
        var tt = T;
        var buffer = tt.textBuffer;
        var bufferStart = buffer.Length;
        tt.AppendChars(chars);
        var bufferEnd = buffer.Length;
        var len = bufferEnd - bufferStart;
        var n = tt.numberOfNodes - 1;
        if (tt.nodeKind[n] == SaxonType.Text && tt.depth[n] == CurrentDepth)
        {
            // merge this text node with the previous text node
            tt.beta[n] += len;
        }
        else
        {
            _nodeNr = tt.AddNode(SaxonType.Text, CurrentDepth, bufferStart, len, -1);
            LinkSibling(tt);
        }

        return _nodeNr;
    }

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        var tt = T;
        _textualElementEligibilityState = Eligibility.Ineligible;
        var s = (int)_commentBuilder.Length;
        _commentBuilder.Accept(data);
        var nameCode = NamePool.AllocateFingerprint(NamespaceUri.Null, name);
        _nodeNr = tt.AddNode(SaxonType.ProcessingInstruction, CurrentDepth, s, data.Length32, nameCode);
        LinkSibling(tt);
        var localLocation = location.SystemId;
        if (UseEventLocation && localLocation is not null)
        {
            tt.SetSystemId(_nodeNr, localLocation);
        }
        else if (CurrentDepth == 1)
        {
            tt.SetSystemId(_nodeNr, SystemId);
        }

        if (localLocation is not null && localLocation != BaseUri)
        {
            UniformBaseUri = false;
            tt.UniformBaseUri = null;
        }

        if (LineNumbering)
        {
            tt.SetLineNumber(_nodeNr, location.LineNumber, location.ColumnNumber);
        }
    }

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
        var tt = T;
        _textualElementEligibilityState = Eligibility.Ineligible;
        var s = (int)_commentBuilder.Length;
        _commentBuilder.Accept(content);
        _nodeNr = tt.AddNode(SaxonType.Comment, CurrentDepth, s, content.Tidy().Length32, -1);
        LinkSibling(tt);
        if (LineNumbering)
        {
            tt.SetLineNumber(_nodeNr, location.LineNumber, location.ColumnNumber);
        }
    }

    /// <inheritdoc/>
    public override void SetUnparsedEntity(string name, string systemId, string? publicId)
    {
        var tree = T;
        if (tree.GetUnparsedEntity(name) is null)
        {
            // Saxon bug 2187: the first declaration wins
            tree.SetUnparsedEntity(name, systemId, publicId);
        }
    }

    /// <inheritdoc/>
    public override BuilderMonitor GetBuilderMonitor() => new TinyBuilderMonitor(this);
}
