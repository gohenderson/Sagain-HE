// New in the port: sends what a System.Xml.XmlReader reads to a receiver, doing the job of Java's
// Sender and ReceivingContentHandler (net/sf/saxon/event/ReceivingContentHandler.java, Saxon-HE 13.1)
// for a SAX parser.
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Xml;
using Saxon.Api;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Str;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Event;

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
/// What an <see cref="XmlReader"/> can't tell, and so isn't sent: the types a DTD gives
/// attributes (so DTD-declared ID and IDREF attributes aren't marked as such; <c>xml:id</c>
/// still works) and unparsed entities. Elements at the top of an entity are only marked as such
/// when the reader reports entity references (an <see cref="XmlReader"/> made by
/// <see cref="XmlReader.Create(TextReader, XmlReaderSettings)"/> expands them without
/// saying). Line and column numbers are where the reader places a node, which for an element is
/// its name rather than the end of its start tag as with SAX.
/// </para>
/// </remarks>
public static class XmlReaderSender
{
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
    /// The settings <see cref="Configuration.BuildDocumentTree(TextReader, string)"/> reads
    /// with: a DTD is read (for entities and attribute defaults) but nothing outside the
    /// document is fetched, so external entities and an external DTD are not read, and entity
    /// expansion is capped at ten million characters (against "billion laughs" documents).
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

        private ILocation CurrentLocation =>
            _lineInfo is not null && _lineInfo.HasLineInfo()
                ? new Loc(systemId, _lineInfo.LineNumber, _lineInfo.LinePosition)
                : new Loc(systemId, -1, -1);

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
            StartDocument();
            while (reader.Read())
            {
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
            List<(string Uri, string Local, string QName, string Value, bool Defaulted)>? atts = null;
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
                        atts.Add((reader.NamespaceURI, reader.LocalName, reader.Name, reader.Value, reader.IsDefault));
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
            List<(string Uri, string Local, string QName, string Value, bool Defaulted)> atts, ILocation location)
        {
            var list = new List<AttributeInfo>(atts.Count);
            foreach (var (uri, local, qname, value, defaulted) in atts)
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
                list.Add(new AttributeInfo(attCode, BuiltInAtomicType.UntypedAtomic, value, location, properties));
            }

            return SequenceTool.AttributeMapFromList(list);
        }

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
