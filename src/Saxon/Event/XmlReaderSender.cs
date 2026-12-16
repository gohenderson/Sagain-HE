// New in the port: sends what a System.Xml.XmlReader reads to a receiver, doing the job of Java's
// Sender and ReceivingContentHandler (net/sf/saxon/event/ReceivingContentHandler.java, Saxon-HE 13.1)
// for a SAX parser.
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Xml;
using System.Xml.Schema;
using Sagain.Api;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Resource;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;
using Feature = Sagain.Lib.Feature;

namespace Sagain.Event;

/// <summary>
/// Reads a document from an <see cref="XmlReader"/> and sends it to a receiver as tree events,
/// the way Saxon's Java <c>ReceivingContentHandler</c> turns a SAX parser's events into receiver
/// events.
/// </summary>
/// <remarks>
/// <para>
/// The events are the ones Saxon's Java sends for the same document: adjacent text is merged and
/// sent as one whole text node, whitespace-only text is compressed (except as the only content of
/// an element), whitespace outside the document element is left out, namespace declarations
/// aren't sent as attributes, every element carries all its in-scope namespaces, leading
/// whitespace is taken off processing-instruction data, and comments and processing
/// instructions inside the DTD are left out.
/// </para>
/// <para>
/// A reader made by <see cref="CreateReader(Configuration, TextReader, string)"/> reads the
/// external DTD and external entities through the configuration's resource resolvers, and
/// reports the types the DTD gives attributes, so DTD-declared ID and IDREF attributes are marked
/// as such (or given their types, with <see cref="Feature.RetainDtdAttributeTypes"/>). The
/// reader only knows an attribute's type when its element is declared too, and reports IDREFS,
/// NMTOKENS and ENTITIES as IDREF, NMTOKEN and ENTITY; the declarations in the DTD's text
/// (<see cref="DtdAttributeList"/>) fill these gaps (ARCHITECTURE.md). Nodes from an external
/// entity have the entity's URI as their system ID, as with SAX, but entity references aren't
/// reported, so elements at the top of an entity aren't marked as such. Unparsed entities
/// aren't sent. Line and column numbers are where the reader places a node, which for an
/// element is its name rather than the end of its start tag as with SAX.
/// </para>
/// </remarks>
internal static class XmlReaderSender
{
    // XmlReader looks up the encoding a document's XML declaration names with
    // Encoding.GetEncoding, which on .NET 6 and later knows only the Unicode encodings, ASCII and
    // ISO-8859-1 unless the code pages are registered (ARCHITECTURE.md).
    static XmlReaderSender() => JavaCharsets.RegisterCodePages();

    /// <summary>
    /// Reads a whole document from <paramref name="reader"/> and sends it to
    /// <paramref name="receiver"/>, opening and closing the receiver.
    /// </summary>
    /// <param name="reader">The reader, positioned at the start of the document.</param>
    /// <param name="receiver">The receiver; its pipeline configuration must be set.</param>
    /// <param name="systemId">The document's system identifier (its URI), or null.</param>
    /// <exception cref="XPathException">
    /// The document isn't well-formed (SXXP0003), or the receiver reports an error.
    /// </exception>
    public static void Send(XmlReader reader, IReceiver receiver, string? systemId) => Send(reader, receiver, systemId, false);

    /// <summary>
    /// Sends the events of a whole document, or of an external parsed entity (any number of
    /// elements, and text, comments and processing instructions, between them), to a receiver.
    /// </summary>
    /// <param name="reader">The reader, positioned at the start.</param>
    /// <param name="receiver">Where the events go.</param>
    /// <param name="systemId">The document's URI, or null.</param>
    /// <param name="fragment">Whether the input is an external parsed entity (read with
    /// <see cref="ConformanceLevel.Fragment"/>), whose text outside elements is kept.</param>
    /// <exception cref="XPathException">It isn't well-formed (SXXP0003).</exception>
    public static void Send(XmlReader reader, IReceiver receiver, string? systemId, bool fragment)
    {
        if (reader is null)
        {
            throw new ArgumentNullException(nameof(reader));
        }

        if (receiver is null)
        {
            throw new ArgumentNullException(nameof(receiver));
        }

        try
        {
            new Handler(reader, receiver, systemId, fragment).Run();
        }
        catch (XmlException e)
        {
            throw new XPathException("Error reported by XML parser: " + e.Message, e).WithErrorCode("SXXP0003");
        }
    }

