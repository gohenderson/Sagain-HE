// Ported from net/sf/saxon/ma/json/JsonParser.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using Sagain.Expr;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Serialize.CharCode;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Ma.Json;

/// <summary>A parser for JSON, which tells a <see cref="JsonHandler"/> what it finds.</summary>
/// <remarks>
/// The input is a sequence of code points (the Java's <c>IntIterator</c>). Not ported:
/// <c>obtainShape</c> and its pool of map shapes, which nothing in Saxon-HE calls.
/// </remarks>
internal class JsonParser
{
    /// <summary>The <c>escape</c> option.</summary>
    public const int Escape = 1;

    /// <summary>Any value may be at the top level.</summary>
    public const int AllowAnyTopLevel = 2;

    /// <summary>The <c>liberal</c> option.</summary>
    public const int Liberal = 4;

    /// <summary>The <c>validate</c> option.</summary>
    public const int Validate = 8;

    /// <summary><c>duplicates: retain</c>.</summary>
    public const int DuplicatesRetained = 32;

    /// <summary><c>duplicates: use-last</c>.</summary>
    public const int DuplicatesLast = 64;

    /// <summary><c>duplicates: use-first</c>.</summary>
    public const int DuplicatesFirst = 128;

    /// <summary><c>duplicates: reject</c>.</summary>
    public const int DuplicatesRejected = 256;

    /// <summary>Numbers are kept as their strings (json-to-xml).</summary>
    public const int NumericFormatRetained = 512;

    /// <summary>The <c>retain-order</c> option.</summary>
    public const int OrderRetained = 1024;

    /// <summary>Any of the <c>duplicates</c> options.</summary>
    public const int DuplicatesSpecified = DuplicatesFirst | DuplicatesLast | DuplicatesRetained | DuplicatesRejected;

    /// <summary>How deeply objects and arrays may be nested.</summary>
    public const int NestingLimit = 10000;

    private const string ErrGrammar = "FOJS0001";
    private const string ErrDuplicate = "FOJS0003";
    private const string ErrSchema = "FOJS0004";
    private const string ErrOptions = "FOJS0005";
    private const string ErrLimits = "FOJS0001"; // no specific code in the spec

    private IFunctionItem? _numberParser;
    private int _nesting;
    private Func<UnicodeString, UnicodeString>? _fallbackFunction;

    /// <summary>The tokens.</summary>
    public enum JsonToken
    {
        /// <summary><c>[</c></summary>
        Lsqb,

        /// <summary><c>]</c></summary>
        Rsqb,

        /// <summary><c>{</c></summary>
        Lcurly,

        /// <summary><c>}</c></summary>
        Rcurly,

        /// <summary>A string literal.</summary>
        StringLiteral,

        /// <summary>A numeric literal.</summary>
        NumericLiteral,

        /// <summary><c>true</c></summary>
        True,

        /// <summary><c>false</c></summary>
        False,

        /// <summary><c>null</c></summary>
        Null,

        /// <summary><c>:</c></summary>
        Colon,

        /// <summary><c>,</c></summary>
        Comma,

        /// <summary>A name without quotes (liberal parsing).</summary>
        UnquotedString,

        /// <summary>The end of the input.</summary>
        Eof,
    }

