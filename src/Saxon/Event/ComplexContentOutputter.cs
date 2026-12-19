// Ported from net/sf/saxon/event/ComplexContentOutputter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr.Parser;
using Sagain.Ma.Arrays;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Tree.Util;
using Sagain.Type;

namespace Sagain.Event;

/// <summary>
/// The outputter that node-constructing instructions write to: it gathers an element's
/// namespaces and attributes until its content starts, fixes up namespace prefixes, rejects
/// attributes and namespaces in the wrong place, and turns items appended to the content into
/// nodes (atomic values become text, separated by spaces).
/// </summary>
/// <remarks>
/// The Java's state machine (<c>RegularSequenceChecker.State</c>) is the private
/// <see cref="State"/>; schema validation (<c>makeComplexContentReceiver</c> with validation)
/// isn't ported, as Saxon-HE has no schemas.
/// </remarks>
internal sealed class ComplexContentOutputter : AbstractOutputter
{
    private enum State
    {
        Initial,
        Open,
        StartTag,
        Content,
        Final,
    }

    private readonly List<AttributeInfo> _pendingAttributes = [];
    private readonly Stack<NamespaceMap> _inheritedNamespaces = new();
    private IReceiver _nextReceiver;
    private INodeName? _pendingStartTag;
    private int _level = -1;
    private bool[] _currentLevelIsDocument = new bool[20];
    private NamespaceMap _pendingNsMap = NamespaceMap.Empty;
    private ISchemaType? _currentSimpleType;
    private int _startElementProperties;
    private ILocation _startElementLocationId = Loc.None;
    private HostLanguage _hostLanguage;
    private State _state = State.Initial;
    private bool _previousAtomic;

    /// <summary>Creates an outputter writing to a receiver.</summary>
    /// <param name="next">The receiver.</param>
    public ComplexContentOutputter(IReceiver next)
    {
        _nextReceiver = next ?? throw new ArgumentNullException(nameof(next));
        var pipe = next.PipelineConfiguration ?? throw new ArgumentException("The receiver has no pipeline configuration", nameof(next));
        PipelineConfiguration = pipe;
        _hostLanguage = pipe.HostLanguage;
        _inheritedNamespaces.Push(NamespaceMap.Empty);
    }

    /// <summary>Makes an outputter writing to a receiver (validation isn't ported: Saxon-HE has no schemas).</summary>
    /// <param name="receiver">The receiver.</param>
    public static ComplexContentOutputter MakeComplexContentReceiver(IReceiver receiver)
    {
        if (receiver is null)
        {
            throw new ArgumentNullException(nameof(receiver));
        }
        var systemId = receiver.SystemId;
        return new ComplexContentOutputter(receiver) { SystemId = systemId };
    }

    /// <inheritdoc/>
    public override PipelineConfiguration PipelineConfiguration
    {
        get => base.PipelineConfiguration;
        set
        {
            base.PipelineConfiguration = value;
            if (_nextReceiver is not null && !ReferenceEquals(_nextReceiver.PipelineConfiguration, value))
            {
                _nextReceiver.PipelineConfiguration = value;
            }
        }
    }

    /// <inheritdoc/>
    public override string? SystemId
    {
        get => base.SystemId;
        set
        {
            base.SystemId = value;
            _nextReceiver.SystemId = value;
        }
    }

    /// <summary>The host language, which decides the error codes.</summary>
    public HostLanguage HostLanguage
    {
        get => _hostLanguage;
        set => _hostLanguage = value;
    }

