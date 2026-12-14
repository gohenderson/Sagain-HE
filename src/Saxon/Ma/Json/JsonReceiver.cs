// Ported from net/sf/saxon/ma/json/JsonReceiver.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using Saxon.Api;
using Saxon.Event;
using Saxon.Expr;
using Saxon.Om;
using Saxon.Serialize.CharCode;
using Saxon.Str;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Ma.Json;

/// <summary>
/// A receiver that turns the XML representation of JSON (<c>fn:map</c>, <c>fn:array</c> and so
/// on) into JSON, for <c>fn:xml-to-json</c>.
/// </summary>
/// <remarks>
/// The output goes to a <see cref="UnicodeBuilder"/> for the Java's <c>UniStringConsumer</c>
/// (the only kind of consumer the port's xml-to-json uses). Not ported: the private
/// <c>stripLeadingZeros</c> and its regular expression, which nothing calls.
/// </remarks>
internal class JsonReceiver : IReceiver
{
    private const string ErrInput = "FOJS0006";

    private static readonly UnicodeString ULsqbSpace = StringTool.FromCharSequence("[ ");
    private static readonly UnicodeString ULsqb = new UnicodeChar('[');
    private static readonly UnicodeString USpaceRsqb = StringTool.FromCharSequence(" ]");
    private static readonly UnicodeString URsqb = new UnicodeChar(']');
    private static readonly UnicodeString ULcurlySpace = StringTool.FromCharSequence("{ ");
    private static readonly UnicodeString ULcurly = new UnicodeChar('{');
    private static readonly UnicodeString USpaceRcurly = StringTool.FromCharSequence(" }");
    private static readonly UnicodeString URcurly = new UnicodeChar('}');
    private static readonly UnicodeString UNull = StringTool.FromCharSequence("null");
    private static readonly UnicodeString UQuot = new UnicodeChar('"');

    private static readonly Func<int, bool> IsControlChar = c => c < 31 || (c >= 127 && c <= 159);

    private readonly UnicodeBuilder _textBuffer = new(128);
    private readonly Stack<INodeName> _stack = new();
    private readonly Stack<HashSet<UnicodeString>> _keyChecker = new();
    private UnicodeBuilder? _output;
    private bool _atStart = true;
    private bool _escaped;
    private bool _retainNumberFormat;

    /// <summary>Creates the receiver.</summary>
    /// <param name="pipe">The pipeline configuration.</param>
    /// <param name="context">The dynamic context.</param>
    /// <param name="output">Where the JSON goes.</param>
    public JsonReceiver(PipelineConfiguration pipe, IXPathContext? context, UnicodeBuilder output)
    {
        PipelineConfiguration = pipe ?? throw new ArgumentNullException(nameof(pipe));
        _output = output ?? throw new ArgumentNullException(nameof(output));
        Context = context;
    }

    /// <summary>The dynamic context.</summary>
    public IXPathContext? Context { get; }

    /// <inheritdoc/>
    public PipelineConfiguration PipelineConfiguration { get; set; }

    /// <inheritdoc/>
    public string? SystemId
    {
        get => null;
        set
        {
            // no action
        }
    }

    /// <summary>Whether the JSON is indented (the <c>indent</c> option).</summary>
    public bool Indenting { get; set; }

    /// <summary>Whether a solidus is escaped (the <c>escape-solidus</c> option).</summary>
    public bool EscapeSolidus { get; set; } = true;

    /// <summary>Sets whether numbers keep their lexical form (XPath 4.0).</summary>
    /// <param name="flag">Whether they do.</param>
    public void SetRetainNumberFormat(bool flag) => _retainNumberFormat = flag;

    private UnicodeBuilder Output => _output ?? throw new InvalidOperationException("The receiver is closed");

    /// <inheritdoc/>
    public void Open()
    {
        // the Java opens its UniStringConsumer, which for a UnicodeBuilder does nothing
    }

    /// <inheritdoc/>
    public void StartDocument(int properties)
    {
    }

    /// <inheritdoc/>
    public void EndDocument()
    {
    }

    /// <inheritdoc/>
    public void SetUnparsedEntity(string name, string systemId, string? publicId)
    {
    }

