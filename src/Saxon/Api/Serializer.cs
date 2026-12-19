// Ported from net/sf/saxon/s9api/Serializer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Query;
using Sagain.Serialize;
using Sagain.Str;
using Sagain.Trans;

namespace Sagain.Api;

/// <summary>
/// A destination that serializes the result: to a <see cref="TextWriter"/>, a
/// <see cref="Stream"/> or a file, with serialization parameters set here.
/// </summary>
/// <remarks>
/// The Java's <c>Writer</c>, <c>OutputStream</c> and <c>File</c> are <see cref="TextWriter"/>,
/// <see cref="Stream"/> and <see cref="FileInfo"/>; bytes are written in the <c>encoding</c>
/// parameter's encoding (UTF-8 by default). <c>java.util.Properties</c> is the port's
/// <see cref="OutputProperties"/>. <c>getXMLStreamWriter()</c> and <c>getContentHandler()</c>
/// (StAX and SAX interfaces) aren't ported. The <see cref="Property"/> enum's names are .NET
/// names, and <see cref="PropertyClarkName"/> gives a parameter's name.
/// </remarks>
public class Serializer : AbstractDestination
{
    private Processor _processor;
    private readonly Dictionary<string, string> _properties = new(StringComparer.Ordinal);
    private CharacterMapIndex? _characterMapIndex;
    private bool _mustClose;
    private TextWriter? _writer;
    private Stream? _stream;
    private string? _systemId;
    private UnicodeWriterToWriter? _previousWriter;

    private static readonly Dictionary<string, Property> StandardProperties = MakeStandardProperties();

    /// <summary>The serialization parameters.</summary>
#pragma warning disable CA1034 // A nested enum, as in the Java
    public enum Property
#pragma warning restore CA1034
    {
#pragma warning disable CS1591 // The parameters are described in the serialization specification and Saxon's documentation.
        AllowDuplicateNames,
        ByteOrderMark,
        Canonical,
        CdataSectionElements,
        DoctypePublic,
        DoctypeSystem,
        Encoding,
        EscapeSolidus,
        EscapeUriAttributes,
        HtmlVersion,
        IncludeContentType,
        Indent,
        ItemSeparator,
        JsonLines,
        JsonNodeOutputMethod,
        MediaType,
        Method,
        NormalizationForm,
        OmitXmlDeclaration,
        Standalone,
        SuppressIndentation,
        UndeclarePrefixes,
        UseCharacterMaps,
        Version,
        BuildTree,
        SaxonAttributeOrder,
        SaxonCanonical,
        SaxonCharacterRepresentation,
        SaxonConditionalCdata,
        SaxonDoubleSpace,
        SaxonIndentSpaces,
        SaxonInternalDtdSubset,
        SaxonLineLength,
        SaxonNewline,
        SaxonPropertyOrder,
        SaxonRecognizeBinary,
        SaxonRequireWellFormed,
        SaxonSingleQuotes,
        SaxonSpecVersion,
        SaxonSupplySourceLocator,
        SaxonWrap,
#pragma warning restore CS1591
    }