    /// <summary>
    /// Reader settings that read a DTD (for entities and attribute defaults) but fetch nothing
    /// outside the document, and cap entity expansion at ten million characters (against
    /// "billion laughs" documents).
    /// </summary>
    public static XmlReaderSettings MakeReaderSettings() => new()
    {
        DtdProcessing = DtdProcessing.Parse,
        XmlResolver = null,
        MaxCharactersFromEntities = 10_000_000,
        IgnoreWhitespace = false,
        IgnoreComments = false,
        IgnoreProcessingInstructions = false,
        CloseInput = false,
    };

    /// <summary>
    /// The reader settings Saxon's parsing uses: as <see cref="MakeReaderSettings()"/>, but the
    /// external DTD and external entities are read through the configuration's resource
    /// resolvers (<see cref="EntityResolverWrappingResourceResolver"/>: only <c>file:</c> URIs
    /// unless <see cref="Configuration.ResourceResolver"/> reads others), as the Java's parser
    /// reads them.
    /// </summary>
    /// <param name="config">The configuration.</param>
    public static XmlReaderSettings MakeReaderSettings(Configuration config)
    {
        var settings = MakeReaderSettings();
        settings.XmlResolver = new EntityResolverWrappingResourceResolver(config);
        return settings;
    }

    /// <summary>
    /// Makes the reader <see cref="Configuration.BuildDocumentTree(TextReader, string)"/> and
    /// the other parsing methods read a document with (<see cref="MakeReaderSettings(Configuration)"/>),
    /// which also reports the types the DTD gives attributes, so that
    /// <see cref="Send(XmlReader, IReceiver, string)"/> can mark ID and IDREF attributes.
    /// </summary>
    /// <param name="config">The configuration.</param>
    /// <param name="input">The document's text.</param>
    /// <param name="systemId">The document's URI, or null.</param>
    public static XmlReader CreateReader(Configuration config, TextReader input, string? systemId) =>
        WithDtdTypes(XmlReader.Create(input, MakeReaderSettings(config), systemId));

    /// <summary>
    /// Makes the reader for a document's bytes, detecting the encoding as XML does:
    /// <see cref="CreateReader(Configuration, TextReader, string)"/>.
    /// </summary>
    /// <param name="config">The configuration.</param>
    /// <param name="input">The document's bytes.</param>
    /// <param name="systemId">The document's URI, or null.</param>
    public static XmlReader CreateReader(Configuration config, Stream input, string? systemId) =>
        WithDtdTypes(XmlReader.Create(input, MakeReaderSettings(config), systemId));

    // XmlValidatingReader is the only reader in the base library that reports the type a DTD
    // gives an attribute (its SchemaType). Validity errors are ignored, as a non-validating SAX
    // parser does; well-formedness errors still fail the parse.
#pragma warning disable CS0618 // XmlValidatingReader is obsolete
    private static XmlValidatingReader WithDtdTypes(XmlReader reader)
    {
        var validating = new XmlValidatingReader(reader)
        {
            ValidationType = ValidationType.DTD,
        };
        // (Entity references aren't reported, EntityHandling.ExpandCharEntities: with it the
        // validating reader hangs on a document that uses an entity.)
        validating.ValidationEventHandler += (_, _) => { };
        return validating;
    }

    // The type the DTD gives the attribute the reader is on (ID, IDREF, NMTOKEN, ... or CDATA),
    // or null if the reader doesn't say (it's undeclared, or its element is).
    private static XmlTokenizedType? DtdAttributeType(XmlReader reader) =>
        reader is XmlValidatingReader v && v.SchemaType is XmlSchemaDatatype t ? t.TokenizedType : null;

    private static bool ReportsDtdTypes(XmlReader reader) => reader is XmlValidatingReader;
#pragma warning restore CS0618

    // The state of one parse: Java's ReceivingContentHandler.
    private sealed class Handler(XmlReader reader, IReceiver receiver, string? systemId, bool fragment)
    {
        private readonly Stack<NamespaceMap> _namespaceStack = new();
        private readonly Stack<int> _elementDepthWithinEntity = new();
        private readonly Dictionary<string, Dictionary<string, INodeName>> _nameCache = new(StringComparer.Ordinal);
        private readonly IXmlLineInfo? _lineInfo = reader as IXmlLineInfo;
        private Dictionary<string, INodeName>? _noNamespaceNameCache;
        private NamespaceMap _currentNamespaceMap = NamespaceMap.Empty;
        private char[] _buffer = new char[512];
        private int _charsUsed;
        private ILocation _lastTextNodeLocator = Loc.None;
        private bool _afterStartTag = true;
        private int _levelInEntity;
        private int _defaultedAttributesAction;
        private bool _lineNumbering;
        private bool _retainDtdAttributeTypes;
        private string? _documentBaseUri;
        private string? _internalSubset;
        private string? _externalSubset;
        private DtdAttributeList? _attributeList;

