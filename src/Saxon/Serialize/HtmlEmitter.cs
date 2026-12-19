// Ported from net/sf/saxon/serialize/HTMLEmitter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Serialize;

/// <summary>
/// The emitter of the html output method: HTML's empty elements, boolean attributes, script
/// and style elements, and character references. Its subclasses are HTML 4 and HTML 5.
/// </summary>
/// <remarks>
/// The Java keeps one static set of empty elements that both subclasses add to when their
/// classes load, so once HTML 5 has been used, HTML 4 output treats HTML 5's empty elements
/// (<c>wbr</c>, <c>source</c>, <c>track</c>, <c>keygen</c>) as empty too (SAXON-BUGS.md 62).
/// Here each subclass has its own set (<see cref="IsEmptyTag"/>). The Java's
/// <c>setEscapeNonAscii</c>, which nothing calls, isn't ported (non-ASCII characters are written
/// as they are when the encoding holds them), and neither is its unused <c>startContentOLD</c>.
/// </remarks>
internal abstract class HtmlEmitter : XmlEmitter
{
    private int _inScript;
    private readonly Stack<INodeName> _nodeNameStack = new();

    /// <summary>The HTML version: 4 or 5.</summary>
    protected int Version { get; set; } = 5;

    /// <summary>Whether the spec version is 4.0 (QT4's rules).</summary>
    protected bool IsQt40 { get; private set; }

    private static readonly HtmlTagHashSet BooleanAttributes = new(43);
    private static readonly HtmlTagHashSet BooleanCombinations = new(57);

    static HtmlEmitter()
    {
        SetBooleanAttribute("*", "hidden"); // HTML5
        SetBooleanAttribute("area", "nohref");
        SetBooleanAttribute("audio", "autoplay"); // HTML5
        SetBooleanAttribute("audio", "controls"); // HTML5
        SetBooleanAttribute("audio", "loop"); // HTML5
        SetBooleanAttribute("audio", "muted"); // HTML5
        SetBooleanAttribute("button", "disabled");
        SetBooleanAttribute("button", "autofocus"); // HTML5
        SetBooleanAttribute("button", "formnovalidate"); //HTML5
        SetBooleanAttribute("details", "open"); // HTML5
        SetBooleanAttribute("dialog", "open"); // HTML5
        SetBooleanAttribute("dir", "compact");
        SetBooleanAttribute("dl", "compact");
        SetBooleanAttribute("fieldset", "disabled"); //HTML5
        SetBooleanAttribute("form", "novalidate"); // HTML5
        SetBooleanAttribute("frame", "noresize");
        SetBooleanAttribute("hr", "noshade");
        SetBooleanAttribute("img", "ismap");
        SetBooleanAttribute("input", "checked");
        SetBooleanAttribute("input", "disabled");
        SetBooleanAttribute("input", "multiple"); //HTML5
        SetBooleanAttribute("input", "readonly");
        SetBooleanAttribute("input", "required"); //HTML5
        SetBooleanAttribute("input", "autofocus"); // HTML5
        SetBooleanAttribute("input", "formnovalidate"); //HTML5
        SetBooleanAttribute("iframe", "seamless"); // HTML5
        SetBooleanAttribute("keygen", "autofocus"); // HTML5
        SetBooleanAttribute("keygen", "disabled"); //HTML5
        SetBooleanAttribute("menu", "compact");
        SetBooleanAttribute("object", "declare");
        SetBooleanAttribute("object", "typemustmatch"); // HTML5
        SetBooleanAttribute("ol", "compact");
        SetBooleanAttribute("ol", "reversed"); // HTML5
        SetBooleanAttribute("optgroup", "disabled");
        SetBooleanAttribute("option", "selected");
        SetBooleanAttribute("option", "disabled");
        SetBooleanAttribute("script", "defer");
        SetBooleanAttribute("script", "async");   // HTML5
        SetBooleanAttribute("select", "multiple");
        SetBooleanAttribute("select", "disabled");
        SetBooleanAttribute("select", "autofocus"); // HTML5
        SetBooleanAttribute("select", "required"); // HTML5
        SetBooleanAttribute("style", "scoped"); // HTML5
        SetBooleanAttribute("td", "nowrap");
        SetBooleanAttribute("textarea", "disabled");
        SetBooleanAttribute("textarea", "readonly");
        SetBooleanAttribute("textarea", "autofocus"); // HTML5
        SetBooleanAttribute("textarea", "required"); // HTML5
        SetBooleanAttribute("th", "nowrap");
        SetBooleanAttribute("track", "default"); // HTML5
        SetBooleanAttribute("ul", "compact");
        SetBooleanAttribute("video", "autoplay"); // HTML5
        SetBooleanAttribute("video", "controls"); // HTML5
        SetBooleanAttribute("video", "loop"); // HTML5
        SetBooleanAttribute("video", "muted"); // HTML5
    }