    /// <inheritdoc/>
    public void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes, NamespaceMap namespaces,
        ILocation location, int properties)
    {
        if (elemName is null)
        {
            throw new ArgumentNullException(nameof(elemName));
        }
        if (attributes is null)
        {
            throw new ArgumentNullException(nameof(attributes));
        }
        var parent = _stack.Count == 0 ? null : _stack.Peek().LocalPart;
        var inMap = parent == "map" || _stack.Count == 0;
        _stack.Push(elemName);
        if (!elemName.HasUri(NamespaceUri.Fn))
        {
            throw new XPathException("xml-to-json: element found in wrong namespace: " +
                                     elemName.StructuredQName.EQName, ErrInput);
        }
        UnicodeString? key = null;
        UnicodeString? escapedAtt = null;
        UnicodeString? escapedKey = null;
        foreach (var att in attributes)
        {
            var attName = att.NodeName;
            if (attName.HasUri(NamespaceUri.Null))
            {
                switch (attName.LocalPart)
                {
                    case "key":
                        if (!inMap)
                        {
                            throw new XPathException(
                                "xml-to-json: The key attribute is allowed only on elements within a map", ErrInput);
                        }
                        key = StringView.Of(att.Value);
                        break;
                    case "escaped-key":
                        if (!inMap)
                        {
                            throw new XPathException(
                                "xml-to-json: The escaped-key attribute is allowed only on elements within a map", ErrInput);
                        }
                        escapedKey = StringView.Of(att.Value);
                        break;
                    case "escaped":
                        // At the top level the escaped attribute is ignored, whatever element it is on
                        // (W3C bugs 29917 and 30077)
                        var allowed = _stack.Count == 1 || elemName.LocalPart == "string";
                        if (!allowed)
                        {
                            throw new XPathException(
                                "xml-to-json: The escaped attribute is allowed only on the <string> element", ErrInput);
                        }
                        escapedAtt = StringView.Of(att.Value);
                        break;
                    default:
                        throw new XPathException("xml-to-json: Disallowed attribute in input: " + attName.DisplayName, ErrInput);
                }
            }
            else if (attName.HasUri(NamespaceUri.Fn))
            {
                throw new XPathException("xml-to-json: Disallowed attribute in input: " + attName.DisplayName, ErrInput);
            }
            // attributes in other namespaces are ignored
        }
        if (!_atStart)
        {
            Output.Append(StringConstants.Comma);
            if (Indenting)
            {
                Indent(_stack.Count);
            }
        }
        if (inMap && _keyChecker.Count > 0)
        {
            if (key is null)
            {
                throw new XPathException("xml-to-json: Child elements of <map> must have a key attribute", ErrInput);
            }
            var alreadyEscaped = false;
            if (escapedKey is not null)
            {
                try
                {
                    alreadyEscaped = StringConverter.StringToBoolean.Instance.ConvertString(escapedKey).AsAtomic().EffectiveBooleanValue();
                }
                catch (XPathException)
                {
                    throw new XPathException("xml-to-json: Value of escaped-key attribute '" + Err.Wrap(escapedKey) +
                                             "' is not a valid xs:boolean", ErrInput);
                }
            }
            key = alreadyEscaped
                ? HandleEscapedString(key)
                : Escape(key, new EscapeOptions(false, !EscapeSolidus, true, IsControlChar));
            var normalizedKey = alreadyEscaped ? Unescape(key) : key;
            if (!_keyChecker.Peek().Add(normalizedKey))
            {
                throw new XPathException("xml-to-json: duplicate key value " + Err.Wrap(key), ErrInput);
            }
            var separator = Indenting ? " : " : ":";
            Output.Append('"').Append(key).Append('"').Append(separator);
        }
        var local = elemName.LocalPart;
        CheckParent(local, parent);
        switch (local)
        {
            case "array":
                if (Indenting)
                {
                    Indent(_stack.Count);
                    Output.Append(ULsqbSpace);
                }
                else
                {
                    Output.Append(ULsqb);
                }
                _atStart = true;
                break;
            case "map":
                if (Indenting)
                {
                    Indent(_stack.Count);
                    Output.Append(ULcurlySpace);
                }
                else
                {
                    Output.Append(ULcurly);
                }
                _atStart = true;
                _keyChecker.Push([]);
                break;
            case "null":
                Output.Append(UNull);
                _atStart = false;
                break;
            case "string":
                if (escapedAtt is not null)
                {
                    try
                    {
                        _escaped = StringConverter.StringToBoolean.Instance.ConvertString(escapedAtt).AsAtomic().EffectiveBooleanValue();
                    }
                    catch (XPathException)
                    {
                        // The Java's message shows the field's value, not the attribute's
                        throw new XPathException("xml-to-json: value of escaped attribute (" +
                                                 (_escaped ? "true" : "false") + ") is not a valid xs:boolean", ErrInput);
                    }
                }
                _atStart = false;
                break;
            case "boolean":
            case "number":
                _atStart = false;
                break;
            default:
                throw new XPathException("xml-to-json: unknown element <" + local + ">", ErrInput);
        }
        _textBuffer.Clear();
    }

    private static void CheckParent(string child, string? parent)
    {
        if (parent is "null" or "string" or "number" or "boolean")
        {
            throw new XPathException("xml-to-json: " + Err.IndefiniteArticleFor(child, true) + " "
                                     + Err.Wrap(child, Err.Element) + " element cannot appear as a child of "
                                     + Err.Wrap(parent, Err.Element), ErrInput);
        }
    }

    /// <inheritdoc/>
    public void EndElement()
    {
        var name = _stack.Pop();
        var local = name.LocalPart;
        var content = _textBuffer.ToUnicodeString();
        var uContent = content;
        if (local == "boolean")
        {
            bool b;
            try
            {
                b = StringConverter.StringToBoolean.Instance.ConvertString(uContent).AsAtomic().EffectiveBooleanValue();
            }
            catch (XPathException)
            {
                throw new XPathException("xml-to-json: Value of <boolean> element is not a valid xs:boolean", ErrInput);
            }
            Output.Append(b ? StringConstants.True : StringConstants.False);
        }
        else if (local == "number")
        {
            if (_retainNumberFormat)
            {
                // XPath 4.0
                CheckNumber(uContent);
                uContent = Whitespace.Trim(uContent);
                var negative = false;
                if (uContent.CodePointAt(0) == '+')
                {
                    uContent = uContent.Substring(1);
                }
                else if (uContent.CodePointAt(0) == '-')
                {
                    uContent = uContent.Substring(1);
                    negative = true;
                }
                // leading zeros that aren't needed are dropped
                while (uContent.CodePointAt(0) == '0' && uContent.Length > 1 &&
                       uContent.CodePointAt(1) != '.' &&
                       uContent.CodePointAt(1) != 'e' && uContent.CodePointAt(1) != 'E')
                {
                    uContent = uContent.Substring(1);
                }
                if (uContent.CodePointAt(0) == '.')
                {
                    uContent = new UnicodeChar('0').Concat(uContent);
                }
                if (negative)
                {
                    uContent = new UnicodeChar('-').Concat(uContent);
                }
                var point = uContent.IndexOf('.');
                if (point >= 0)
                {
                    if (point == uContent.Length - 1)
                    {
                        uContent = uContent.Concat(new UnicodeChar('0'));
                    }
                    else if (uContent.CodePointAt(point + 1) is 'e' or 'E')
                    {
                        uContent = uContent.Substring(0, point + 1).Concat(new UnicodeChar('0').Concat(uContent.Substring(point + 1)));
                    }
                }
                Output.Append(uContent);
            }
            else
            {
                // XPath 3.1
                var d = CheckNumber(uContent);
                Output.Append(new DoubleValue(d).UnicodeStringValue);
            }
        }
        else if (local == "string")
        {
            Output.Append(UQuot);
            Output.Append(_escaped
                ? HandleEscapedString(content)
                : Escape(content, new EscapeOptions(false, !EscapeSolidus, true, IsControlChar)));
            Output.Append(UQuot);
        }
        else if (!Whitespace.IsAllWhite(uContent))
        {
            throw new XPathException("xml-to-json: Element " + name.DisplayName + " must have no text content", ErrInput);
        }
        _textBuffer.Clear();
        _escaped = false;
        if (local == "array")
        {
            Output.Append(Indenting ? USpaceRsqb : URsqb);
        }
        else if (local == "map")
        {
            _keyChecker.Pop();
            Output.Append(Indenting ? USpaceRcurly : URcurly);
        }
        _atStart = false;
    }

    // The number's value, which must be finite, under XSD 1.1's rules.
    private double CheckNumber(UnicodeString content)
    {
        double d;
        try
        {
            d = StringToDouble11.Instance.StringToNumber(content);
        }
        catch (FormatException)
        {
            throw new XPathException("xml-to-json: Invalid number: " + _textBuffer, ErrInput);
        }
        if (double.IsNaN(d) || double.IsInfinity(d))
        {
            throw new XPathException("xml-to-json: Infinity and NaN are not allowed", ErrInput);
        }
        return d;
    }

    // A string the input says is escaped already: checks its escape sequences, and escapes what
    // JSON needs escaped that isn't.
    private static UnicodeString HandleEscapedString(UnicodeString str)
    {
        // checks that the escape sequences are valid
        Unescape(str);
        var tb = TwineBuilder.Make(str.Length32);
        var afterEscapeChar = false;
        foreach (var c in str.CodePoints())
        {
            if (c == '"' && !afterEscapeChar)
            {
                tb = tb.Append('\\').Append('"');
            }
            else if (c < 32 || (c >= 127 && c < 160))
            {
                tb = c switch
                {
                    '\b' => tb.Append('\\').Append('b'),
                    '\f' => tb.Append('\\').Append('f'),
                    '\n' => tb.Append('\\').Append('n'),
                    '\r' => tb.Append('\\').Append('r'),
                    '\t' => tb.Append('\\').Append('t'),
                    _ => tb.Append('\\').Append('u').Append(Hex4(c, true)),
                };
            }
            else if (c == '/' && !afterEscapeChar)
            {
                tb = tb.Append('\\').Append('/');
            }
            else
            {
                tb = tb.Append(c);
            }
            afterEscapeChar = c == '\\' && !afterEscapeChar;
        }
        return tb.ToUnicodeString();
    }

    /// <summary>How <see cref="Escape"/> escapes (the Java's <c>EscapeOptions</c> record).</summary>
    /// <param name="retainQuot">Whether a quotation mark is left unescaped.</param>
    /// <param name="retainSlash">Whether a solidus is left unescaped.</param>
    /// <param name="upperCaseHex">Whether hexadecimal escapes use upper case.</param>
    /// <param name="hexEscapes">The other characters written as <c>\uXXXX</c>.</param>
    public readonly struct EscapeOptions(bool retainQuot, bool retainSlash, bool upperCaseHex, Func<int, bool> hexEscapes)
    {
        /// <summary>Whether a quotation mark is left unescaped.</summary>
        public bool RetainQuot { get; } = retainQuot;

        /// <summary>Whether a solidus is left unescaped.</summary>
        public bool RetainSlash { get; } = retainSlash;

        /// <summary>Whether hexadecimal escapes use upper case.</summary>
        public bool UpperCaseHex { get; } = upperCaseHex;

        /// <summary>The other characters written as <c>\uXXXX</c>.</summary>
        public Func<int, bool> HexEscapes { get; } = hexEscapes;
    }

    /// <summary>Escapes a string for JSON.</summary>
    /// <param name="input">The string.</param>
    /// <param name="options">How to escape.</param>
    /// <returns>The escaped string.</returns>
    public static UnicodeString Escape(UnicodeString input, EscapeOptions options)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        var tb = TwineBuilder.Make(input.Length32);
        foreach (var c in input.CodePoints())
        {
            switch (c)
            {
                case '"':
                    if (!options.RetainQuot)
                    {
                        tb = tb.Append('\\');
                    }
                    tb = tb.Append('"');
                    break;
                case '\b':
                    tb = tb.Append('\\').Append('b');
                    break;
                case '\f':
                    tb = tb.Append('\\').Append('f');
                    break;
                case '\n':
                    tb = tb.Append('\\').Append('n');
                    break;
                case '\r':
                    tb = tb.Append('\\').Append('r');
                    break;
                case '\t':
                    tb = tb.Append('\\').Append('t');
                    break;
                case '/':
                    if (!options.RetainSlash)
                    {
                        tb = tb.Append('\\');
                    }
                    tb = tb.Append('/'); // W3C bug 29665, Saxon bug 2849
                    break;
                case '\\':
                    tb = tb.Append('\\').Append('\\');
                    break;
                default:
                    if (options.HexEscapes(c))
                    {
                        var uc = options.UpperCaseHex;
                        if (c > 65535)
                        {
                            tb = tb.Append('\\').Append('u').Append(Hex4(Utf16CharacterSet.HighSurrogate(c), uc));
                            tb = tb.Append('\\').Append('u').Append(Hex4(Utf16CharacterSet.LowSurrogate(c), uc));
                        }
                        else
                        {
                            tb = tb.Append('\\').Append('u').Append(Hex4(c, uc));
                        }
                    }
                    else
                    {
                        tb = tb.Append(c);
                    }
                    break;
            }
        }
        return tb.ToUnicodeString();
    }

    /// <summary>A code point as four hexadecimal digits.</summary>
    /// <param name="c">The code point.</param>
    /// <param name="upperCase">Whether the letters are upper case.</param>
    /// <returns>The digits.</returns>
    public static string Hex4(int c, bool upperCase) => JsonParser.Hex4(c, upperCase);

    /// <inheritdoc/>
    public void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if (chars is null)
        {
            throw new ArgumentNullException(nameof(chars));
        }
        if (_stack.Count > 0 && !Whitespace.IsAllWhite(chars))
        {
            var local = _stack.Peek().LocalPart;
            if (local is "map" or "array")
            {
                throw new XPathException("xml-to-json: Element " + local + " must have no text content", ErrInput);
            }
        }
        _textBuffer.Append(chars);
    }

    /// <inheritdoc/>
    public void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
    }

    /// <inheritdoc/>
    public void Comment(UnicodeString content, ILocation location, int properties)
    {
    }

    /// <inheritdoc/>
    public void Append(IItem item, ILocation location, int properties) =>
        ReceiverDefaults.Append(this, item, location, properties);

    /// <inheritdoc/>
    public void Append(IItem item) => ReceiverDefaults.Append(this, item);

    /// <inheritdoc/>
    public void Close() => _output = null;

    /// <inheritdoc/>
    public bool UsesTypeAnnotations => false;

    /// <inheritdoc/>
    public bool HandlesAppend => false;

    private void Indent(int depth)
    {
        Output.Append(StringConstants.Newline);
        for (var i = 0; i < depth; i++)
        {
            Output.Append(StringConstants.SingleSpace);
        }
    }

    private static bool IsHexDigits(string digits)
    {
        foreach (var c in digits)
        {
            if (!Uri.IsHexDigit(c))
            {
                return false;
            }
        }
        return true;
    }

    // Java's Integer.parseInt(s, 16) for four characters: an optional sign, then hex digits.
    private static int JavaParseHex(string s)
    {
        var negative = s.Length > 1 && s[0] == '-';
        var digits = s.Length > 1 && s[0] is '-' or '+' ? s.Substring(1) : s;
        if (digits.Length == 0 || !IsHexDigits(digits))
        {
            throw new FormatException("For input string: \"" + s + "\" under radix 16");
        }
        var value = int.Parse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
        return negative ? -value : value;
    }

    private static UnicodeString Unescape(UnicodeString literal)
    {
        if (literal.IndexOf('\\') < 0)
        {
            return literal;
        }
        var buffer = new UnicodeBuilder();
        for (long i = 0; i < literal.Length; i++)
        {
            var c = literal.CodePointAt(i);
            if (c == '\\')
            {
                if (i++ == literal.Length - 1)
                {
                    throw new XPathException("String '" + Err.Wrap(literal) + "' ends in backslash ", "FOJS0007");
                }
                switch (literal.CodePointAt(i))
                {
                    case '"':
                        buffer.Append('"');
                        break;
                    case '\\':
                        buffer.Append('\\');
                        break;
                    case '/':
                        buffer.Append('/');
                        break;
                    case 'b':
                        buffer.Append('\b');
                        break;
                    case 'f':
                        buffer.Append('\f');
                        break;
                    case 'n':
                        buffer.Append('\n');
                        break;
                    case 'r':
                        buffer.Append('\r');
                        break;
                    case 't':
                        buffer.Append('\t');
                        break;
                    case 'u':
                        int code;
                        try
                        {
                            var hex = literal.Substring(i + 1, i + 5).ToString();
                            code = JavaParseHex(hex);
                        }
                        catch (Exception e) when (e is FormatException or ArgumentOutOfRangeException or IndexOutOfRangeException)
                        {
                            throw new XPathException("Invalid hex escape sequence in string '" + Err.Wrap(literal) + "'", "FOJS0007");
                        }
                        buffer.Append((char)code);
                        i += 4;
                        break;
                    default:
                        var next = literal.CodePointAt(i);
                        var xx = next < 256
                            ? next.ToString(CultureInfo.InvariantCulture)
                            : "x" + next.ToString("x", CultureInfo.InvariantCulture);
                        throw new XPathException("Unknown escape sequence \\" + xx, "FOJS0007");
                }
            }
            else
            {
                buffer.Append(c);
            }
        }
        return buffer.ToUnicodeString();
    }
}