    /// <summary>The name of a serialization parameter, in Clark notation (<c>{uri}local</c> for Saxon's).</summary>
    /// <param name="prop">The parameter.</param>
    public static string PropertyClarkName(Property prop) => prop switch
    {
        Property.AllowDuplicateNames => SaxonOutputKeys.AllowDuplicateNames,
        Property.ByteOrderMark => SaxonOutputKeys.ByteOrderMark,
        Property.Canonical => SaxonOutputKeys.Canonical,
        Property.CdataSectionElements => OutputKeys.CdataSectionElements,
        Property.DoctypePublic => OutputKeys.DoctypePublic,
        Property.DoctypeSystem => OutputKeys.DoctypeSystem,
        Property.Encoding => OutputKeys.Encoding,
        Property.EscapeSolidus => SaxonOutputKeys.EscapeSolidus,
        Property.EscapeUriAttributes => SaxonOutputKeys.EscapeUriAttributes,
        Property.HtmlVersion => SaxonOutputKeys.HtmlVersion,
        Property.IncludeContentType => SaxonOutputKeys.IncludeContentType,
        Property.Indent => OutputKeys.Indent,
        Property.ItemSeparator => SaxonOutputKeys.ItemSeparator,
        Property.JsonLines => SaxonOutputKeys.JsonLines,
        Property.JsonNodeOutputMethod => SaxonOutputKeys.JsonNodeOutputMethod,
        Property.MediaType => OutputKeys.MediaType,
        Property.Method => OutputKeys.Method,
        Property.NormalizationForm => SaxonOutputKeys.NormalizationForm,
        Property.OmitXmlDeclaration => OutputKeys.OmitXmlDeclaration,
        Property.Standalone => OutputKeys.Standalone,
        Property.SuppressIndentation => SaxonOutputKeys.SuppressIndentation,
        Property.UndeclarePrefixes => SaxonOutputKeys.UndeclarePrefixes,
        Property.UseCharacterMaps => SaxonOutputKeys.UseCharacterMaps,
        Property.Version => OutputKeys.Version,
        Property.BuildTree => SaxonOutputKeys.BuildTree,
        Property.SaxonAttributeOrder => SaxonOutputKeys.AttributeOrder,
        Property.SaxonCanonical => SaxonOutputKeys.Canonical,
        Property.SaxonCharacterRepresentation => SaxonOutputKeys.CharacterRepresentation,
        Property.SaxonConditionalCdata => SaxonOutputKeys.ConditionalCdata,
        Property.SaxonDoubleSpace => SaxonOutputKeys.DoubleSpace,
        Property.SaxonIndentSpaces => SaxonOutputKeys.IndentSpaces,
        Property.SaxonInternalDtdSubset => SaxonOutputKeys.InternalDtdSubset,
        Property.SaxonLineLength => SaxonOutputKeys.LineLength,
        Property.SaxonNewline => SaxonOutputKeys.Newline,
        Property.SaxonPropertyOrder => SaxonOutputKeys.PropertyOrder,
        Property.SaxonRecognizeBinary => SaxonOutputKeys.RecognizeBinary,
        Property.SaxonRequireWellFormed => SaxonOutputKeys.RequireWellFormed,
        Property.SaxonSingleQuotes => SaxonOutputKeys.SingleQuotes,
        Property.SaxonSpecVersion => SaxonOutputKeys.SpecVersion,
        Property.SaxonSupplySourceLocator => SaxonOutputKeys.SupplySourceLocator,
        Property.SaxonWrap => SaxonOutputKeys.Wrap,
        _ => throw new ArgumentOutOfRangeException(nameof(prop)),
    };

    /// <summary>A serialization parameter's name as a QName.</summary>
    /// <param name="prop">The parameter.</param>
    public static QName PropertyQName(Property prop) => QName.FromClarkName(PropertyClarkName(prop));

#pragma warning disable CA1707, IDE1006 // Named as in SaxonCS

    /// <summary>The serialization parameter <see cref="Property.AllowDuplicateNames"/>.</summary>
    public static readonly QName ALLOW_DUPLICATE_NAMES = PropertyQName(Property.AllowDuplicateNames);

    /// <summary>The serialization parameter <see cref="Property.BuildTree"/>.</summary>
    public static readonly QName BUILD_TREE = PropertyQName(Property.BuildTree);

    /// <summary>The serialization parameter <see cref="Property.ByteOrderMark"/>.</summary>
    public static readonly QName BYTE_ORDER_MARK = PropertyQName(Property.ByteOrderMark);

    /// <summary>The serialization parameter <see cref="Property.CdataSectionElements"/>.</summary>
    public static readonly QName CDATA_SECTION_ELEMENTS = PropertyQName(Property.CdataSectionElements);

    /// <summary>The serialization parameter <see cref="Property.DoctypePublic"/>.</summary>
    public static readonly QName DOCTYPE_PUBLIC = PropertyQName(Property.DoctypePublic);

    /// <summary>The serialization parameter <see cref="Property.DoctypeSystem"/>.</summary>
    public static readonly QName DOCTYPE_SYSTEM = PropertyQName(Property.DoctypeSystem);