    /// <summary>Parses JSON, with options as flags.</summary>
    /// <param name="input">The JSON, as code points.</param>
    /// <param name="flags">The options (<see cref="GetFlags"/>).</param>
    /// <param name="handler">The handler to tell what is found.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">The JSON is not valid (FOJS0001), or the handler failed.</exception>
    public void Parse(IEnumerable<int> input, int flags, JsonHandler handler, IXPathContext context)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        if (handler is null)
        {
            throw new ArgumentNullException(nameof(handler));
        }
        using var codePoints = input.GetEnumerator();
        var t = new JsonTokenizer(codePoints);
        if (t.AtEnd)
        {
            InvalidJson("An empty string is not valid JSON", ErrGrammar, 1);
        }
        if ((flags & Escape) == 0 && handler.FallbackFunction is not null)
        {
            var fallback = handler.FallbackFunction;
            // The Java wraps an error from the fallback function in an UncheckedXPathException,
            // which parse() unwraps, giving it the code FOJS0001 if it has none.
            _fallbackFunction = esc =>
            {
                try
                {
                    var result = fallback.Call(context, [new StringValue(esc)]).Head();
                    return result is null ? EmptyUnicodeString.Instance : result.UnicodeStringValue;
                }
                catch (XPathException e)
                {
                    throw e.MaybeWithErrorCode("FOJS0001");
                }
            };
        }
        t.Next();
        try
        {
            ParseConstruct(handler, t, flags, context);
        }
        catch (InvalidOperationException e)
        {
            // for example, unmatched surrogate pairs
            InvalidJson(e.Message, ErrGrammar, t.LineNumber);
        }
        t.Next();
        if (t.CurrentToken != JsonToken.Eof)
        {
            InvalidJson("Unexpected token beyond end of JSON input", ErrGrammar, t.LineNumber);
        }
    }

    /// <summary>The parsing options as flags.</summary>
    /// <param name="options">The checked options.</param>
    /// <param name="allowValidate">Whether the <c>validate</c> option is allowed.</param>
    /// <param name="isSchemaAware">Whether the processor is schema-aware (only with <paramref name="allowValidate"/>).</param>
    /// <returns>The flags.</returns>
    /// <exception cref="XPathException">An option is not valid.</exception>
    public static int GetFlags(IDictionary<string, IGroundedValue> options, bool allowValidate, bool isSchemaAware)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }
        var flags = 0;
        if (options.TryGetValue("escape", out var escape) && ((BooleanValue)escape).BoolValue)
        {
            flags |= Escape;
            if (options.TryGetValue("fallback", out var fb) && fb is not null)
            {
                throw new XPathException("Cannot specify a fallback function when escape=true", "FOJS0005");
            }
        }
        if (options.TryGetValue("retain-order", out var retainOrder) && ((BooleanValue)retainOrder).BoolValue)
        {
            flags |= OrderRetained;
        }
        if (options.TryGetValue("liberal", out var liberal) && ((BooleanValue)liberal).BoolValue)
        {
            flags |= Liberal;
            flags |= AllowAnyTopLevel;
        }
        var validate = false;
        if (allowValidate)
        {
            validate = ((BooleanValue)options["validate"]).BoolValue;
            if (validate)
            {
                if (!isSchemaAware)
                {
                    Error("Requiring validation on non-schema-aware processor", ErrSchema);
                }
                flags |= Validate;
            }
        }
        if (options.TryGetValue("duplicates", out var dup))
        {
            var duplicates = ((StringValue)dup).StringValue;
            switch (duplicates)
            {
                case "reject":
                    flags |= DuplicatesRejected;
                    break;
                case "use-last":
                    flags |= DuplicatesLast;
                    break;
                case "use-first":
                    flags |= DuplicatesFirst;
                    break;
                case "retain":
                    flags |= DuplicatesRetained;
                    break;
                default:
                    Error("Invalid value for 'duplicates' option", ErrOptions);
                    break;
            }
            if (validate && duplicates == "retain")
            {
                Error("The options validate:true and duplicates:retain cannot be used together", ErrOptions);
            }
        }
        return flags;
    }

    private void ParseConstruct(JsonHandler handler, JsonTokenizer tokenizer, int flags, IXPathContext context)
    {
        if (_nesting > NestingLimit)
        {
            // .NET can't catch a stack overflow, so the nesting is limited
            InvalidJson("Objects are too deeply nested", ErrLimits, tokenizer.LineNumber);
        }
        var tok = tokenizer.CurrentToken;
        switch (tok)
        {
            case JsonToken.Lcurly:
                _nesting++;
                ParseObject(handler, tokenizer, flags, context);
                _nesting--;
                break;
            case JsonToken.Lsqb:
                _nesting++;
                ParseArray(handler, tokenizer, flags, context);
                _nesting--;
                break;
            case JsonToken.NumericLiteral:
                var lexical = tokenizer.CurrentTokenValue!.ToString();
                var d = ParseNumericLiteral(lexical, flags, tokenizer.LineNumber, context);
                if (d is null)
                {
                    handler.WriteNull();
                }
                else
                {
                    handler.WriteNumeric(lexical, d);
                }
                break;
            case JsonToken.True:
                handler.WriteBoolean(true);
                break;
            case JsonToken.False:
                handler.WriteBoolean(false);
                break;
            case JsonToken.Null:
                handler.WriteNull();
                break;
            case JsonToken.StringLiteral:
                handler.WriteString(ProcessStringLiteral(tokenizer.CurrentTokenValue!, flags));
                break;
            default:
                InvalidJson("Unexpected symbol: " + tokenizer.CurrentTokenValue, ErrGrammar, tokenizer.LineNumber);
                break;
        }
    }

    // A string literal (key or value), everything between the quotes as written: the tokenizer
    // only finds the closing quote, and escape sequences are handled here.
    private UnicodeString ProcessStringLiteral(UnicodeString literal, int flags) =>
        (flags & Escape) != 0 ? ProcessStringWithEscape(literal) : ProcessStringWithoutEscape(literal, flags);

    // escape=true: rejects invalid JSON; keeps escape sequences for special characters; combines
    // surrogate pairs, escaped or not; unescapes other escape sequences (such as \/ or %);
    // and escapes special characters written as themselves.
    private static UnicodeString ProcessStringWithEscape(UnicodeString literal)
    {
        var pendingHighSurrogate = -1;
        string? pendingHighSurrogateHex = null;
        var tb = TwineBuilder.Make(literal.Length32);
        using var codePoints = literal.CodePoints().GetEnumerator();
        while (codePoints.MoveNext())
        {
            var ch = codePoints.Current;
            if (ch == '\\')
            {
                if (codePoints.MoveNext())
                {
                    ch = codePoints.Current;
                    if (ch == 'u')
                    {
                        var hex = ExpectHex(codePoints) + ExpectHex(codePoints) + ExpectHex(codePoints) + ExpectHex(codePoints);
                        var escapedChar = (char)int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                        if (Utf16CharacterSet.IsSurrogate(escapedChar))
                        {
                            if (pendingHighSurrogate > 0 && Utf16CharacterSet.IsLowSurrogate(escapedChar))
                            {
                                tb = tb.Append(Utf16CharacterSet.CombinePair((char)pendingHighSurrogate, escapedChar));
                                pendingHighSurrogate = -1;
                            }
                            else if (Utf16CharacterSet.IsHighSurrogate(escapedChar))
                            {
                                pendingHighSurrogate = escapedChar;
                                pendingHighSurrogateHex = hex;
                            }
                            else if (Utf16CharacterSet.IsLowSurrogate(escapedChar))
                            {
                                // an unmatched low surrogate
                                tb = tb.Append('\\').Append('u').Append(hex);
                            }
                        }
                        else
                        {
                            if (pendingHighSurrogate > 0)
                            {
                                // an unmatched high surrogate
                                tb = tb.Append('\\').Append('u').Append(pendingHighSurrogateHex!);
                                pendingHighSurrogate = -1;
                            }
                            tb = IsSpecial(escapedChar) ? EscapeSpecialChar(tb, escapedChar) : tb.Append(escapedChar);
                        }
                    }
                    else
                    {
                        if (pendingHighSurrogate > 0)
                        {
                            tb = tb.Append('\\').Append('u').Append(pendingHighSurrogateHex!);
                            pendingHighSurrogate = -1;
                        }
                        if (ch is '\\' or 'n' or 't' or 'r' or 'b' or 'f')
                        {
                            tb = tb.Append('\\').Append(ch);
                        }
                        else if (ch is '/' or '"')
                        {
                            tb = tb.Append(ch);
                        }
                        else
                        {
                            InvalidJson("Unrecognized escape sequence in JSON string", "FOJS0001", -1);
                        }
                    }
                }
                else
                {
                    // the tokenizer never returns a string ending in a backslash
                    throw new InvalidOperationException("Unescaped backslash at end of string");
                }
            }
            else
            {
                if (ch < 0x20)
                {
                    InvalidJson("Unescaped control character 0x" + ch.ToString("x", CultureInfo.InvariantCulture), "FOJS0001", -1);
                }
                if (Utf16CharacterSet.IsSurrogate(ch))
                {
                    // A UnicodeString shouldn't hold unpaired surrogates, but code points read
                    // straight from a resource (json-doc) can
                    if (pendingHighSurrogate > 0 && Utf16CharacterSet.IsLowSurrogate(ch))
                    {
                        tb = tb.Append(Utf16CharacterSet.CombinePair((char)pendingHighSurrogate, (char)ch));
                        pendingHighSurrogate = -1;
                    }
                    else if (Utf16CharacterSet.IsHighSurrogate(ch))
                    {
                        pendingHighSurrogate = ch;
                        pendingHighSurrogateHex = Hex4(ch, true);
                    }
                    else if (Utf16CharacterSet.IsLowSurrogate(ch))
                    {
                        tb = tb.Append('\\').Append('u').Append(Hex4(ch, true));
                    }
                }
                else
                {
                    if (pendingHighSurrogate > 0)
                    {
                        tb = tb.Append('\\').Append('u').Append(pendingHighSurrogateHex!);
                        pendingHighSurrogate = -1;
                    }
                    tb = IsSpecial(ch) ? EscapeSpecialChar(tb, ch) : tb.Append(ch);
                }
            }
        }
        if (pendingHighSurrogate > 0)
        {
            tb = tb.Append('\\').Append('u').Append(pendingHighSurrogateHex!);
        }
        return tb.ToUnicodeString();
    }

    private static TwineBuilder EscapeSpecialChar(TwineBuilder tb, int ch) => ch switch
    {
        '\n' => tb.Append('\\').Append('n'),
        '\r' => tb.Append('\\').Append('r'),
        '\t' => tb.Append('\\').Append('t'),
        '\b' => tb.Append('\\').Append('b'),
        '\f' => tb.Append('\\').Append('f'),
        _ => tb.Append('\\').Append('u').Append(Hex4(ch, true)),
    };

    // escape=false: rejects invalid JSON; unescapes valid escape sequences; combines surrogate
    // pairs, escaped or not; and gives invalid escape sequences, and invalid code points written
    // as themselves (such as unpaired surrogates), to the fallback.
    private UnicodeString ProcessStringWithoutEscape(UnicodeString literal, int flags)
    {
        var pendingHighSurrogate = -1;
        string? pendingHighSurrogateHex = null;
        var tb = TwineBuilder.Make(literal.Length32);
        using var codePoints = literal.CodePoints().GetEnumerator();
        while (codePoints.MoveNext())
        {
            var ch = codePoints.Current;
            if (ch == '\\')
            {
                if (codePoints.MoveNext())
                {
                    ch = codePoints.Current;
                    if (ch == 'u')
                    {
                        var hex = ExpectHex(codePoints) + ExpectHex(codePoints) + ExpectHex(codePoints) + ExpectHex(codePoints);
                        var escapedChar = (char)int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                        if (Utf16CharacterSet.IsSurrogate(escapedChar))
                        {
                            if (pendingHighSurrogate > 0 && Utf16CharacterSet.IsLowSurrogate(escapedChar))
                            {
                                tb = tb.Append(Utf16CharacterSet.CombinePair((char)pendingHighSurrogate, escapedChar));
                                pendingHighSurrogate = -1;
                            }
                            else if (Utf16CharacterSet.IsHighSurrogate(escapedChar))
                            {
                                pendingHighSurrogate = escapedChar;
                                pendingHighSurrogateHex = hex;
                            }
                            else if (Utf16CharacterSet.IsLowSurrogate(escapedChar))
                            {
                                tb = tb.Append(Fallback("\\u" + hex));
                            }
                        }
                        else
                        {
                            if (pendingHighSurrogate > 0)
                            {
                                tb = tb.Append(Fallback("\\u" + pendingHighSurrogateHex));
                                pendingHighSurrogate = -1;
                            }
                            tb = IsInvalidXml(escapedChar) ? tb.Append(Fallback("\\u" + hex)) : tb.Append(escapedChar);
                        }
                    }
                    else
                    {
                        if (pendingHighSurrogate > 0)
                        {
                            tb = tb.Append(Fallback("\\u" + pendingHighSurrogateHex));
                            pendingHighSurrogate = -1;
                        }
                        switch (ch)
                        {
                            case '"':
                            case '/':
                            case '\\':
                                tb = tb.Append(ch);
                                break;
                            case 'n':
                                tb = tb.Append('\n');
                                break;
                            case 'r':
                                tb = tb.Append('\r');
                                break;
                            case 't':
                                tb = tb.Append('\t');
                                break;
                            case 'b':
                                tb = IsInvalidXml('\b') ? tb.Append(Fallback("\\b")) : tb.Append('\b');
                                break;
                            case 'f':
                                tb = IsInvalidXml('\f') ? tb.Append(Fallback("\\f")) : tb.Append('\f');
                                break;
                            default:
                                if ((flags & Liberal) != 0)
                                {
                                    tb = tb.Append(ch);
                                }
                                else
                                {
                                    // The Java concatenates the code point as a number
                                    InvalidJson("Invalid JSON escape sequence \\" + ch.ToString(CultureInfo.InvariantCulture), "FOJS0001", -1);
                                }
                                break;
                        }
                    }
                }
                else
                {
                    throw new InvalidOperationException("Unescaped backslash at end of string");
                }
            }
            else
            {
                if (ch < 0x20)
                {
                    InvalidJson("Unescaped control character 0x" + ch.ToString("x", CultureInfo.InvariantCulture), "FOJS0001", -1);
                }
                if (Utf16CharacterSet.IsSurrogate(ch))
                {
                    if (pendingHighSurrogate > 0 && Utf16CharacterSet.IsLowSurrogate(ch))
                    {
                        tb = tb.Append(Utf16CharacterSet.CombinePair((char)pendingHighSurrogate, (char)ch));
                        pendingHighSurrogate = -1;
                    }
                    else if (Utf16CharacterSet.IsHighSurrogate(ch))
                    {
                        pendingHighSurrogate = ch;
                        pendingHighSurrogateHex = Hex4(ch, true);
                    }
                    else if (Utf16CharacterSet.IsLowSurrogate(ch))
                    {
                        tb = tb.Append(Fallback("\\u" + Hex4(ch, true)));
                    }
                }
                else
                {
                    if (pendingHighSurrogate > 0)
                    {
                        tb = tb.Append('\\').Append('u').Append(pendingHighSurrogateHex!);
                        pendingHighSurrogate = -1;
                    }
                    tb = IsSpecial(ch) ? EscapeSpecialChar(tb, ch) : tb.Append(ch);
                }
            }
        }
        if (pendingHighSurrogate > 0)
        {
            tb = tb.Append(Fallback("\\u" + pendingHighSurrogateHex));
        }
        return tb.ToUnicodeString();
    }

    private static string ExpectHex(IEnumerator<int> cp)
    {
        if (cp.MoveNext())
        {
            var ch = cp.Current;
            if (ch is (>= '0' and <= '9') or (>= 'a' and <= 'f') or (>= 'A' and <= 'F'))
            {
                return ((char)ch).ToString();
            }
        }
        InvalidJson("Four hex digits required after \\u ", ErrGrammar, -1);
        return "";
    }

    // A C0 or C1 control character, a backslash, or a character that isn't valid in XML 1.0
    // (including unpaired surrogates).
    private static bool IsSpecial(int ch) =>
        ch < 0x20 || ch == '\\' || (ch >= 0x7F && ch <= 0x9F) || !XmlCharacterData.IsValid10(ch);

    private static bool IsInvalidXml(int ch) => !XmlCharacterData.IsValid10(ch);

    // The user's fallback function's result for an invalid character or escape sequence, or
    // U+FFFD without one.
    private string Fallback(string escapeSeq) =>
        _fallbackFunction is null ? "�" : _fallbackFunction(StringView.Of(escapeSeq)).ToString();

    private void ParseObject(JsonHandler handler, JsonTokenizer tokenizer, int flags, IXPathContext context)
    {
        var liberal = (flags & Liberal) != 0;
        handler.StartMap();
        var tok = tokenizer.Next();
        while (tok != JsonToken.Rcurly)
        {
            if (tok != JsonToken.StringLiteral && !(tok == JsonToken.UnquotedString && liberal))
            {
                InvalidJson("Property name must be a string literal (found " + ShowToken(tok, tokenizer.CurrentTokenValue) + ")",
                    ErrGrammar, tokenizer.LineNumber);
            }
            var key = ProcessStringLiteral(tokenizer.CurrentTokenValue!, flags);
            tok = tokenizer.Next();
            if (tok != JsonToken.Colon)
            {
                InvalidJson("Missing colon after \"" + Err.Wrap(key) + "\"", ErrGrammar, tokenizer.LineNumber);
            }
            tokenizer.Next();
            var duplicate = handler.SetKey(key);
            if (duplicate && (flags & DuplicatesRejected) != 0)
            {
                InvalidJson("Duplicate key value \"" + Err.Wrap(key) + "\"", ErrDuplicate, tokenizer.LineNumber);
            }
            if (!duplicate || (flags & (DuplicatesLast | DuplicatesRetained)) != 0)
            {
                ParseConstruct(handler, tokenizer, flags, context);
            }
            else
            {
                // use-first: parse the duplicate's value and drop it
                var h2 = new JsonHandler { Context = context };
                ParseConstruct(h2, tokenizer, flags, context);
            }
            tok = tokenizer.Next();
            if (tok == JsonToken.Comma)
            {
                tok = tokenizer.Next();
                if (tok == JsonToken.Rcurly)
                {
                    if (liberal)
                    {
                        break; // a trailing comma is tolerated
                    }
                    InvalidJson("Trailing comma after entry in object", ErrGrammar, tokenizer.LineNumber);
                }
            }
            else if (tok == JsonToken.Rcurly)
            {
                break;
            }
            else
            {
                InvalidJson("Unexpected token after value of \"" + Err.Wrap(key) + "\" property", ErrGrammar, tokenizer.LineNumber);
            }
        }
        handler.EndMap();
    }

    private void ParseArray(JsonHandler handler, JsonTokenizer tokenizer, int flags, IXPathContext context)
    {
        var liberal = (flags & Liberal) != 0;
        handler.StartArray();
        var tok = tokenizer.Next();
        if (tok == JsonToken.Rsqb)
        {
            handler.EndArray();
            return;
        }
        while (true)
        {
            ParseConstruct(handler, tokenizer, flags, context);
            tok = tokenizer.Next();
            if (tok == JsonToken.Comma)
            {
                tok = tokenizer.Next();
                if (tok == JsonToken.Rsqb)
                {
                    if (liberal)
                    {
                        break; // a trailing comma is tolerated
                    }
                    InvalidJson("Trailing comma after entry in array", ErrGrammar, tokenizer.LineNumber);
                }
            }
            else if (tok == JsonToken.Rsqb)
            {
                break;
            }
            else
            {
                InvalidJson("Unexpected token (" + ShowToken(tok, tokenizer.CurrentTokenValue) + ") after entry in array",
                    ErrGrammar, tokenizer.LineNumber);
            }
        }
        handler.EndArray();
    }

    private IItem? ParseNumericLiteral(string token, int flags, int lineNumber, IXPathContext context)
    {
        try
        {
            if ((flags & Liberal) == 0)
            {
                // the checks liberal parsing turns off
                if (token.StartsWith("+", StringComparison.Ordinal))
                {
                    InvalidJson("Leading + sign not allowed: " + token, ErrGrammar, lineNumber);
                }
                else
                {
                    var t = token;
                    if (t.StartsWith("-", StringComparison.Ordinal))
                    {
                        t = t.Substring(1);
                    }
                    if (t.StartsWith("0", StringComparison.Ordinal) &&
                        !(t == "0" || t.StartsWith("0.", StringComparison.Ordinal) || t.StartsWith("0e", StringComparison.Ordinal)
                          || t.StartsWith("0E", StringComparison.Ordinal)))
                    {
                        InvalidJson("Redundant leading zeroes not allowed: " + token, ErrGrammar, lineNumber);
                    }
                    if (t.EndsWith(".", StringComparison.Ordinal) || t.Contains(".e") || t.Contains(".E"))
                    {
                        InvalidJson("Empty fractional part not allowed", ErrGrammar, lineNumber);
                    }
                    if (t.StartsWith(".", StringComparison.Ordinal))
                    {
                        InvalidJson("Empty integer part not allowed", ErrGrammar, lineNumber);
                    }
                }
            }
            if (_numberParser is not null)
            {
                var args = new ISequence[] { StringValue.MakeUntypedAtomic(StringTool.FromCharSequence(token)) };
                var parserResult = SystemFunction.DynamicCall(_numberParser, context, args).Head();
                return parserResult is null && (flags & NumericFormatRetained) != 0 ? StringValue.EmptyString : parserResult;
            }
            if ((flags & NumericFormatRetained) != 0)
            {
                return new StringValue(token);
            }
            return new DoubleValue(StringToDouble.Instance.StringToNumber(StringView.Tidy(token)));
        }
        catch (FormatException e)
        {
            InvalidJson("Invalid numeric literal: " + e.Message, ErrGrammar, lineNumber);
            return DoubleValue.NaN;
        }
    }

    private static void Error(string message, string code) => throw new XPathException(message, code);

    private static void InvalidJson(string message, string code, int lineNumber) =>
        Error("Invalid JSON input on line " + lineNumber.ToString(CultureInfo.InvariantCulture) + ": " + message, code);

    /// <summary>A code point as four hexadecimal digits (the Java's <c>JsonReceiver.hex4</c>).</summary>
    /// <param name="c">The code point.</param>
    /// <param name="upperCase">Whether the letters are upper case.</param>
    /// <returns>The digits.</returns>
    public static string Hex4(int c, bool upperCase) =>
        c.ToString(upperCase ? "X4" : "x4", CultureInfo.InvariantCulture);

    /// <summary>A token, for a message.</summary>
    /// <param name="token">The token.</param>
    /// <param name="currentTokenValue">Its value.</param>
    /// <returns>The token as written.</returns>
    public static string ShowToken(JsonToken token, UnicodeString? currentTokenValue) => token switch
    {
        JsonToken.Lsqb => "[",
        JsonToken.Rsqb => "]",
        JsonToken.Lcurly => "{",
        JsonToken.Rcurly => "}",
        JsonToken.StringLiteral => "string (\"" + currentTokenValue + "\")",
        JsonToken.NumericLiteral => "number (" + currentTokenValue + ")",
        JsonToken.True => "true",
        JsonToken.False => "false",
        JsonToken.Null => "null",
        JsonToken.Colon => ":",
        JsonToken.Comma => ",",
        JsonToken.Eof => "<eof>",
        _ => "<" + JavaEnumName(token) + ">",
    };

    // The Java enum constant's name, as its toString() gives it.
    private static string JavaEnumName(JsonToken token) => token switch
    {
        JsonToken.UnquotedString => "UNQUOTED_STRING",
        _ => token.ToString().ToUpperInvariant(),
    };

    /// <summary>Sets the <c>number-parser</c> option's function.</summary>
    /// <param name="options">The checked options.</param>
    /// <exception cref="XPathException">The option isn't a function (XPTY0004).</exception>
    public void SetNumberParser(IDictionary<string, IGroundedValue> options)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }
        if (options.TryGetValue("number-parser", out var val) && val is not null)
        {
            var fn = val.Head();
            _numberParser = fn as IFunctionItem
                ?? throw new XPathException("Value of option 'number-parser' is not a function", "XPTY0004");
        }
    }

    // Splits the input into tokens.
    private sealed class JsonTokenizer
    {
        private readonly IEnumerator<int> _codePoints;
        private int _ch;

        public JsonTokenizer(IEnumerator<int> input)
        {
            _codePoints = input;
            ReadCh();
            AtEnd = _ch == -1;
            // a leading byte order mark is ignored
            if (_ch == 0xFEFF)
            {
                ReadCh();
            }
        }

        // Whether the input was empty (the Java asks the iterator before making the tokenizer).
        public bool AtEnd { get; }

        public int LineNumber { get; private set; } = 1;

        public JsonToken CurrentToken { get; private set; }

        public UnicodeString? CurrentTokenValue { get; private set; }

        public JsonToken Next()
        {
            CurrentToken = ReadToken();
            return CurrentToken;
        }

        private void ReadCh() => _ch = _codePoints.MoveNext() ? _codePoints.Current : -1;

        private JsonToken ReadToken()
        {
            if (_ch == -1)
            {
                return JsonToken.Eof;
            }
            while (_ch is '\n' or '\r' or ' ' or '\t')
            {
                if (_ch == '\n')
                {
                    LineNumber++;
                }
                ReadCh();
                if (_ch == -1)
                {
                    return JsonToken.Eof;
                }
            }
            switch (_ch)
            {
                case '[':
                    ReadCh();
                    return JsonToken.Lsqb;
                case '{':
                    ReadCh();
                    return JsonToken.Lcurly;
                case ']':
                    ReadCh();
                    return JsonToken.Rsqb;
                case '}':
                    ReadCh();
                    return JsonToken.Rcurly;
                case '"':
                    {
                        // A string literal: finds the closing quote that isn't escaped, and passes the
                        // raw string to the parser, which handles escapes and invalid characters
                        var tb = TwineBuilder.Make(64);
                        var afterBackslash = false;
                        while (true)
                        {
                            ReadCh();
                            switch (_ch)
                            {
                                case '"':
                                    if (afterBackslash)
                                    {
                                        tb = tb.Append(_ch);
                                        afterBackslash = false;
                                    }
                                    else
                                    {
                                        ReadCh();
                                        CurrentTokenValue = tb.ToUnicodeString();
                                        return JsonToken.StringLiteral;
                                    }
                                    break;
                                case '\\':
                                    afterBackslash = !afterBackslash;
                                    tb = tb.Append(_ch);
                                    break;
                                case -1:
                                    InvalidJson("Unclosed string literal at end of input", ErrGrammar, LineNumber);
                                    break;
                                default:
                                    afterBackslash = false;
                                    tb = tb.Append(_ch);
                                    break;
                            }
                        }
                    }
                case ':':
                    ReadCh();
                    return JsonToken.Colon;
                case ',':
                    ReadCh();
                    return JsonToken.Comma;
                case '-':
                case '+': // liberal parsing
                case '.': // liberal parsing
                case >= '0' and <= '9':
                    {
                        var tb = TwineBuilder.Make(16);
                        tb = tb.Append(_ch);
                        ReadCh();
                        while (_ch is (>= '0' and <= '9') or '-' or '+' or '.' or 'e' or 'E')
                        {
                            tb = tb.Append(_ch);
                            ReadCh();
                        }
                        CurrentTokenValue = tb.ToUnicodeString();
                        return JsonToken.NumericLiteral;
                    }
                default:
                    {
                        // unquoted strings, for liberal parsing
                        if (NameChecker.IsNCNameChar(_ch))
                        {
                            var tb = TwineBuilder.Make(32);
                            tb = tb.Append(_ch);
                            ReadCh();
                            while (_ch != -1 && NameChecker.IsNCNameChar(_ch))
                            {
                                tb = tb.Append(_ch);
                                ReadCh();
                            }
                            CurrentTokenValue = tb.ToUnicodeString();
                            var len = CurrentTokenValue.Length;
                            if (len == 4)
                            {
                                if (CurrentTokenValue.Equals(StringConstants.True))
                                {
                                    return JsonToken.True;
                                }
                                if (CurrentTokenValue.Equals(StringConstants.Null))
                                {
                                    return JsonToken.Null;
                                }
                            }
                            else if (len == 5 && CurrentTokenValue.Equals(StringConstants.False))
                            {
                                return JsonToken.False;
                            }
                            return JsonToken.UnquotedString;
                        }
                        InvalidJson("Unexpected character " + _ch.ToString(CultureInfo.InvariantCulture) + " (\\u" +
                                    _ch.ToString("x", CultureInfo.InvariantCulture) + ")", ErrGrammar, LineNumber);
                        return JsonToken.Eof;
                    }
            }
        }
    }
}