    /// <summary>The receiver written to.</summary>
    public IReceiver Receiver
    {
        get => _nextReceiver;
        set => _nextReceiver = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <inheritdoc/>
    public override void Open()
    {
        _nextReceiver.Open();
        _previousAtomic = false;
        _state = State.Open;
    }

    /// <inheritdoc/>
    public override void StartDocument(int properties)
    {
        _level++;
        if (_level == 0)
        {
            _nextReceiver.StartDocument(properties);
        }
        else if (_state == State.StartTag)
        {
            StartContent();
        }
        _previousAtomic = false;
        if (_currentLevelIsDocument.Length < _level + 1)
        {
            Array.Resize(ref _currentLevelIsDocument, _level * 2);
        }
        _currentLevelIsDocument[_level] = true;
        _state = State.Content;
    }

    /// <inheritdoc/>
    public override void EndDocument()
    {
        if (_level == 0)
        {
            _nextReceiver.EndDocument();
        }
        _previousAtomic = false;
        _level--;
        _state = _level < 0 ? State.Open : State.Content;
    }

    /// <inheritdoc/>
    public override void SetUnparsedEntity(string name, string systemId, string? publicId) =>
        _nextReceiver.SetUnparsedEntity(name, systemId, publicId);

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if (_level >= 0)
        {
            _previousAtomic = false;
            if (chars is null || chars.IsEmpty)
            {
                return;
            }
            if (_state == State.StartTag)
            {
                StartContent();
            }
        }
        _nextReceiver.Characters(chars!, location, properties);
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType typeCode, ILocation location, int properties)
    {
        if (location is null)
        {
            throw new ArgumentNullException(nameof(location));
        }
        _level++;
        if (_state == State.StartTag)
        {
            StartContent();
        }
        _startElementProperties = properties;
        _startElementLocationId = location.SaveLocation();
        _pendingAttributes.Clear();
        _pendingNsMap = NamespaceMap.Empty;
        _pendingStartTag = elemName;
        _currentSimpleType = typeCode;
        _previousAtomic = false;
        if (_currentLevelIsDocument.Length < _level + 1)
        {
            Array.Resize(ref _currentLevelIsDocument, _level * 2);
        }
        _currentLevelIsDocument[_level] = false;
        _state = State.StartTag;
    }

    /// <inheritdoc/>
    public override void DeclareNamespace(string prefix, NamespaceUri namespaceUri, int properties)
    {
        if (prefix is null)
        {
            throw new ArgumentNullException(nameof(prefix));
        }
        if (namespaceUri is null)
        {
            throw new ArgumentNullException(nameof(namespaceUri));
        }
        if (ReceiverOption.Contains(properties, ReceiverOption.NamespaceOk))
        {
            _pendingNsMap = _pendingNsMap.Put(prefix, namespaceUri);
        }
        else if (_level >= 0)
        {
            if (_state != State.StartTag)
            {
                throw NoOpenStartTagException.MakeNoOpenStartTagException(
                    SaxonType.Namespace, prefix, _hostLanguage, _currentLevelIsDocument[_level], _startElementLocationId);
            }
            if (prefix.Length == 0 && !namespaceUri.IsEmpty && _pendingStartTag!.HasUri(NamespaceUri.Null))
            {
                throw new XPathException("Cannot output a namespace node for the default namespace ("
                                         + namespaceUri + ") when the element is in no namespace")
                    .WithErrorCode(_hostLanguage == HostLanguage.XSLT ? "XTDE0440" : "XQDY0102");
            }
            if (ReceiverOption.Contains(properties, ReceiverOption.RejectDuplicates))
            {
                var uri = _pendingNsMap.GetNamespaceUri(prefix);
                if (uri is not null && !uri.Equals(namespaceUri))
                {
                    throw new XPathException(
                            "Cannot create two namespace nodes with the same prefix "
                            + "mapped to different URIs (prefix=\"" + prefix + "\", URIs=(" +
                            uri + "\", \"" + namespaceUri + "\")")
                        .WithErrorCode(_hostLanguage == HostLanguage.XSLT ? "XTDE0430" : "XQDY0102");
                }
            }
            _pendingNsMap = _pendingNsMap.Put(prefix, namespaceUri);
        }
        else
        {
            var orphan = new Orphan(Configuration);
            orphan.SetNodeKind(SaxonType.Namespace);
            orphan.SetNodeName(new NoNamespaceName(prefix));
            orphan.SetStringValue(StringView.Tidy(namespaceUri.ToString()));
            _nextReceiver.Append(orphan, Loc.None, properties);
        }
        _previousAtomic = false;
    }

    /// <inheritdoc/>
    public override void Namespaces(INamespaceBindingSet bindings, int properties)
    {
        if (bindings is NamespaceMap map && _pendingNsMap.IsEmpty &&
            ReceiverOption.Contains(properties, ReceiverOption.NamespaceOk))
        {
            _pendingNsMap = map;
        }
        else
        {
            base.Namespaces(bindings, properties);
        }
    }