        private ILocation CurrentLocation =>
            _lineInfo is not null && _lineInfo.HasLineInfo()
                ? new Loc(CurrentSystemId, _lineInfo.LineNumber, _lineInfo.LinePosition)
                : new Loc(CurrentSystemId, -1, -1);

        // Inside an external entity, the entity's URI (as the Java's SAX locator gives it);
        // otherwise the document's. (The reader gives the document's URI in its own form.)
        private string? CurrentSystemId
        {
            get
            {
                var baseUri = reader.BaseURI;
                return baseUri.Length == 0 || baseUri == _documentBaseUri ? systemId : baseUri;
            }
        }

        public void Run()
        {
            var pipe = receiver.PipelineConfiguration;
            var config = pipe.Configuration;
            if (!config.ExpandAttributeDefaults)
            {
                _defaultedAttributesAction = -1;
            }
            else if (config.MarkDefaultedAttributes)
            {
                _defaultedAttributesAction = 1;
            }

            _lineNumbering = config.LineNumbering;
            _retainDtdAttributeTypes = config.GetBooleanProperty(Feature.RetainDtdAttributeTypes);
            StartDocument();
            while (reader.Read())
            {
                _documentBaseUri ??= reader.BaseURI;
                switch (reader.NodeType)
                {
                    case XmlNodeType.Element:
                        StartElement();
                        if (reader.IsEmptyElement)
                        {
                            EndElement();
                        }

                        break;
                    case XmlNodeType.EndElement:
                        EndElement();
                        break;
                    case XmlNodeType.Text:
                    case XmlNodeType.CDATA:
                    case XmlNodeType.Whitespace:
                    case XmlNodeType.SignificantWhitespace:
                        if (_namespaceStack.Count > 1 || fragment)
                        {
                            // SAX reports no whitespace outside the document element (an
                            // external parsed entity's text is all content)
                            Characters(reader.Value);
                        }

                        break;
                    case XmlNodeType.Comment:
                        Comment(reader.Value);
                        break;
                    case XmlNodeType.ProcessingInstruction:
                        ProcessingInstruction(reader.Name, reader.Value);
                        break;
                    case XmlNodeType.EntityReference:
                        if (reader.CanResolveEntity)
                        {
                            _elementDepthWithinEntity.Push(_levelInEntity);
                            _levelInEntity = 0;
                            reader.ResolveEntity();
                        }

                        break;
                    case XmlNodeType.EndEntity:
                        _levelInEntity = _elementDepthWithinEntity.Pop();
                        break;
                    case XmlNodeType.DocumentType:
                        if (ReportsDtdTypes(reader))
                        {
                            _internalSubset = reader.Value;
                            _externalSubset = reader.GetAttribute("SYSTEM");
                        }

                        break;
                    default:
                        // the XML declaration and the DTD: the DTD's comments and processing
                        // instructions are inside it, so none are reported
                        break;
                }
            }

            EndDocument();
        }

        private void StartDocument()
        {
            _charsUsed = 0;
            _currentNamespaceMap = NamespaceMap.Empty;
            _namespaceStack.Clear();
            _namespaceStack.Push(_currentNamespaceMap);
            if (systemId is not null)
            {
                receiver.SystemId = systemId;
            }

            receiver.Open();
            receiver.StartDocument(ReceiverOption.None);
        }

        private void EndDocument()
        {
            Flush(true);
            receiver.EndDocument();
            receiver.Close();
        }