    /// <summary>The serialization parameter <see cref="Property.Encoding"/>.</summary>
    public static readonly QName ENCODING = PropertyQName(Property.Encoding);

    /// <summary>The serialization parameter <see cref="Property.EscapeUriAttributes"/>.</summary>
    public static readonly QName ESCAPE_URI_ATTRIBUTES = PropertyQName(Property.EscapeUriAttributes);

    /// <summary>The serialization parameter <see cref="Property.HtmlVersion"/>.</summary>
    public static readonly QName HTML_VERSION = PropertyQName(Property.HtmlVersion);

    /// <summary>The serialization parameter <see cref="Property.IncludeContentType"/>.</summary>
    public static readonly QName INCLUDE_CONTENT_TYPE = PropertyQName(Property.IncludeContentType);

    /// <summary>The serialization parameter <see cref="Property.Indent"/>.</summary>
    public static readonly QName INDENT = PropertyQName(Property.Indent);

    /// <summary>The serialization parameter <see cref="Property.ItemSeparator"/>.</summary>
    public static readonly QName ITEM_SEPARATOR = PropertyQName(Property.ItemSeparator);

    /// <summary>The serialization parameter <see cref="Property.MediaType"/>.</summary>
    public static readonly QName MEDIA_TYPE = PropertyQName(Property.MediaType);

    /// <summary>The serialization parameter <see cref="Property.Method"/>.</summary>
    public static readonly QName METHOD = PropertyQName(Property.Method);

    /// <summary>The serialization parameter <c>saxon:next-in-chain</c>.</summary>
    public static readonly QName NEXT_IN_CHAIN = QName.FromClarkName(SaxonOutputKeys.NextInChain);

    /// <summary>The serialization parameter <see cref="Property.NormalizationForm"/>.</summary>
    public static readonly QName NORMALIZATION_FORM = PropertyQName(Property.NormalizationForm);

    /// <summary>The serialization parameter <see cref="Property.OmitXmlDeclaration"/>.</summary>
    public static readonly QName OMIT_XML_DECLARATION = PropertyQName(Property.OmitXmlDeclaration);

    /// <summary>The serialization parameter <see cref="Property.SaxonAttributeOrder"/>.</summary>
    public static readonly QName SAXON_ATTRIBUTE_ORDER = PropertyQName(Property.SaxonAttributeOrder);

    /// <summary>The serialization parameter <see cref="Property.SaxonCanonical"/>.</summary>
    public static readonly QName SAXON_CANONICAL = PropertyQName(Property.SaxonCanonical);

    /// <summary>The serialization parameter <see cref="Property.SaxonCharacterRepresentation"/>.</summary>
    public static readonly QName SAXON_CHARACTER_REPRESENTATION = PropertyQName(Property.SaxonCharacterRepresentation);

    /// <summary>The serialization parameter <see cref="Property.SaxonDoubleSpace"/>.</summary>
    public static readonly QName SAXON_DOUBLE_SPACE = PropertyQName(Property.SaxonDoubleSpace);

    /// <summary>The serialization parameter <see cref="Property.SaxonIndentSpaces"/>.</summary>
    public static readonly QName SAXON_INDENT_SPACES = PropertyQName(Property.SaxonIndentSpaces);

    /// <summary>The serialization parameter <see cref="Property.SaxonLineLength"/>.</summary>
    public static readonly QName SAXON_LINE_LENGTH = PropertyQName(Property.SaxonLineLength);

    /// <summary>The serialization parameter <see cref="Property.SaxonNewline"/>.</summary>
    public static readonly QName SAXON_NEWLINE = PropertyQName(Property.SaxonNewline);

    /// <summary>The serialization parameter <see cref="Property.SaxonRecognizeBinary"/>.</summary>
    public static readonly QName SAXON_RECOGNIZE_BINARY = PropertyQName(Property.SaxonRecognizeBinary);

    /// <summary>The serialization parameter <see cref="Property.SaxonRequireWellFormed"/>.</summary>
    public static readonly QName SAXON_REQUIRE_WELL_FORMED = PropertyQName(Property.SaxonRequireWellFormed);