    private static void SetBooleanAttribute(string element, string attribute)
    {
        BooleanAttributes.Add(attribute);
        BooleanCombinations.Add(element + '+' + attribute);
    }

    private static bool IsBooleanAttribute(string element, string attribute, string value) =>
        HtmlTagHashSet.JavaEqualsIgnoreCase(attribute, value)
        && BooleanAttributes.Contains(attribute)
        && (BooleanCombinations.Contains(element + '+' + attribute) || BooleanCombinations.Contains("*+" + attribute));

    /// <summary>Whether an element with this name is written with no end tag.</summary>
    /// <param name="tag">The element's name.</param>
    protected abstract bool IsEmptyTag(string tag);

    /// <summary>Whether the element is an HTML element (by its namespace).</summary>
    /// <param name="name">The element's name.</param>
    protected abstract bool IsHtmlElement(INodeName name);

    /// <summary>Whether characters 128 to 159 are errors (SERE0014) rather than character references.</summary>
    protected abstract bool RejectControlCharacters();

    /// <inheritdoc/>
    public override void Open()
    {
    }

    /// <inheritdoc/>
    protected override void OpenDocument()
    {
        if (Started)
        {
            return;
        }
        var props = OutputPropertiesValue ??= new OutputProperties();
        CharacterSet ??= CharCode.Utf8CharacterSet.Instance;
        var specVn = props.GetProperty(SaxonOutputKeys.SpecVersion);
        if (specVn is "40" or "4.0")
        {
            IsQt40 = true;
        }
        var byteOrderMark = props.GetProperty(SaxonOutputKeys.ByteOrderMark);
        if (byteOrderMark == "yes" && string.Equals("UTF-8", props.GetProperty(OutputKeys.Encoding), StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                Writer!.WriteCodePoint(0xFEFF);
            }
            catch (IOException)
            {
                // Java ignores the failure
            }
        }
        if (props.GetProperty(SaxonOutputKeys.SingleQuotes) == "yes")
        {
            Delimiter = '\'';
            AttSpecials = SpecialInAttSingle;
        }
        _inScript = -1000000;
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        base.StartElement(elemName, type, attributes, namespaces, location, properties);
        var parentElement = ElementStack.Peek();
        if (IsHtmlElement(elemName) &&
            (HtmlTagHashSet.JavaEqualsIgnoreCase(parentElement, "script") || HtmlTagHashSet.JavaEqualsIgnoreCase(parentElement, "style")))
        {
            _inScript = 0;
        }
        _inScript++;
        _nodeNameStack.Push(elemName);
    }

    /// <inheritdoc/>
    protected override void WriteAttribute(INodeName? elCode, string attname, string value, int properties)
    {
        try
        {
            if (elCode is not null && IsHtmlElement(elCode) && IsBooleanAttribute(elCode.LocalPart, attname, value))
            {
                Writer!.Write(attname);
                return;
            }
            if (_inScript > 0)
            {
                properties |= ReceiverOption.DisableEscaping;
            }
            base.WriteAttribute(elCode, attname, value, properties);
        }
        catch (IOException err)
        {
            throw new XPathException(err);
        }
    }