        private void StartElement()
        {
            Flush(true);
            var location = CurrentLocation;
            var uri = reader.NamespaceURI;
            var localName = reader.LocalName;
            var rawName = reader.Name;
            List<(string Uri, string Local, string QName, string Value, bool Defaulted, XmlTokenizedType Type)>? atts = null;
            if (reader.MoveToFirstAttribute())
            {
                do
                {
                    if (reader.NamespaceURI == NamespaceUri.Xmlns.ToString())
                    {
                        // a namespace declaration (Java's startPrefixMapping)
                        var prefix = reader.Prefix.Length == 0 ? string.Empty : reader.LocalName;
                        if (prefix != "xmlns")
                        {
                            _currentNamespaceMap = _currentNamespaceMap.Bind(prefix, NamespaceUri.Of(reader.Value));
                        }
                    }
                    else
                    {
                        atts ??= [];
                        atts.Add((reader.NamespaceURI, reader.LocalName, reader.Name, reader.Value, reader.IsDefault, AttributeType(rawName)));
                    }
                }
                while (reader.MoveToNextAttribute());
                reader.MoveToElement();
            }

            var options = ReceiverOption.NamespaceOk | ReceiverOption.AllNamespaces;
            if (_levelInEntity == 0)
            {
                options |= ReceiverOption.TopInEntity;
            }

            var elementName = GetNodeName(uri, localName, rawName);
            var attributes = atts is null ? EmptyAttributeMap.Instance : MakeAttributeMap(atts, location);
            receiver.StartElement(elementName, Untyped.Instance, attributes, _currentNamespaceMap, location, options);
            _levelInEntity++;
            _namespaceStack.Push(_currentNamespaceMap);
            _afterStartTag = true;
        }

        private IAttributeMap MakeAttributeMap(
            List<(string Uri, string Local, string QName, string Value, bool Defaulted, XmlTokenizedType Type)> atts, ILocation location)
        {
            var list = new List<AttributeInfo>(atts.Count);
            foreach (var (uri, local, qname, value, defaulted, type) in atts)
            {
                var properties = ReceiverOption.NamespaceOk;
                if (defaulted)
                {
                    // the attribute comes from a default in the DTD
                    if (_defaultedAttributesAction == -1)
                    {
                        continue;
                    }

                    if (_defaultedAttributesAction == 1)
                    {
                        properties |= ReceiverOption.DefaultedValue;
                    }
                }

                var attCode = GetNodeName(uri, local, qname);
                ISimpleType typeCode = BuiltInAtomicType.UntypedAtomic;
                if (_retainDtdAttributeTypes)
                {
                    typeCode = RetainedType(type);
                }
                else if (type is XmlTokenizedType.ID)
                {
                    properties |= ReceiverOption.IsId;
                }
                else if (type is XmlTokenizedType.IDREF or XmlTokenizedType.IDREFS)
                {
                    properties |= ReceiverOption.IsIdref;
                }

                list.Add(new AttributeInfo(attCode, typeCode, value, location, properties));
            }

            return SequenceTool.AttributeMapFromList(list);
        }

        // The type the Java gives a DTD attribute type with Feature.RetainDtdAttributeTypes.
        // (Where the reader reports IDREFS, NMTOKENS or ENTITIES as IDREF, NMTOKEN or ENTITY
        // and the DTD's text doesn't say which, AttributeType has guessed from the value.)
        private static ISimpleType RetainedType(XmlTokenizedType type) => type switch
        {
            XmlTokenizedType.ID => BuiltInAtomicType.Id,
            XmlTokenizedType.IDREF => BuiltInAtomicType.IdRef,
            XmlTokenizedType.IDREFS => BuiltInListType.Idrefs,
            XmlTokenizedType.NMTOKEN or XmlTokenizedType.ENUMERATION => BuiltInAtomicType.Nmtoken,
            XmlTokenizedType.NMTOKENS => BuiltInListType.Nmtokens,
            XmlTokenizedType.ENTITY => BuiltInAtomicType.Entity,
            XmlTokenizedType.ENTITIES => BuiltInListType.Entities,
            // CDATA; and NOTATION, for which the Java throws (SAXON-BUGS.md)
            _ => BuiltInAtomicType.UntypedAtomic,
        };

        // Java's getNodeName: a cache of names per namespace, keyed by the lexical QName so the
        // prefix is kept.
        private INodeName GetNodeName(string uri, string localName, string rawName)
        {
            var map2 = uri.Length == 0 ? _noNamespaceNameCache : _nameCache.TryGetValue(uri, out var m) ? m : null;
            if (map2 is null)
            {
                map2 = new Dictionary<string, INodeName>(50, StringComparer.Ordinal);
                _nameCache[uri] = map2;
                if (uri.Length == 0)
                {
                    _noNamespaceNameCache = map2;
                }
            }

            if (!map2.TryGetValue(rawName, out var n))
            {
                n = uri.Length == 0
                    ? new NoNamespaceName(localName)
                    : new FingerprintedQName(NameChecker.GetPrefix(rawName), NamespaceUri.Of(uri), localName);
                map2[rawName] = n;
            }

            return n;
        }