    /// <summary>The serialization parameter <see cref="Property.SaxonSpecVersion"/>.</summary>
    public static readonly QName SAXON_SPEC_VERSION = PropertyQName(Property.SaxonSpecVersion);

    /// <summary>The serialization parameter <c>saxon:suppress-indentation</c>, Saxon's name for <see cref="SUPPRESS_INDENTATION"/> before XSLT 3.0.</summary>
    public static readonly QName SAXON_SUPPRESS_INDENTATION = new(Sagain.Lib.NamespaceConstant.Saxon, "suppress-indentation");

    /// <summary>The serialization parameter <see cref="Property.SaxonWrap"/>.</summary>
    public static readonly QName SAXON_WRAP = PropertyQName(Property.SaxonWrap);

    /// <summary>The serialization parameter <see cref="Property.Standalone"/>.</summary>
    public static readonly QName STANDALONE = PropertyQName(Property.Standalone);

    /// <summary>The serialization parameter <see cref="Property.SaxonSupplySourceLocator"/>.</summary>
    public static readonly QName SUPPLY_SOURCE_LOCATOR = PropertyQName(Property.SaxonSupplySourceLocator);

    /// <summary>The serialization parameter <see cref="Property.SuppressIndentation"/>.</summary>
    public static readonly QName SUPPRESS_INDENTATION = PropertyQName(Property.SuppressIndentation);

    /// <summary>The serialization parameter <see cref="Property.UndeclarePrefixes"/>.</summary>
    public static readonly QName UNDECLARE_PREFIXES = PropertyQName(Property.UndeclarePrefixes);

    /// <summary>The serialization parameter <see cref="Property.UseCharacterMaps"/>.</summary>
    public static readonly QName USE_CHARACTER_MAPS = PropertyQName(Property.UseCharacterMaps);

    /// <summary>The serialization parameter <see cref="Property.Version"/>.</summary>
    public static readonly QName VERSION = PropertyQName(Property.Version);

#pragma warning restore CA1707, IDE1006

    /// <summary>The parameter with a name in Clark notation, or null if there's none.</summary>
    /// <param name="name">The name.</param>
    public static Property? GetPropertyByName(string name) =>
        StandardProperties.TryGetValue(name, out var p) ? p : null;

    private static Dictionary<string, Property> MakeStandardProperties()
    {
        var map = new Dictionary<string, Property>(StringComparer.Ordinal);
        foreach (Property p in Enum.GetValues(typeof(Property)))
        {
            // As in the Java, the later of two properties with the same name wins.
            map[PropertyClarkName(p)] = p;
        }
        return map;
    }

    /// <summary>A serializer for a processor, with no destination yet.</summary>
    /// <param name="processor">The processor.</param>
    internal Serializer(Processor processor)
    {
        _processor = processor ?? throw new ArgumentNullException(nameof(processor));
    }

