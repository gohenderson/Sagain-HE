// Ported from net/sf/saxon/serialize/XMLEmitter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Serialize.CharCode;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Serialize;

/// <summary>The emitter of the XML output method: writes markup, escaping what must be escaped.</summary>
/// <remarks>
/// The Java's <c>setEscapeNonAscii</c>, which does nothing, isn't ported. The configuration's XML version is always 1.0 here (XML 1.1 isn't supported), so a
/// <c>version</c> parameter left out is 1.0.
/// </remarks>
internal class XmlEmitter : Emitter
{
    // lookup tables for special characters in text, in attributes, and in attributes
    // delimited by single quotes
    private protected static readonly bool[] SpecialInText = MakeSpecialInText();
    private protected static readonly bool[] SpecialInAtt = MakeSpecialInAtt();
    private protected static readonly bool[] SpecialInAttSingle = MakeSpecialInAttSingle();

    private bool _indenting;
    private bool _requireWellFormed;
    private Func<int, bool> _isSpecialInText = _ => false;
    private Func<int, bool> _isSpecialInAttribute = _ => false;

    /// <summary>Whether the output is canonical XML.</summary>
    protected bool Canonical { get; set; }

    /// <summary>Whether the document has been started.</summary>
    protected bool Started { get; set; }

    /// <summary>Whether an element has been started.</summary>
    protected bool StartedElement { get; set; }

    /// <summary>Whether a start tag is open (its closing angle bracket not yet written).</summary>
    protected bool OpenStartTag { get; set; }

    /// <summary>Whether the XML declaration has been written (or left out).</summary>
    protected bool DeclarationIsWritten { get; set; }

    /// <summary>The name of the element being written.</summary>
    protected INodeName? ElementCode { get; set; }

    /// <summary>Where to indent the next attribute, or -1 to write it after a space.</summary>
    protected int IndentForNextAttribute { get; set; } = -1;

    /// <summary>Whether namespaces may be undeclared (XML 1.1).</summary>
    protected bool UndeclareNamespaces { get; set; }

    /// <summary>Whether serialization errors are worked around rather than raised (Saxon's own use).</summary>
    protected bool Unfailing { get; set; }

    /// <summary>The internal DTD subset to write, or null.</summary>
    protected string? InternalSubset { get; set; }

    /// <summary>The delimiter of attribute values.</summary>
    protected int Delimiter { get; set; } = '"';

    /// <summary>Which ASCII characters are special in attribute values.</summary>
    protected IReadOnlyList<bool> AttSpecials { get; set; } = SpecialInAtt;

    /// <summary>The names of the open elements.</summary>
    protected Stack<string> ElementStack { get; } = new();

    /// <summary>Writes character references (in hexadecimal by default).</summary>
    public ICharacterReferenceGenerator CharacterReferenceGenerator { get; set; } = HexCharacterReferenceGenerator.Instance;

    private static bool[] MakeSpecialInText()
    {
        var t = new bool[128];
        for (var i = 0; i <= 31; i++)
        {
            t[i] = true; // allowed in XML 1.1 as character references
        }
        t['\n'] = false;
        t['\t'] = false;
        t['\r'] = true;
        t['<'] = true;
        t['>'] = true;
        t['&'] = true;
        return t;
    }

    private static bool[] MakeSpecialInAtt()
    {
        var t = new bool[128];
        for (var i = 0; i <= 31; i++)
        {
            t[i] = true; // allowed in XML 1.1 as character references
        }
        t[0] = true;
        t['\r'] = true;
        t['\n'] = true;
        t['\t'] = true;
        t['<'] = true;
        t['>'] = true;
        t['&'] = true;
        t['"'] = true;
        return t;
    }

    private static bool[] MakeSpecialInAttSingle()
    {
        var t = (bool[])MakeSpecialInAtt().Clone();
        t['"'] = false;
        t['\''] = true;
        return t;
    }