    /// <inheritdoc/>
    protected override void WriteEscape(UnicodeString chars, bool inAttribute)
    {
        if (chars is null)
        {
            throw new ArgumentNullException(nameof(chars));
        }
        var writer = Writer!;
        var specialChars = inAttribute ? AttSpecials : SpecialInText;
        if (chars is WhitespaceString ws)
        {
            ws.WriteEscape(specialChars, writer);
            return;
        }
        var disabled = false;
        chars = chars.Tidy();
        var codePoints = StringTool.Expand(chars);
        var segstart = 0;
        while (segstart < codePoints.Length)
        {
            var i = segstart;
            int c;
            while (i < codePoints.Length &&
                   ((c = codePoints[i]) < 127 ? !specialChars[c] : (CharacterSet!.InCharset(c) && c > 160)))
            {
                i++;
            }
            if (i == codePoints.Length)
            {
                writer.Write(chars.Substring(segstart));
                return;
            }
            if (i > segstart)
            {
                writer.Write(chars.Substring(segstart, i));
            }
            var ch = codePoints[i];
            if (ch == 0)
            {
                disabled = !disabled;
            }
            else if (disabled)
            {
                writer.WriteCodePoint(ch);
            }
            else if (ch <= 127)
            {
                if (inAttribute)
                {
                    switch (ch)
                    {
                        case '<':
                            writer.WriteCodePoint('<'); // not escaped
                            break;
                        case '>':
                            writer.WriteAscii(StringConstants.EscapeGt); // recommended for older browsers
                            break;
                        case '&':
                            if (i + 1 < codePoints.Length && codePoints[i + 1] == '{')
                            {
                                writer.WriteCodePoint('&'); // not escaped if followed by '{'
                            }
                            else
                            {
                                writer.WriteAscii(StringConstants.EscapeAmp);
                            }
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
                        case '\t':
                            writer.WriteAscii(StringConstants.EscapeTab);
                            break;
                        case '\r':
                            writer.WriteAscii(StringConstants.EscapeCr);
                            break;
                    }
                }
                else
                {
                    switch (ch)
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
                        case '\r':
                            writer.WriteAscii(StringConstants.EscapeCr);
                            break;
                    }
                }
            }
            else if (ch < 160)
            {
                if (RejectControlCharacters())
                {
                    throw new XPathException("Illegal HTML character: decimal " + ch, "SERE0014");
                }
                CharacterReferenceGenerator.OutputCharacterReference(ch, writer);
            }
            else if (ch == 160)
            {
                writer.WriteAscii(StringConstants.EscapeNbsp);
            }
            else if (ch > 65535 || !CharacterSet!.InCharset(ch))
            {
                CharacterReferenceGenerator.OutputCharacterReference(ch, writer);
            }
            else
            {
                writer.WriteCodePoint(ch);
            }
            segstart = ++i;
        }
    }

    /// <inheritdoc/>
    protected override void WriteEmptyElementTagCloser(string displayName, INodeName? nameCode)
    {
        if (nameCode is not null && IsHtmlElement(nameCode))
        {
            Writer!.WriteAscii(StringConstants.EmptyTagMiddle);
            Writer.Write(displayName);
            Writer.WriteCodePoint('>');
        }
        else
        {
            Writer!.WriteAscii(StringConstants.EmptyTagEnd);
        }
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
        var nodeName = _nodeNameStack.Pop();
        var name = ElementStack.Peek();
        _inScript--;
        if (_inScript == 0)
        {
            _inScript = -1000000;
        }
        if (IsEmptyTag(name) && IsHtmlElement(nodeName))
        {
            if (OpenStartTag)
            {
                CloseStartTag();
            }
            ElementStack.Pop();
        }
        else
        {
            base.EndElement();
        }
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if (_inScript > 0)
        {
            properties |= ReceiverOption.DisableEscaping;
        }
        base.Characters(chars, location, properties);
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
        var t = data.Tidy();
        if (t.IndexOf('>') >= 0)
        {
            throw new XPathException("A processing instruction in HTML must not contain a > character", "SERE0015");
        }
        try
        {
            if (OpenStartTag)
            {
                CloseStartTag();
            }
            Writer!.WriteAscii(StringConstants.PiStart);
            Writer.Write(name);
            Writer.WriteCodePoint(' ');
            Writer.Write(t);
            Writer.WriteCodePoint('>');
        }
        catch (IOException err)
        {
            throw new XPathException(err);
        }
    }
}