    /// <summary>The processor.</summary>
    public Processor Processor
    {
        get => _processor;
        set => _processor = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Sets several serialization parameters, keeping any others.</summary>
    /// <param name="suppliedProperties">The parameters, by Clark name.</param>
    internal void SetOutputProperties(OutputProperties suppliedProperties)
    {
        if (suppliedProperties is null)
        {
            throw new ArgumentNullException(nameof(suppliedProperties));
        }
        foreach (var name in suppliedProperties.PropertyNames)
        {
            _properties[name] = suppliedProperties.GetProperty(name)!;
        }
    }

    /// <summary>Sets several serialization parameters and character maps.</summary>
    /// <param name="suppliedProperties">The parameters.</param>
    internal void SetOutputProperties(SerializationProperties suppliedProperties)
    {
        if (suppliedProperties is null)
        {
            throw new ArgumentNullException(nameof(suppliedProperties));
        }
        SetOutputProperties(suppliedProperties.Properties);
        SetCharacterMap(suppliedProperties.CharacterMapIndex);
    }

    /// <summary>Sets whether the output stream or writer is closed when the serialization ends.</summary>
    /// <param name="value">Whether to close it.</param>
    public void SetCloseOnCompletion(bool value) => _mustClose = value;

    /// <summary>Adds character maps, which <c>use-character-maps</c> can name.</summary>
    /// <param name="characterMap">The character maps.</param>
    internal void SetCharacterMap(CharacterMapIndex? characterMap)
    {
        var existingIndex = _characterMapIndex;
        if (existingIndex is null || existingIndex.IsEmpty)
        {
            existingIndex = characterMap;
        }
        else if (characterMap is not null && !characterMap.IsEmpty && existingIndex != characterMap)
        {
            existingIndex = existingIndex.Copy();
            foreach (var map in characterMap)
            {
                existingIndex.PutCharacterMap(map.Name, map);
            }
        }
        _characterMapIndex = existingIndex;
    }

    /// <summary>The character maps.</summary>
    internal CharacterMapIndex CharacterMapIndex => _characterMapIndex ??= new CharacterMapIndex();

    /// <summary>Sets a serialization parameter, or removes it if the value is null.</summary>
    /// <param name="property">The parameter.</param>
    /// <param name="value">The value, or null.</param>
    /// <exception cref="ArgumentException">The value isn't valid for the parameter.</exception>
    public void SetOutputProperty(Property property, string? value)
    {
        var sf = _processor.Implementation.SerializerFactory;
        try
        {
            value = sf.CheckOutputProperty(PropertyClarkName(property), value);
        }
        catch (XPathException e)
        {
            throw new ArgumentException(e.Message, e);
        }
        if (value is null)
        {
            _properties.Remove(PropertyClarkName(property));
        }
        else
        {
            _properties[PropertyClarkName(property)] = value;
        }
    }

    /// <summary>A serialization parameter's value, or null if it isn't set.</summary>
    /// <param name="property">The parameter.</param>
    public string? GetOutputProperty(Property property) =>
        _properties.TryGetValue(PropertyClarkName(property), out var v) ? v : null;

    /// <summary>
    /// Sets a serialization parameter by name, or removes it if the value is null; a parameter
    /// in no namespace or Saxon's namespace is checked.
    /// </summary>
    /// <param name="property">The parameter's name.</param>
    /// <param name="value">The value, or null.</param>
    /// <exception cref="ArgumentException">The parameter or value isn't valid.</exception>
    public void SetOutputProperty(QName property, string? value)
    {
        if (property is null)
        {
            throw new ArgumentNullException(nameof(property));
        }
        var sf = _processor.Implementation.SerializerFactory;
        var uri = property.NamespaceUri;
        if (uri.IsEmpty || uri.Equals(NamespaceUri.Saxon))
        {
            try
            {
                value = sf.CheckOutputProperty(property.ClarkName, value);
            }
            catch (XPathException e)
            {
                throw new ArgumentException(e.Message, e);
            }
            if (uri.Equals(NamespaceUri.Saxon) && property.LocalName == "next-in-chain")
            {
                throw new ArgumentException("saxon:next-in-chain is not a valid serialization property");
            }
        }
        var clarkName = property.ClarkName;
        if (value is null)
        {
            _properties.Remove(clarkName);
        }
        else
        {
            _properties[clarkName] = value;
        }
    }

    /// <summary>A serialization parameter's value by name, or null if it isn't set.</summary>
    /// <param name="property">The parameter's name.</param>
    public string? GetOutputProperty(QName property) =>
        _properties.TryGetValue((property ?? throw new ArgumentNullException(nameof(property))).ClarkName, out var v) ? v : null;

    /// <summary>Writes the output to a text writer, which isn't closed afterwards.</summary>
    /// <param name="writer">The writer.</param>
    public void SetOutputWriter(TextWriter writer)
    {
        _stream = null;
        _systemId = null;
        _writer = writer ?? throw new ArgumentNullException(nameof(writer));
        _mustClose = false;
        _previousWriter = null;
    }

    /// <summary>Writes the output to a stream, which isn't closed afterwards.</summary>
    /// <param name="stream">The stream.</param>
    public void SetOutputStream(Stream stream)
    {
        _writer = null;
        _systemId = null;
        _stream = stream ?? throw new ArgumentNullException(nameof(stream));
        _mustClose = false;
        _previousWriter = null;
    }

    /// <summary>Writes the output to a file, which is closed afterwards; its URI is the base URI.</summary>
    /// <param name="file">The file.</param>
    public void SetOutputFile(FileInfo file)
    {
        if (file is null)
        {
            throw new ArgumentNullException(nameof(file));
        }
        _stream = null;
        _writer = null;
        var uri = new Uri(file.FullName);
        _systemId = uri.AbsoluteUri;
        DestinationBaseUri = uri;
        _mustClose = true;
        _previousWriter = null;
    }

    /// <summary>Writes the output to a file, named by its path, which is closed afterwards; its URI is the base URI.</summary>
#pragma warning disable CA1044 // Write-only, as in SaxonCS
    public string OutputFile
    {
        set => SetOutputFile(new FileInfo(value ?? throw new ArgumentNullException(nameof(value))));
    }

    /// <summary>Writes the output to a stream, which isn't closed afterwards: <see cref="SetOutputStream"/>.</summary>
    public Stream OutputStream
    {
        set => SetOutputStream(value);
    }

    /// <summary>Writes the output to a text writer, which isn't closed afterwards: <see cref="SetOutputWriter"/>.</summary>
    public TextWriter OutputWriter
    {
        set => SetOutputWriter(value);
    }
#pragma warning restore CA1044

    /// <summary>The base URI of the output: <see cref="AbstractDestination.DestinationBaseUri"/>.</summary>
    public Uri? BaseUri
    {
        get => DestinationBaseUri;
        set => DestinationBaseUri = value;
    }

    /// <summary>The serializer as a destination: itself.</summary>
    public IDestination UnderlyingDestination => this;

    /// <summary>
    /// A character map, from code points to the strings that replace them, by the name that
    /// <c>use-character-maps</c> gives it; null if there is none.
    /// </summary>
    /// <param name="name">The map's name.</param>
    public IDictionary<int, string>? GetCharacterMap(QName name)
    {
        var map = CharacterMapIndex.GetCharacterMap((name ?? throw new ArgumentNullException(nameof(name))).StructuredQName);
        if (map is null)
        {
            return null;
        }
        var result = new Dictionary<int, string>(map.Mapping.Count);
        foreach (var e in map.Mapping)
        {
            result[e.Key] = e.Value;
        }
        return result;
    }

    /// <summary>
    /// Adds a character map, from code points to the strings that replace them, which
    /// <c>use-character-maps</c> can name. A map with the same name is replaced.
    /// </summary>
    /// <param name="name">The map's name.</param>
    /// <param name="charMap">The map.</param>
    public void SetCharacterMap(QName name, IDictionary<int, string> charMap)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        if (charMap is null)
        {
            throw new ArgumentNullException(nameof(charMap));
        }
        var index = new CharacterMapIndex();
        index.PutCharacterMap(name.StructuredQName, new CharacterMap(name.StructuredQName, new Dictionary<int, string>(charMap)));
        SetCharacterMap(index);
    }