    /// <inheritdoc/>
    public override void Open()
    {
    }

    /// <inheritdoc/>
    public override void StartDocument(int properties)
    {
    }

    /// <inheritdoc/>
    public override void EndDocument()
    {
    }

    private XPathException WriteFailure(IOException err) => new("Failure writing to " + SystemId, err);

    /// <summary>Starts the output: reads the parameters it needs and writes the XML declaration.</summary>
    /// <exception cref="XPathException">The parameters conflict.</exception>
    protected virtual void OpenDocument()
    {
        if (Aborted)
        {
            return;
        }
        CharacterSet ??= Utf8CharacterSet.Instance;
        OutputPropertiesValue ??= new OutputProperties();
        var props = OutputPropertiesValue;
        UndeclareNamespaces = props.GetProperty(SaxonOutputKeys.UndeclarePrefixes) == "yes";
        Canonical = props.GetProperty(SaxonOutputKeys.Canonical) == "yes";
        Unfailing = props.GetProperty(SaxonOutputKeys.Unfailing) == "yes";
        InternalSubset = props.GetProperty(SaxonOutputKeys.InternalDtdSubset);
        if (props.GetProperty(SaxonOutputKeys.SingleQuotes) == "yes")
        {
            Delimiter = '\'';
            AttSpecials = SpecialInAttSingle;
        }
        var attSpecials = AttSpecials;
        var cs = CharacterSet;
        if (AllCharactersEncodable)
        {
            _isSpecialInText = c => c < 127 ? SpecialInText[c] : c < 160 || c == 0x2028;
            _isSpecialInAttribute = c => c < 127 ? attSpecials[c] : c < 160 || c == 0x2028;
        }
        else
        {
            _isSpecialInText = c => c < 127 ? SpecialInText[c] : c < 160 || c == 0x2028 || c > 65535 || !cs.InCharset(c);
            _isSpecialInAttribute = c => c < 127 ? attSpecials[c] : c < 160 || c == 0x2028 || c > 65535 || !cs.InCharset(c);
        }
        WriteDeclaration();
    }