    /// <inheritdoc/>
    public override void Attribute(INodeName attName, ISimpleType typeCode, string value, ILocation location, int properties)
    {
        if (attName is null)
        {
            throw new ArgumentNullException(nameof(attName));
        }
        if (typeCode is null)
        {
            throw new ArgumentNullException(nameof(typeCode));
        }
        if (_level >= 0 && _state != State.StartTag)
        {
            var err = NoOpenStartTagException.MakeNoOpenStartTagException(
                SaxonType.Attribute, attName.DisplayName, _hostLanguage, _currentLevelIsDocument[_level], _startElementLocationId);
            err.SetLocation(location);
            throw err;
        }
        var attInfo = new AttributeInfo(attName, typeCode, value, location, properties);
        if (_level >= 0 && !ReceiverOption.Contains(properties, ReceiverOption.NotADuplicate))
        {
            for (var a = 0; a < _pendingAttributes.Count; a++)
            {
                if (_pendingAttributes[a].NodeName.Equals(attName))
                {
                    if (_hostLanguage == HostLanguage.XSLT)
                    {
                        _pendingAttributes[a] = attInfo;
                        return;
                    }
                    throw new XPathException("Cannot create an element having two attributes with the same name: " +
                                             Err.Wrap(attName.DisplayName, Err.Attribute))
                        .WithErrorCode("XQDY0025");
                }
            }
        }
        if (_level == 0 && !typeCode.Equals(BuiltInAtomicType.UntypedAtomic) && _currentLevelIsDocument[0] &&
            typeCode.IsNamespaceSensitive)
        {
            throw new XPathException("Cannot copy attributes whose type is namespace-sensitive (QName or NOTATION): " +
                                     Err.Wrap(attName.DisplayName, Err.Attribute))
                .WithErrorCode(_hostLanguage == HostLanguage.XSLT ? "XTTE0950" : "XQTY0086");
        }
        if (_level < 0)
        {
            var orphan = new Orphan(Configuration);
            ((GenericTreeInfo)orphan.TreeInfo).Durability = Durability.Mutable;
            orphan.SetNodeKind(SaxonType.Attribute);
            orphan.SetNodeName(attName);
            orphan.SetTypeAnnotation(typeCode);
            orphan.SetStringValue(StringView.Tidy(value));
            _nextReceiver.Append(orphan, location, properties);
        }
        _pendingAttributes.Add(attInfo);
        _previousAtomic = false;
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes, NamespaceMap namespaces,
        ILocation location, int properties)
    {
        if (elemName is null)
        {
            throw new ArgumentNullException(nameof(elemName));
        }
        if (namespaces is null)
        {
            throw new ArgumentNullException(nameof(namespaces));
        }
        if (location is null)
        {
            throw new ArgumentNullException(nameof(location));
        }
        if (_state == State.StartTag)
        {
            StartContent();
        }
        _level++;
        _startElementLocationId = location.SaveLocation();
        if (_currentLevelIsDocument.Length < _level + 1)
        {
            Array.Resize(ref _currentLevelIsDocument, _level * 2);
        }
        _currentLevelIsDocument[_level] = false;
        if (elemName.HasUri(NamespaceUri.Null) && !namespaces.DefaultNamespace.IsEmpty)
        {
            namespaces = namespaces.Remove("");
        }
        var inherit = !ReceiverOption.Contains(properties, ReceiverOption.DisinheritNamespaces);
        NamespaceMap ns2;
        if (inherit)
        {
            var inherited = _inheritedNamespaces.Peek();
            if (!inherited.DefaultNamespace.IsEmpty && elemName.NamespaceUri.IsEmpty)
            {
                inherited = inherited.Remove("");
            }
            ns2 = inherited.PutAll(namespaces);
            _inheritedNamespaces.Push(ReceiverOption.Contains(properties, ReceiverOption.BequeathInheritedNamespacesOnly)
                ? inherited
                : ns2);
        }
        else
        {
            ns2 = namespaces;
            _inheritedNamespaces.Push(NamespaceMap.Empty);
        }
        var refuseInheritedNamespaces = ReceiverOption.Contains(properties, ReceiverOption.RefuseNamespaces);
        var ns3 = refuseInheritedNamespaces ? namespaces : ns2;
        _nextReceiver.StartElement(elemName, type, attributes, ns3, location, properties);
        _state = State.Content;
    }