    /// <summary>Serializes a node to the destination: <see cref="SerializeNode"/>.</summary>
    /// <param name="node">The node.</param>
    /// <exception cref="InvalidOperationException">No destination has been set.</exception>
    /// <exception cref="SaxonApiException">Serialization fails.</exception>
    public void SerializeXdmNode(XdmNode node) => SerializeNode(node);

    private bool HasOutput => _stream is not null || _writer is not null || _systemId is not null;

    /// <summary>Serializes a node to the destination.</summary>
    /// <param name="node">The node.</param>
    /// <exception cref="InvalidOperationException">No destination has been set.</exception>
    /// <exception cref="SaxonApiException">Serialization fails.</exception>
    public void SerializeNode(XdmNode node)
    {
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        if (!HasOutput)
        {
            throw new InvalidOperationException("Either an outputStream, or a Writer, or a File must be supplied");
        }
        try
        {
            var props = new SerializationProperties(LocallyDefinedProperties(), _characterMapIndex);
            var writer = OpenWriter(props);
            QueryResult.Serialize(node.UnderlyingNode, writer, props);
            FinishWriter(writer);
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>Serializes a value to the destination, then closes it.</summary>
    /// <param name="value">The value.</param>
    /// <exception cref="SaxonApiException">Serialization fails.</exception>
    public void SerializeXdmValue(XdmValue value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        if (value is XdmNode node)
        {
            SerializeNode(node);
        }
        else
        {
            try
            {
                var properties = new SerializationProperties(LocallyDefinedProperties(), _characterMapIndex);
                var writer = OpenWriter(properties);
                QueryResult.SerializeSequence(value.UnderlyingValue.Iterate(), _processor.Implementation,
                    writer, properties);
                FinishWriter(writer);
            }
            catch (XPathException e)
            {
                throw new SaxonApiException(e);
            }
        }
        CloseAndNotify();
    }

    /// <summary>Parses a source document and serializes it to the destination.</summary>
    /// <param name="source">The source.</param>
    /// <exception cref="SaxonApiException">Parsing or serialization fails.</exception>
    public void Serialize(Source source)
    {
        try
        {
            var sf = _processor.Implementation.SerializerFactory;
            var props = new SerializationProperties(LocallyDefinedProperties());
            var writer = OpenWriter(props);
            var tr = sf.GetReceiver(writer, props, _processor.Implementation.MakePipelineConfiguration());
            Sender.Send(source, tr, _processor.Implementation.ParseOptions);
            FinishWriter(writer);
            CloseAndNotify();
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>Parses a source document and serializes it to a string.</summary>
    /// <param name="source">The source.</param>
    /// <exception cref="SaxonApiException">Parsing or serialization fails.</exception>
    public string SerializeToString(Source source)
    {
        try
        {
            var sf = _processor.Implementation.SerializerFactory;
            var sw = new StringWriter();
            var tr = sf.GetReceiver(new UnicodeWriterToWriter(sw), new SerializationProperties(LocallyDefinedProperties()),
                _processor.Implementation.MakePipelineConfiguration());
            Sender.Send(source, tr, _processor.Implementation.ParseOptions);
            CloseAndNotify();
            return sw.ToString();
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>Serializes a value to a string.</summary>
    /// <param name="value">The value.</param>
    /// <exception cref="SaxonApiException">Serialization fails.</exception>
    public string SerializeToString(XdmValue value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        var sw = new StringWriter();
        var props = new SerializationProperties(LocallyDefinedProperties(), _characterMapIndex);
        try
        {
            QueryResult.SerializeSequence(value.UnderlyingValue.Iterate(), _processor.Implementation,
                new UnicodeWriterToWriter(sw), props);
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
        return sw.ToString();
    }

    /// <summary>Serializes a node to a string.</summary>
    /// <param name="node">The node.</param>
    /// <exception cref="SaxonApiException">Serialization fails.</exception>
    public string SerializeNodeToString(XdmNode node)
    {
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        var sw = new StringWriter();
        try
        {
            var props = new SerializationProperties(LocallyDefinedProperties(), _characterMapIndex);
            QueryResult.Serialize(node.UnderlyingNode, new UnicodeWriterToWriter(sw), props);
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
        return sw.ToString();
    }

    /// <summary>The destination: the <see cref="Stream"/>, <see cref="TextWriter"/> or <see cref="FileInfo"/>, or null.</summary>
    public object? OutputDestination
    {
        get
        {
            if (_stream is not null)
            {
                return _stream;
            }
            if (_writer is not null)
            {
                return _writer;
            }
            if (_systemId is not null)
            {
                try
                {
                    return new FileInfo(new Uri(_systemId).LocalPath);
                }
                catch (UriFormatException)
                {
                    return null;
                }
            }
            return null;
        }
    }

    /// <inheritdoc/>
    internal override IReceiver GetReceiver(PipelineConfiguration pipe, SerializationProperties properties)
    {
        if (pipe is null)
        {
            throw new ArgumentNullException(nameof(pipe));
        }
        try
        {
            var sf = pipe.Configuration.SerializerFactory;
            var mergedParams = SerializationProperties.CombineWith(properties ?? new SerializationProperties());
            // As the Java's ExpandedStreamResult, the output is opened once and reused, so a
            // result document written to the principal output goes to the same place.
            _previousWriter ??= OpenWriter(mergedParams);
            var target = sf.GetReceiver(_previousWriter, mergedParams, pipe);
            target = new FlushingReceiver(target, _previousWriter, this);
            target = new CloseNotifier(target, Helper.Listeners);
            if (target.SystemId is null && DestinationBaseUri is not null)
            {
                target.SystemId = DestinationBaseUri.IsAbsoluteUri ? DestinationBaseUri.AbsoluteUri : DestinationBaseUri.OriginalString;
            }
            return target;
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    // Opens the output for writing characters, in the encoding the parameters give.
    private UnicodeWriterToWriter OpenWriter(SerializationProperties props)
    {
        if (_writer is not null)
        {
            return new UnicodeWriterToWriter(_writer);
        }
        var encoding = StandardResultDocumentResolver.GetEncoding(props.GetProperty(OutputKeys.Encoding));
        if (_stream is not null)
        {
            return new UnicodeWriterToWriter(new StreamWriter(_stream, encoding, 4096, true));
        }
        if (_systemId is not null)
        {
            return new UnicodeWriterToWriter(new StreamWriter(StandardResultDocumentResolver.MakeOutputFile(_systemId), encoding));
        }
        throw new InvalidOperationException("Either an outputStream, or a Writer, or a File must be supplied");
    }

    // Flushes the characters written, and closes a file this serializer opened.
    private void FinishWriter(UnicodeWriterToWriter writer)
    {
        try
        {
            if (_systemId is not null && _stream is null && _writer is null)
            {
                writer.Close();
            }
            else
            {
                writer.Flush();
            }
        }
        catch (IOException err)
        {
            throw new SaxonApiException("Failed while closing output file", err);
        }
    }

    // Flushes or closes the output when the serializer's receiver is closed.
    private sealed class FlushingReceiver(IReceiver next, UnicodeWriterToWriter writer, Serializer owner) : ProxyReceiver(next)
    {
        public override void Close()
        {
            base.Close();
            try
            {
                owner.FinishWriter(writer);
            }
            catch (SaxonApiException e)
            {
                throw new XPathException(e.Message, e);
            }
            owner._previousWriter = null;
        }
    }

    /// <summary>The serialization parameters set here, over defaults.</summary>
    /// <param name="defaultOutputProperties">The defaults, or null.</param>
    internal OutputProperties GetCombinedOutputProperties(OutputProperties? defaultOutputProperties)
    {
        var props = defaultOutputProperties is null ? new OutputProperties() : new OutputProperties(defaultOutputProperties);
        foreach (var entry in _properties)
        {
            props.SetProperty(entry.Key, entry.Value);
        }
        return props;
    }

    /// <summary>The serialization parameters set here.</summary>
    internal OutputProperties LocallyDefinedProperties()
    {
        var props = new OutputProperties();
        foreach (var entry in _properties)
        {
            props.SetProperty(entry.Key, entry.Value);
        }
        return props;
    }

    /// <summary>The serialization parameters and character maps set here.</summary>
    internal SerializationProperties SerializationProperties => new(LocallyDefinedProperties(), _characterMapIndex);

    /// <summary>Closes the output stream or writer, if it must be closed.</summary>
    /// <exception cref="SaxonApiException">Closing fails.</exception>
    public override void Close()
    {
        if (_mustClose)
        {
            try
            {
                _stream?.Close();
                _writer?.Close();
            }
            catch (IOException err)
            {
                throw new SaxonApiException("Failed while closing output file", err);
            }
        }
    }

    /// <summary>A serialization parameter by name.</summary>
    /// <param name="name">The name.</param>
    /// <exception cref="ArgumentException">There's no such parameter.</exception>
    public static Property GetProperty(QName name)
    {
        var clarkName = (name ?? throw new ArgumentNullException(nameof(name))).ClarkName;
        return StandardProperties.TryGetValue(clarkName, out var prop)
            ? prop
            : throw new ArgumentException("Unknown serialization property " + clarkName);
    }

    /// <summary>Whether the output is closed after use.</summary>
    public bool IsMustCloseAfterUse => _mustClose;
}