    /// <summary>Writes the XML declaration, unless it's left out (or already written).</summary>
    /// <exception cref="XPathException">The parameters conflict (SESU0013, SEPM0009, SEPM0010).</exception>
    public virtual void WriteDeclaration()
    {
        if (DeclarationIsWritten)
        {
            return;
        }
        DeclarationIsWritten = true;
        var props = OutputPropertiesValue!;
        var writer = Writer!;
        try
        {
            _indenting = props.GetProperty(OutputKeys.Indent) == "yes";
            var byteOrderMark = props.GetProperty(SaxonOutputKeys.ByteOrderMark);
            var encoding = props.GetProperty(OutputKeys.Encoding);
            if (encoding is null || string.Equals(encoding, "utf8", StringComparison.OrdinalIgnoreCase) || Canonical)
            {
                encoding = "UTF-8";
            }
            if (byteOrderMark == "yes" && !Canonical && (
                    string.Equals(encoding, "UTF-8", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(encoding, "UTF-16LE", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(encoding, "UTF-16BE", StringComparison.OrdinalIgnoreCase)))
            {
                writer.WriteCodePoint(0xFEFF);
            }
            var omitXmlDeclaration = props.GetProperty(OutputKeys.OmitXmlDeclaration) ?? "no";
            if (Canonical)
            {
                omitXmlDeclaration = "yes";
                _requireWellFormed = true;
            }
            var version = props.GetProperty(OutputKeys.Version);
            if (version is null)
            {
                version = "1.0";
            }
            else
            {
                if (version != "1.0" && version != "1.1")
                {
                    if (Unfailing)
                    {
                        version = "1.0";
                    }
                    else
                    {
                        throw new XPathException("XML version must be 1.0 or 1.1").WithErrorCode("SESU0013");
                    }
                }
                if (version != "1.0" && omitXmlDeclaration == "yes" && props.GetProperty(OutputKeys.DoctypeSystem) is not null && !Unfailing)
                {
                    throw new XPathException("Values of 'version', 'omit-xml-declaration', and 'doctype-system' conflict")
                        .WithErrorCode("SEPM0009");
                }
            }
            if (props.GetProperty(SaxonOutputKeys.UndeclarePrefixes) == "yes")
            {
                UndeclareNamespaces = true;
            }
            if (version == "1.0" && UndeclareNamespaces)
            {
                if (Unfailing)
                {
                    UndeclareNamespaces = false;
                }
                else
                {
                    throw new XPathException("Cannot undeclare namespaces with XML version 1.0").WithErrorCode("SEPM0010");
                }
            }
            var standalone = props.GetProperty(OutputKeys.Standalone);
            if (standalone == "omit")
            {
                standalone = null;
            }
            if (standalone is not null)
            {
                _requireWellFormed = true;
                if (omitXmlDeclaration == "yes" && !Unfailing)
                {
                    throw new XPathException("Values of 'standalone' and 'omit-xml-declaration' conflict").WithErrorCode("SEPM0009");
                }
            }
            var systemId = props.GetProperty(OutputKeys.DoctypeSystem);
            if (!string.IsNullOrEmpty(systemId))
            {
                _requireWellFormed = true;
            }
            if (omitXmlDeclaration == "no")
            {
                writer.WriteAscii("<?xml version="u8);
                writer.WriteAscii(Delimiter);
                writer.Write(version);
                writer.WriteAscii(Delimiter);
                writer.WriteAscii(' ');
                writer.WriteAscii("encoding="u8);
                writer.WriteAscii(Delimiter);
                writer.Write(encoding);
                writer.WriteAscii(Delimiter);
                if (standalone is not null)
                {
                    writer.WriteAscii(" standalone="u8);
                    writer.WriteAscii(Delimiter);
                    writer.Write(standalone);
                    writer.WriteAscii(Delimiter);
                }
                writer.WriteAscii(StringConstants.PiEnd);
            }
        }
        catch (IOException err)
        {
            throw WriteFailure(err);
        }
    }

    /// <summary>Writes the document type declaration.</summary>
    /// <param name="name">The document element's name.</param>
    /// <param name="displayName">Its lexical name.</param>
    /// <param name="systemId">The system identifier, or null.</param>
    /// <param name="publicId">The public identifier, or null.</param>
    protected virtual void WriteDocType(INodeName? name, string displayName, string? systemId, string? publicId)
    {
        if (Canonical)
        {
            return;
        }
        var writer = Writer!;
        try
        {
            if (DeclarationIsWritten && !_indenting)
            {
                writer.WriteAscii('\n');
            }
            writer.WriteAscii("<!DOCTYPE "u8);
            writer.Write(displayName);
            writer.WriteAscii('\n');
            string? quotedSystemId = null;
            if (systemId is not null)
            {
                quotedSystemId = systemId.IndexOf('"') >= 0 || (Delimiter == '\'' && systemId.IndexOf('\'') < 0)
                    ? "'" + systemId + "'"
                    : '"' + systemId + '"';
            }
            if (systemId is not null && publicId is null)
            {
                writer.WriteAscii("  SYSTEM "u8);
                writer.Write(quotedSystemId!);
            }
            else if (systemId is null && publicId is not null)
            {
                // the HTML case
                writer.WriteAscii("  PUBLIC "u8);
                writer.WriteAscii(Delimiter);
                writer.Write(publicId);
                writer.WriteAscii(Delimiter);
            }
            else if (publicId is not null)
            {
                writer.WriteAscii("  PUBLIC "u8);
                writer.WriteAscii(Delimiter);
                writer.Write(publicId);
                writer.WriteAscii(Delimiter);
                writer.WriteAscii(' ');
                writer.Write(quotedSystemId!);
            }
            if (InternalSubset is not null)
            {
                writer.WriteAscii('[');
                writer.WriteAscii('\n');
                writer.Write(InternalSubset);
                writer.WriteAscii('\n');
                writer.WriteAscii(']');
            }
            writer.WriteAscii(">\n"u8);
        }
        catch (IOException err)
        {
            throw WriteFailure(err);
        }
    }

    /// <summary>Starts the document if nothing was written, and flushes the output.</summary>
    public override void Close()
    {
        if (!Aborted)
        {
            if (!Started)
            {
                OpenDocument();
            }
            try
            {
                Writer?.Flush();
            }
            catch (IOException err)
            {
                throw WriteFailure(err);
            }
        }
        base.Close();
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        if (elemName is null)
        {
            throw new ArgumentNullException(nameof(elemName));
        }
        if (attributes is null)
        {
            throw new ArgumentNullException(nameof(attributes));
        }
        if (namespaces is null)
        {
            throw new ArgumentNullException(nameof(namespaces));
        }
        PreviousAtomic = false;
        if (!Started)
        {
            OpenDocument();
        }
        else if (_requireWellFormed && ElementStack.Count == 0 && StartedElement && !Unfailing)
        {
            throw new XPathException("When 'standalone' or 'doctype-system' or 'canonical' is specified, " +
                "the document must be well-formed; but this document contains more than one top-level element")
                .WithErrorCode("SEPM0004");
        }
        StartedElement = true;
        var displayName = elemName.DisplayName;
        if (!AllCharactersEncodable)
        {
            var badchar = TestCharacters(StringView.Of(displayName));
            if (badchar != 0)
            {
                throw new XPathException("Element name contains a character (decimal + " +
                    badchar + ") not available in the selected encoding").WithErrorCode("SERE0008");
            }
        }
        ElementStack.Push(displayName);
        ElementCode = elemName;
        var writer = Writer!;
        try
        {
            if (!Started)
            {
                var systemId = OutputPropertiesValue!.GetProperty(OutputKeys.DoctypeSystem);
                var publicId = OutputPropertiesValue.GetProperty(OutputKeys.DoctypePublic);
                if (systemId == "")
                {
                    systemId = null;
                }
                if (publicId == "")
                {
                    publicId = null;
                }
                if (systemId is not null)
                {
                    _requireWellFormed = true;
                    WriteDocType(elemName, displayName, systemId, publicId);
                }
                else if (WriteDocTypeWithNullSystemId())
                {
                    WriteDocType(elemName, displayName, null, publicId);
                }
                Started = true;
            }
            if (OpenStartTag)
            {
                CloseStartTag();
            }
            writer.WriteAscii('<');
            writer.Write(displayName);
            if (IndentForNextAttribute >= 0)
            {
                IndentForNextAttribute += displayName.Length;
            }
            var isFirst = true;
            foreach (var ns in namespaces)
            {
                if (Canonical)
                {
                    try
                    {
                        var uri = new Functions.JavaUri(ns.NamespaceUri.ToString());
                        if (!uri.IsAbsolute)
                        {
                            throw new XPathException("Canonical XML does not allow namespace URIs to be relative: "
                                + ns.NamespaceUri, "SERE0024");
                        }
                    }
                    catch (FormatException)
                    {
                        // can't happen
                    }
                }
                Namespace(ns.Prefix, ns.NamespaceUri, isFirst);
                isFirst = false;
            }
            foreach (var att in attributes)
            {
                Attribute(att.NodeName, att.Value, att.Properties, isFirst);
                isFirst = false;
            }
            OpenStartTag = true;
            IndentForNextAttribute = -1;
        }
        catch (IOException err)
        {
            throw WriteFailure(err);
        }
    }

    /// <summary>Whether to write a document type declaration with no system ID (when there's an internal subset).</summary>
    protected virtual bool WriteDocTypeWithNullSystemId() => InternalSubset is not null;

    /// <summary>Writes a namespace declaration in a start tag.</summary>
    /// <param name="nsprefix">The prefix ("" for the default namespace).</param>
    /// <param name="nsuri">The namespace URI.</param>
    /// <param name="isFirst">Whether it's the first attribute or declaration.</param>
    public void Namespace(string nsprefix, NamespaceUri nsuri, bool isFirst)
    {
        if (nsprefix is null)
        {
            throw new ArgumentNullException(nameof(nsprefix));
        }
        if (nsuri is null)
        {
            throw new ArgumentNullException(nameof(nsuri));
        }
        try
        {
            if (nsprefix.Length == 0)
            {
                if (isFirst)
                {
                    Writer!.WriteAscii(' ');
                }
                else
                {
                    WriteAttributeIndentString();
                }
                WriteAttribute(ElementCode, "xmlns", nsuri.ToString(), ReceiverOption.None);
            }
            else if (nsprefix != "xml")
            {
                var badchar = TestCharacters(StringView.Of(nsprefix));
                if (badchar != 0)
                {
                    throw new XPathException("Namespace prefix contains a character (decimal + " +
                        badchar + ") not available in the selected encoding").WithErrorCode("SERE0008");
                }
                if (UndeclareNamespaces || !nsuri.IsEmpty)
                {
                    if (isFirst)
                    {
                        Writer!.WriteAscii(' ');
                    }
                    else
                    {
                        WriteAttributeIndentString();
                    }
                    WriteAttribute(ElementCode, "xmlns:" + nsprefix, nsuri.ToString(), ReceiverOption.None);
                }
            }
        }
        catch (IOException err)
        {
            throw WriteFailure(err);
        }
    }

    /// <summary>Sets where to indent the next attribute (-1: after a space).</summary>
    /// <param name="indent">The column.</param>
    public void SetIndentForNextAttribute(int indent) => IndentForNextAttribute = indent;

    private void Attribute(INodeName nameCode, string value, int properties, bool isFirst)
    {
        var displayName = nameCode.DisplayName;
        if (!AllCharactersEncodable)
        {
            var badchar = TestCharacters(StringView.Of(displayName));
            if (badchar != 0)
            {
                if (Unfailing)
                {
                    displayName = ConvertToAscii(StringView.Of(displayName)).ToString();
                }
                else
                {
                    throw new XPathException("Attribute name contains a character (decimal + " +
                        badchar + ") not available in the selected encoding").WithErrorCode("SERE0008");
                }
            }
        }
        try
        {
            if (isFirst)
            {
                Writer!.WriteAscii(' ');
            }
            else
            {
                WriteAttributeIndentString();
            }
        }
        catch (IOException err)
        {
            throw WriteFailure(err);
        }
        WriteAttribute(ElementCode, displayName, value, properties);
    }

    /// <summary>Writes what goes before an attribute that isn't the first: a space, or a newline and indentation.</summary>
    /// <exception cref="IOException">Writing fails.</exception>
    protected void WriteAttributeIndentString()
    {
        if (IndentForNextAttribute < 0)
        {
            Writer!.WriteAscii(' ');
        }
        else
        {
            Writer!.WriteAscii('\n');
            Writer.WriteRepeatedAscii(0x20, IndentForNextAttribute);
        }
    }

    /// <summary>Writes the end of an open start tag.</summary>
    public void CloseStartTag()
    {
        try
        {
            if (OpenStartTag)
            {
                Writer!.WriteAscii('>');
                OpenStartTag = false;
            }
        }
        catch (IOException err)
        {
            throw WriteFailure(err);
        }
    }

    /// <summary>Writes the end of an empty element's tag: <c>/&gt;</c>, or an end tag in canonical XML.</summary>
    /// <param name="displayName">The element's lexical name.</param>
    /// <param name="nameCode">The element's name.</param>
    /// <exception cref="IOException">Writing fails.</exception>
    protected virtual void WriteEmptyElementTagCloser(string displayName, INodeName? nameCode)
    {
        if (Canonical)
        {
            Writer!.WriteAscii('>');
            Writer.WriteAscii(StringConstants.EndTagStart);
            Writer.Write(displayName);
            Writer.WriteAscii('>');
        }
        else
        {
            Writer!.WriteAscii(StringConstants.EmptyTagEnd);
        }
    }

    /// <summary>Writes an attribute (or namespace declaration): its name, and its value, escaped.</summary>
    /// <param name="elCode">The element's name.</param>
    /// <param name="attname">The attribute's lexical name.</param>
    /// <param name="value">The value.</param>
    /// <param name="properties">The <see cref="ReceiverOption"/> flags.</param>
    protected virtual void WriteAttribute(INodeName? elCode, string attname, string value, int properties)
    {
        if (attname is null)
        {
            throw new ArgumentNullException(nameof(attname));
        }
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        var writer = Writer!;
        try
        {
            writer.Write(attname);
            if (ReceiverOption.Contains(properties, ReceiverOption.NoSpecialChars))
            {
                writer.WriteAscii('=');
                writer.WriteAscii(Delimiter);
                writer.Write(value);
                writer.WriteAscii(Delimiter);
            }
            else if (ReceiverOption.Contains(properties, ReceiverOption.UseNullMarkers))
            {
                writer.WriteAscii('=');
                var delim = value.IndexOf('"') >= 0 && value.IndexOf('\'') < 0 ? '\'' : Delimiter;
                writer.WriteAscii(delim);
                WriteEscape(StringView.Tidy(value), true);
                writer.WriteAscii(delim);
            }
            else
            {
                writer.WriteAscii('=');
                writer.WriteAscii(Delimiter);
                if (ReceiverOption.Contains(properties, ReceiverOption.DisableEscaping))
                {
                    writer.Write(value);
                }
                else
                {
                    WriteEscape(StringView.Tidy(value), true);
                }
                writer.WriteAscii(Delimiter);
            }
        }
        catch (IOException err)
        {
            throw WriteFailure(err);
        }
    }

    /// <summary>The first character the encoding can't hold, or 0 if it can hold them all.</summary>
    /// <param name="chars">The characters.</param>
    protected int TestCharacters(UnicodeString chars)
    {
        if (chars is null)
        {
            throw new ArgumentNullException(nameof(chars));
        }
        var cs = CharacterSet!;
        var foundInvalid = chars.IndexWhere(ch => ch > 127 && !cs.InCharset(ch), 0);
        return foundInvalid >= 0 ? chars.CodePointAt(foundInvalid) : 0;
    }

    /// <summary>
    /// Replaces each character that isn't printable ASCII, for unfailing output. (As in the
    /// Java, the builder returned by appending the replacement isn't kept.)
    /// </summary>
    /// <param name="chars">The characters.</param>
    protected static UnicodeString ConvertToAscii(UnicodeString chars)
    {
        if (chars is null)
        {
            throw new ArgumentNullException(nameof(chars));
        }
        var tb = TwineBuilder.Make(chars.Length32);
        foreach (var c in chars.CodePoints())
        {
            if (c is >= 20 and < 127)
            {
                tb = tb.Append(c);
            }
            else
            {
                tb.Append('_').Append(c).Append('_');
            }
        }
        return tb.ToUnicodeString();
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
        var displayName = ElementStack.Pop();
        try
        {
            if (OpenStartTag)
            {
                WriteEmptyElementTagCloser(displayName, ElementCode);
                OpenStartTag = false;
            }
            else
            {
                Writer!.WriteAscii(StringConstants.EndTagStart);
                Writer.Write(displayName);
                Writer.WriteAscii('>');
            }
        }
        catch (IOException err)
        {
            throw WriteFailure(err);
        }
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if (chars is null)
        {
            throw new ArgumentNullException(nameof(chars));
        }
        if (!Started)
        {
            OpenDocument();
        }
        if (_requireWellFormed && ElementStack.Count == 0 && !Whitespace.IsAllWhite(chars) && !Unfailing)
        {
            throw new XPathException("When 'standalone' or 'doctype-system' is specified, " +
                "the document must be well-formed; but this document contains a top-level text node")
                .WithErrorCode("SEPM0004");
        }
        var writer = Writer!;
        try
        {
            if (OpenStartTag)
            {
                CloseStartTag();
            }
            if (ReceiverOption.Contains(properties, ReceiverOption.UseCdata))
            {
                writer.Write(CdataFilter.CdataOpen);
                long i = 0;
                long doneto = 0;
                var len = chars.Length;
                while (i < len - 2)
                {
                    if (chars.CodePointAt(i) == ']' && chars.CodePointAt(i + 1) == ']' && chars.CodePointAt(i + 2) == '>')
                    {
                        writer.Write(chars.Substring(doneto, i + 2));
                        writer.Write(CdataFilter.CdataCloseAndReopen);
                        doneto = i + 2;
                    }
                    i++;
                }
                writer.Write(chars.Substring(doneto, len));
                writer.Write(CdataFilter.CdataClose);
            }
            else if (chars is WhitespaceString ws)
            {
                ws.Write(writer);
            }
            else if (ReceiverOption.Contains(properties, ReceiverOption.NoSpecialChars))
            {
                writer.Write(chars);
            }
            else if (!ReceiverOption.Contains(properties, ReceiverOption.DisableEscaping))
            {
                WriteEscape(chars, false);
            }
            else if (TestCharacters(chars) == 0)
            {
                if (!ReceiverOption.Contains(properties, ReceiverOption.UseNullMarkers))
                {
                    writer.Write(chars);
                }
                else
                {
                    foreach (var c in chars.CodePoints())
                    {
                        if (c != 0)
                        {
                            writer.WriteCodePoint(c);
                        }
                    }
                }
            }
            else
            {
                foreach (var c in chars.CodePoints())
                {
                    if (c != 0)
                    {
                        if (CharacterSet!.InCharset(c))
                        {
                            writer.WriteCodePoint(c);
                        }
                        else
                        {
                            WriteEscape(new UnicodeChar(c), false);
                        }
                    }
                }
            }
        }
        catch (IOException err)
        {
            throw WriteFailure(err);
        }
    }

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        if (data is null)
        {
            throw new ArgumentNullException(nameof(data));
        }
        if (!Started)
        {
            OpenDocument();
        }
        var x = TestCharacters(StringView.Of(name));
        if (x != 0)
        {
            if (Unfailing)
            {
                name = ConvertToAscii(StringView.Of(name)).ToString();
            }
            else
            {
                throw new XPathException("Character in processing instruction name cannot be represented " +
                    "in the selected encoding (code " + x + ')').WithErrorCode("SERE0008");
            }
        }
        x = TestCharacters(data);
        if (x != 0)
        {
            if (Unfailing)
            {
                data = ConvertToAscii(data);
            }
            else
            {
                throw new XPathException("Character in processing instruction data cannot be represented " +
                    "in the selected encoding (code " + x + ')').WithErrorCode("SERE0008");
            }
        }
        try
        {
            if (OpenStartTag)
            {
                CloseStartTag();
            }
            Writer!.WriteAscii(StringConstants.PiStart);
            Writer.Write(name);
            if (!data.IsEmpty)
            {
                Writer.WriteAscii(' ');
                Writer.Write(data);
            }
            Writer.WriteAscii(StringConstants.PiEnd);
        }
        catch (IOException err)
        {
            throw WriteFailure(err);
        }
    }

    /// <summary>
    /// Writes characters, escaping the special ones; characters between zero characters (the
    /// marks of a character map's replacements) are written as they are.
    /// </summary>
    /// <param name="chars">The characters.</param>
    /// <param name="inAttribute">Whether they are in an attribute value.</param>
    /// <exception cref="IOException">Writing fails.</exception>
    /// <exception cref="XPathException">A replacement holds a character the encoding can't (SERE0008).</exception>
    protected virtual void WriteEscape(UnicodeString chars, bool inAttribute)
    {
        if (chars is null)
        {
            throw new ArgumentNullException(nameof(chars));
        }
        var writer = Writer!;
        long segstart = 0;
        var disabled = false;
        var specialChars = inAttribute ? AttSpecials : SpecialInText;
        if (chars is WhitespaceString ws)
        {
            ws.WriteEscape(specialChars, writer);
            return;
        }
        var special = inAttribute ? _isSpecialInAttribute : _isSpecialInText;
        var predicate = new Predicate<int>(special);
        var clength = chars.Length;
        while (segstart < clength)
        {
            var found = chars.IndexWhere(predicate, segstart);
            if (found < 0)
            {
                writer.Write(segstart == 0 ? chars : chars.Substring(segstart, clength));
                return;
            }
            var i = found;
            if (i > segstart)
            {
                writer.Write(chars.Substring(segstart, i));
            }
            var c = chars.CodePointAt(i);
            if (c == 0)
            {
                disabled = !disabled;
            }
            else if (disabled)
            {
                if (c > 127 && !CharacterSet!.InCharset(c))
                {
                    throw new XPathException("Character " + c + " (x" + c.ToString("x", System.Globalization.CultureInfo.InvariantCulture) +
                        ") is not available in the chosen encoding").WithErrorCode("SERE0008");
                }
                writer.WriteCodePoint(c);
            }
            else if (c < 127)
            {
                switch (c)
                {
                    case '<':
                        writer.WriteAscii(StringConstants.EscapeLt);
                        break;
                    case '>':
                        writer.WriteAscii(StringConstants.EscapeGt);
                        break;
                    case '&':
                        writer.WriteAscii(StringConstants.EscapeAmp);
                        break;
                    case '"':
                        writer.WriteAscii(StringConstants.EscapeQuot);
                        break;
                    case '\'':
                        writer.WriteAscii(StringConstants.EscapeApos);
                        break;
                    case '\n':
                        writer.WriteAscii(StringConstants.EscapeNl);
                        break;
                    case '\r':
                        writer.WriteAscii(StringConstants.EscapeCr);
                        break;
                    case '\t':
                        writer.WriteAscii(StringConstants.EscapeTab);
                        break;
                    default:
                        CharacterReferenceGenerator.OutputCharacterReference(c, writer);
                        break;
                }
            }
            else if (c < 160 || c == 0x2028)
            {
                CharacterReferenceGenerator.OutputCharacterReference(c, writer);
            }
            else if (c > 65535)
            {
                if (CharacterSet!.InCharset(c))
                {
                    writer.WriteCodePoint(c);
                }
                else
                {
                    CharacterReferenceGenerator.OutputCharacterReference(c, writer);
                }
            }
            else
            {
                CharacterReferenceGenerator.OutputCharacterReference(c, writer);
            }
            segstart = ++i;
        }
    }

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
        if (content is null)
        {
            throw new ArgumentNullException(nameof(content));
        }
        if (!Started)
        {
            OpenDocument();
        }
        var x = TestCharacters(content);
        if (x != 0)
        {
            if (Unfailing)
            {
                content = ConvertToAscii(content);
            }
            else
            {
                throw new XPathException("Character in comment cannot be represented " +
                    "in the selected encoding (code " + x + ')').WithErrorCode("SERE0008");
            }
        }
        try
        {
            if (OpenStartTag)
            {
                CloseStartTag();
            }
            Writer!.WriteAscii(StringConstants.CommentStart);
            Writer.Write(content);
            Writer.WriteAscii(StringConstants.CommentEnd);
        }
        catch (IOException err)
        {
            throw WriteFailure(err);
        }
    }

    /// <summary>Whether the document has been started.</summary>
    public bool IsStarted => Started;
}