    // Binds a name's prefix in the pending namespaces, choosing another prefix if it's bound to
    // another URI.
    private INodeName CheckProposedPrefix(INodeName nodeName, int seq)
    {
        var nodePrefix = nodeName.Prefix;
        var nodeUri = nodeName.NamespaceUri;
        if (nodeUri.IsEmpty)
        {
            return nodeName;
        }
        var uri = _pendingNsMap.GetNamespaceUri(nodePrefix);
        if (uri is null)
        {
            _pendingNsMap = _pendingNsMap.Put(nodePrefix, nodeUri);
            return nodeName;
        }
        if (nodeUri.Equals(uri))
        {
            return nodeName;
        }
        var newPrefix = GetSubstitutePrefix(nodePrefix, nodeUri, seq);
        var newName = new FingerprintedQName(newPrefix, nodeUri, nodeName.LocalPart);
        _pendingNsMap = _pendingNsMap.Put(newPrefix, nodeUri);
        return newName;
    }

    private static string GetSubstitutePrefix(string prefix, NamespaceUri uri, int seq) =>
        uri.Equals(NamespaceUri.Xml) ? "xml" : prefix + '_' + seq.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <inheritdoc/>
    public override void EndElement()
    {
        if (_state == State.StartTag)
        {
            StartContent();
        }
        else
        {
            _pendingStartTag = null;
        }
        _nextReceiver.EndElement();
        _level--;
        _previousAtomic = false;
        _state = _level < 0 ? State.Open : State.Content;
        _inheritedNamespaces.Pop();
    }

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
        if (_level >= 0)
        {
            if (_state == State.StartTag)
            {
                StartContent();
            }
            _previousAtomic = false;
        }
        _nextReceiver.Comment(content, location, properties);
    }

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        if (_level >= 0)
        {
            if (_state == State.StartTag)
            {
                StartContent();
            }
            _previousAtomic = false;
        }
        _nextReceiver.ProcessingInstruction(name, data, location, properties);
    }

    /// <inheritdoc/>
    public override void Append(IItem item, ILocation location, int properties)
    {
        if (_level >= 0)
        {
            Decompose(item, location, properties);
        }
        else
        {
            _nextReceiver.Append(item, location, properties);
        }
    }

    /// <inheritdoc/>
    public override IUniStringConsumer GetStringReceiver(bool asTextNode, ILocation loc)
    {
        if (_level >= 0)
        {
            return new UnicodeStringReceiver(this, _previousAtomic, asTextNode, loc,
                prev => _previousAtomic = prev);
        }
        return base.GetStringReceiver(asTextNode, loc);
    }

    // Inside a node, the string is written as characters as it comes, with a space before it if
    // it follows an atomic value.
    private sealed class UnicodeStringReceiver(
        ComplexContentOutputter cco,
        bool previousAtomic,
        bool asTextNode,
        ILocation location,
        Action<bool> resetPreviousAtomic) : IUniStringConsumer
    {
        public void Open()
        {
            if (previousAtomic && !asTextNode)
            {
                cco.Characters(StringConstants.SingleSpace, location, ReceiverOption.None);
            }
        }

        public IUniStringConsumer Accept(UnicodeString chars)
        {
            cco.Characters(chars, location, ReceiverOption.None);
            return this;
        }

        public void Close() => resetPreviousAtomic(!asTextNode);
    }

    /// <inheritdoc/>
    public override void Close()
    {
        _nextReceiver.Close();
        _previousAtomic = false;
        _state = State.Final;
    }

    /// <inheritdoc/>
    public override void StartContent()
    {
        if (_state != State.StartTag)
        {
            return;
        }
        var elcode = CheckProposedPrefix(_pendingStartTag!, 0);
        var props = _startElementProperties | ReceiverOption.NamespaceOk;
        for (var a = 0; a < _pendingAttributes.Count; a++)
        {
            var oldName = _pendingAttributes[a].NodeName;
            if (!oldName.HasUri(NamespaceUri.Null))
            {
                var newName = CheckProposedPrefix(oldName, a + 1);
                if (!ReferenceEquals(newName, oldName))
                {
                    _pendingAttributes[a] = _pendingAttributes[a].WithNodeName(newName);
                }
            }
        }
        var inherited = _inheritedNamespaces.Count == 0 ? NamespaceMap.Empty : _inheritedNamespaces.Peek();
        if (!ReceiverOption.Contains(_startElementProperties, ReceiverOption.RefuseNamespaces))
        {
            _pendingNsMap = inherited.PutAll(_pendingNsMap);
        }
        if (_pendingStartTag!.HasUri(NamespaceUri.Null) && !_pendingNsMap.DefaultNamespace.IsEmpty)
        {
            _pendingNsMap = _pendingNsMap.Remove("");
        }
        var attributes = SequenceTool.AttributeMapFromList(_pendingAttributes);
        _nextReceiver.StartElement(elcode, _currentSimpleType!, attributes, _pendingNsMap, _startElementLocationId, props);
        FinishStartContent(inherited);
    }

    private void FinishStartContent(NamespaceMap inherited)
    {
        var inherit = !ReceiverOption.Contains(_startElementProperties, ReceiverOption.DisinheritNamespaces);
        _inheritedNamespaces.Push(inherit ? _pendingNsMap : inherited);
        _pendingAttributes.Clear();
        _pendingNsMap = NamespaceMap.Empty;
        _previousAtomic = false;
        _state = State.Content;
    }

    /// <inheritdoc/>
    public override bool UsesTypeAnnotations => _nextReceiver.UsesTypeAnnotations;

    private void Flatten(ArrayItem array, ILocation location, int copyNamespaces)
    {
        foreach (var member in array.Members())
        {
            SequenceTool.Supply(member.Iterate(), it => Append(it, location, copyNamespaces));
        }
    }

    private void Decompose(IItem? item, ILocation location, int copyNamespaces)
    {
        if (item is null)
        {
            return;
        }
        switch (item.Genre)
        {
            case Genre.Atomic:
            case Genre.External:
                if (_previousAtomic)
                {
                    Characters(StringConstants.SingleSpace, location, ReceiverOption.None);
                }
                Characters(item.UnicodeStringValue, location, ReceiverOption.None);
                _previousAtomic = true;
                break;
            case Genre.Array:
                Flatten((ArrayItem)item, location, copyNamespaces);
                break;
            case Genre.Function:
            case Genre.Map:
                var thing = item is MapItem ? "map" : "function item";
                var errorCode = PipelineConfiguration.IsXslt ? "XTDE0450" : "XQTY0105";
                var msg = "Cannot add a " + thing + " (" + Err.Depict(item) + ") to an XDM node tree";
                if (_pendingStartTag is not null)
                {
                    msg += " (currently writing element " + _pendingStartTag.DisplayName + ")";
                }
                throw new XPathException(msg, errorCode, location);
            default:
                DecomposeNodeOrDefault(item, location, copyNamespaces);
                break;
        }
    }

    private void DecomposeNodeOrDefault(IItem item, ILocation location, int copyNamespaces)
    {
        var node = (INodeInfo)item;
        switch (node.NodeKind)
        {
            case SaxonType.Text:
                var options = node is Orphan { IsDisableOutputEscaping: true } ? ReceiverOption.DisableEscaping : ReceiverOption.None;
                Characters(item.UnicodeStringValue, location, options);
                break;
            case SaxonType.Attribute:
                if (((ISimpleType)node.SchemaType!).IsNamespaceSensitive)
                {
                    throw new XPathException("Cannot copy attributes whose type is namespace-sensitive (QName or NOTATION): " +
                                             Err.Wrap(node.DisplayName, Err.Attribute))
                        .WithErrorCode(PipelineConfiguration.IsXslt ? "XTTE0950" : "XQTY0086");
                }
                Attribute(NameOfNode.MakeName(node), (ISimpleType)node.SchemaType!, node.StringValue, location, ReceiverOption.None);
                break;
            case SaxonType.Namespace:
                DeclareNamespace(node.LocalPart, NamespaceUri.Of(node.StringValue), ReceiverOption.None);
                break;
            case SaxonType.Document:
                StartDocument(ReceiverOption.None);
                var children = node.IterateChildAxis(null);
                for (var child = children.Next(); child is not null; child = children.Next())
                {
                    Append(child, location, copyNamespaces);
                }
                EndDocument();
                break;
            default:
                var copyOptions = CopyOptions.TypeAnnotations;
                if (ReceiverOption.Contains(copyNamespaces, ReceiverOption.AllNamespaces))
                {
                    copyOptions |= CopyOptions.AllNamespaces;
                }
                node.Copy(this, copyOptions, location);
                break;
        }
        _previousAtomic = false;
    }
}