        // The type the DTD gives the attribute the reader is on: as the reader reports it, or as
        // the DTD's text declares it if the reader doesn't say (DtdAttributeList).
        private XmlTokenizedType AttributeType(string elementName)
        {
            var type = DtdAttributeType(reader);
            if (type is not null && !(_retainDtdAttributeTypes && type is XmlTokenizedType.IDREF or XmlTokenizedType.NMTOKEN or XmlTokenizedType.ENTITY))
            {
                return type.Value;
            }
            if (_internalSubset is not null)
            {
                _attributeList ??= ReadAttributeList();
                if (_attributeList.TryGetType(elementName, reader.Name, out var declared))
                {
                    return declared;
                }
            }
            if (type is null)
            {
                return XmlTokenizedType.CDATA;
            }
            // IDREF, NMTOKEN or ENTITY from the reader, which may be the list type: only the list
            // type allows more than one token
            return reader.Value.IndexOf(' ') < 0 ? type.Value : type.Value switch
            {
                XmlTokenizedType.IDREF => XmlTokenizedType.IDREFS,
                XmlTokenizedType.NMTOKEN => XmlTokenizedType.NMTOKENS,
                _ => XmlTokenizedType.ENTITIES,
            };
        }

        private DtdAttributeList ReadAttributeList()
        {
            var list = new DtdAttributeList();
            list.Add(_internalSubset!);
            if (_externalSubset is not null)
            {
                // the parser has read it already; it's read again as text
                try
                {
                    var resolver = new EntityResolverWrappingResourceResolver(receiver.PipelineConfiguration.Configuration);
                    var uri = resolver.ResolveUri(
                        string.IsNullOrEmpty(_documentBaseUri) ? null : new Uri(_documentBaseUri), _externalSubset);
                    using var stream = (Stream)resolver.GetEntity(uri, null, typeof(Stream));
                    // (the declarations' names are read rightly whatever ASCII-based encoding
                    // a text declaration names)
                    using var text = new StreamReader(stream, System.Text.Encoding.UTF8, true);
                    list.Add(text.ReadToEnd());
                }
                catch (Exception e) when (e is IOException or XmlException or UriFormatException or UnauthorizedAccessException)
                {
                    // as if it had no declarations
                }
            }
            return list;
        }

        private void EndElement()
        {
            Flush(!_afterStartTag);
            _levelInEntity--;
            receiver.EndElement();
            _afterStartTag = false;
            _namespaceStack.Pop();
            _currentNamespaceMap = _namespaceStack.Peek();
        }

        private void Characters(string text)
        {
            var length = text.Length;
            if (length == 0)
            {
                return;
            }

            var needed = _charsUsed + length;
            if (needed > _buffer.Length)
            {
                var newLength = _buffer.Length;
                while (needed > newLength)
                {
                    newLength *= 2;
                }

                Array.Resize(ref _buffer, newLength);
            }

            text.CopyTo(0, _buffer, _charsUsed, length);
            _charsUsed += length;
            if (_lineNumbering)
            {
                _lastTextNodeLocator = CurrentLocation;
            }
        }

        private void ProcessingInstruction(string name, string remainder)
        {
            Flush(true);
            if (!NameChecker.IsValidNCName(name))
            {
                throw new XPathException("Invalid processing instruction name (" + name + ')');
            }

            var data = Whitespace.RemoveLeadingWhitespace(StringView.Tidy(remainder));
            receiver.ProcessingInstruction(name, data, CurrentLocation, ReceiverOption.None);
        }

        private void Comment(string content)
        {
            Flush(true);
            receiver.Comment(StringView.Of(content), CurrentLocation, ReceiverOption.None);
        }

        private void Flush(bool compress)
        {
            if (_charsUsed > 0)
            {
                var content = StringTool.Compress(_buffer, 0, _charsUsed, compress);
                // Without line numbering, the Java's text location is its live SAX locator, so
                // where the parser is when the text is flushed
                receiver.Characters(content, _lineNumbering ? _lastTextNodeLocator : CurrentLocation, ReceiverOption.WholeTextNode);
                _charsUsed = 0;
            }
        }
    }
}
