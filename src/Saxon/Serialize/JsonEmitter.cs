// Ported from net/sf/saxon/serialize/JSONEmitter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;
using Sagain.Event;
using Sagain.JavaText;
using Sagain.Lib;
using Sagain.Ma.Json;
using Sagain.Om;
using Sagain.Serialize.CharCode;
using Sagain.Serialize.Jcs;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Serialize;

/// <summary>
/// Writes JSON text: the last stage of the json output method, called by
/// <see cref="JsonSerializer"/> (it isn't a receiver).
/// </summary>
internal class JsonEmitter
{
    private readonly Configuration _config;
    private readonly IUnicodeWriter _writer;
    private bool _normalize;
    private NormalizationForm _normalizationForm;
    private CharacterMap? _characterMap;
    private ICharacterSet _characterSet = Utf8CharacterSet.Instance;
    private bool _isIndenting;
    private bool _isJsonLines;
    private int _indentSpaces = 2;
    private bool _first = true;
    private bool _afterKey;
    private int _level;
    private readonly Stack<bool> _oneLinerStack = new();
    private bool _mustClose = true;
    private bool _escapeSolidus = true;
    private bool _canonical;
    private bool _unfailing;
    private readonly bool _is40;
    private JsonReceiver.EscapeOptions _escapeOptions;
    private JsonReceiver.EscapeOptions _canonicalEscapeOptions;

    /// <summary>The value that stands for JSON's <c>null</c>: the QName <c>fn:null</c>.</summary>
    public static readonly QNameValue JsonNull = new(new StructuredQName("", NamespaceUri.Fn, "null"), BuiltInAtomicType.QName);

    /// <summary>An emitter that writes to the writer.</summary>
    /// <param name="pipe">The pipeline.</param>
    /// <param name="writer">Where the JSON goes.</param>
    /// <param name="outputProperties">The serialization parameters.</param>
    public JsonEmitter(PipelineConfiguration pipe, IUnicodeWriter writer, OutputProperties outputProperties)
    {
        _config = (pipe ?? throw new ArgumentNullException(nameof(pipe))).Configuration;
        OutputProperties = outputProperties ?? throw new ArgumentNullException(nameof(outputProperties));
        SetOutputProperties(outputProperties);
        _writer = writer;
        var specVn = outputProperties.GetProperty(SaxonOutputKeys.SpecVersion);
        if (specVn is "40" or "4.0")
        {
            _is40 = true;
        }
    }

    /// <summary>The serialization parameters.</summary>
    public OutputProperties OutputProperties { get; private set; }

    /// <summary>Sets the serialization parameters.</summary>
    /// <param name="details">The parameters.</param>
    public void SetOutputProperties(OutputProperties details)
    {
        OutputProperties = details ?? throw new ArgumentNullException(nameof(details));
        if (details.GetProperty(OutputKeys.Indent) == "yes")
        {
            _isIndenting = true;
        }
        if (details.GetProperty(SaxonOutputKeys.JsonLines) == "yes")
        {
            _isJsonLines = true;
        }
        if (details.GetProperty(SaxonOutputKeys.Canonical) == "yes")
        {
            _canonical = true;
        }
        if (details.GetProperty(SaxonOutputKeys.Unfailing) == "yes" && !_canonical)
        {
            _unfailing = true;
        }
        if (details.GetProperty(SaxonOutputKeys.EscapeSolidus) == "no" || _canonical)
        {
            _escapeSolidus = false;
        }
        _escapeOptions = new JsonReceiver.EscapeOptions(
            false, !_escapeSolidus, false, c => c < 31 || (c >= 127 && c <= 159) || !_characterSet.InCharset(c));
        _canonicalEscapeOptions = new JsonReceiver.EscapeOptions(false, true, false, c => c < 31);
        var spaces = details.GetProperty(SaxonOutputKeys.IndentSpaces);
        if (spaces is not null && int.TryParse(spaces, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n))
        {
            _indentSpaces = n;
        }
        var encoding = details.GetProperty(OutputKeys.Encoding);
        try
        {
            _characterSet = _config.CharacterSetFactory.GetCharacterSet(encoding);
        }
        catch (XPathException)
        {
            _characterSet = Utf8CharacterSet.Instance;
        }
    }

    /// <summary>Whether <see cref="Close"/> closes the writer (otherwise it flushes it).</summary>
    /// <param name="mustClose">True to close it.</param>
    public void SetMustClose(bool mustClose) => _mustClose = mustClose;

    /// <summary>Normalizes strings to the given form.</summary>
    /// <param name="form">The form.</param>
    public void SetNormalizationForm(NormalizationForm form)
    {
        _normalize = true;
        _normalizationForm = form;
    }

    /// <summary>Maps characters in strings with the character map.</summary>
    /// <param name="map">The map.</param>
    public void SetCharacterMap(CharacterMap map) => _characterMap = map;

    /// <summary>Writes a key of a map.</summary>
    /// <param name="key">The key.</param>
    public void WriteKey(UnicodeString key)
    {
        var oneLiner = _oneLinerStack.Peek();
        ConditionalComma(false);
        Emit('"');
        Emit(Escape(key));
        Emit("\":");
        if (_isIndenting && !oneLiner)
        {
            Emit(" ");
        }
        _afterKey = true;
    }

    /// <summary>Writes an atomic value, or <c>null</c> for null.</summary>
    /// <param name="item">The value, or null.</param>
    /// <exception cref="XPathException">The value is NaN or infinite (SERE0020), when that isn't allowed.</exception>
    public void WriteAtomicValue(AtomicValue? item)
    {
        ConditionalComma(false);
        if (item is null)
        {
            Emit("null");
        }
        else if (item is NumericValue num)
        {
            if (item is DecimalValue && !_canonical)
            {
                Emit(num.UnicodeStringValue);
            }
            else if (num.IsNaN)
            {
                if (_unfailing && !_canonical)
                {
                    Emit("NaN");
                }
                else if (_is40 && !_canonical)
                {
                    Emit("null");
                }
                else
                {
                    throw new XPathException("JSON has no way of representing NaN", "SERE0020");
                }
            }
            else if (double.IsInfinity(num.ToDouble()))
            {
                if ((_unfailing || _is40) & !_canonical)
                {
                    Emit(num.ToDouble() < 0 ? "-1e9999" : "1e9999");
                }
                else
                {
                    throw new XPathException("JSON has no way of representing Infinity", "SERE0020");
                }
            }
            else if (num.IsNegativeZero)
            {
                Emit(_canonical ? "0" : "-0");
            }
            else
            {
                var val = num.ToDouble();
                Emit(Math.Abs(val) == 0.0 ? "0" : NumberToJson.SerializeNumber(val));
            }
        }
        else if (item is BooleanValue)
        {
            Emit(item.UnicodeStringValue);
        }
        else if (item is QNameValue && item.Equals(JsonNull))
        {
            Emit("null");
        }
        else
        {
            Emit('"');
            Emit(Escape(item.UnicodeStringValue));
            Emit('"');
        }
    }

    /// <summary>Writes a string.</summary>
    /// <param name="str">The string.</param>
    public void WriteStringValue(UnicodeString str)
    {
        ConditionalComma(false);
        Emit('"');
        Emit(Escape(str));
        Emit('"');
    }

    /// <summary>Starts an array.</summary>
    /// <param name="oneLiner">Whether to write it on one line when indenting.</param>
    public void StartArray(bool oneLiner)
    {
        EmitOpen('[', oneLiner);
        _level++;
    }

    /// <summary>Ends an array.</summary>
    public void EndArray() => EmitClose(']', _level--);

    /// <summary>Starts a map.</summary>
    /// <param name="oneLiner">Whether to write it on one line when indenting.</param>
    public void StartMap(bool oneLiner)
    {
        EmitOpen('{', oneLiner);
        _level++;
    }

    /// <summary>Ends a map.</summary>
    public void EndMap() => EmitClose('}', _level--);

    private void EmitOpen(char bracket, bool oneLiner)
    {
        ConditionalComma(true);
        _oneLinerStack.Push(oneLiner);
        Emit(bracket);
        _first = true;
        if (_isIndenting && oneLiner)
        {
            Emit(' ');
        }
    }

    private void EmitClose(char bracket, int level)
    {
        var oneLiner = _oneLinerStack.Pop();
        if (_isIndenting)
        {
            if (oneLiner || _isJsonLines)
            {
                Emit(' ');
            }
            else
            {
                Indent(level - 1);
            }
        }
        Emit(bracket);
        _first = false;
    }

    private void ConditionalComma(bool opening)
    {
        _ = opening;
        var wasFirst = _first;
        var oneLiner = _oneLinerStack.Count > 0 && _oneLinerStack.Peek();
        var actuallyIndenting = _isIndenting && _level != 0 && !oneLiner;
        if (_first)
        {
            _first = false;
        }
        else if (_level == 0 && _isJsonLines)
        {
            return;
        }
        else if (!_afterKey)
        {
            Emit(',');
            if (oneLiner && _isIndenting)
            {
                Emit(' ');
            }
        }
        if (wasFirst && _afterKey)
        {
            Emit(' ');
        }
        else if (actuallyIndenting && !_afterKey)
        {
            Emit('\n');
            for (var i = 0; i < _indentSpaces * _level; i++)
            {
                Emit(' ');
            }
        }
        _afterKey = false;
    }

    private void Indent(int level)
    {
        Emit('\n');
        for (var i = 0; i < _indentSpaces * level; i++)
        {
            Emit(' ');
        }
    }

    /// <summary>Starts a new line (between the items of JSON lines).</summary>
    public void NewLine() => Emit('\n');

    private UnicodeString Escape(UnicodeString cs)
    {
        Func<UnicodeString, UnicodeString> escaper = _canonical ? CanonicalEscape : SimpleEscape;
        if (_characterMap is not null)
        {
            var output = new UnicodeBuilder();
            var s = _characterMap.Map(cs, true);
            long prev = 0;
            while (true)
            {
                var start = s.IndexOf(0, prev);
                if (start >= 0)
                {
                    output.Append(escaper(s.Substring(prev, start)));
                    var end = s.IndexOf(0, start + 1);
                    output.Append(s.Substring(start + 1, end));
                    prev = end + 1;
                }
                else
                {
                    output.Append(escaper(s.Substring(prev)));
                    return output.ToUnicodeString();
                }
            }
        }
        return escaper(cs);
    }

    private UnicodeString SimpleEscape(UnicodeString cs)
    {
        if (_normalize)
        {
            cs = StringView.Of(JavaNormalizer.Normalize(cs.ToString(), _normalizationForm));
        }
        return JsonReceiver.Escape(cs, _escapeOptions);
    }

    private UnicodeString CanonicalEscape(UnicodeString cs)
    {
        if (_normalize)
        {
            cs = StringView.Of(JavaNormalizer.Normalize(cs.ToString(), _normalizationForm));
        }
        return JsonReceiver.Escape(cs, _canonicalEscapeOptions);
    }

    private void Emit(string s)
    {
        try
        {
            _writer.Write(s);
        }
        catch (IOException e)
        {
            throw new XPathException(e);
        }
    }

    private void Emit(UnicodeString s)
    {
        try
        {
            _writer.Write(s);
        }
        catch (IOException e)
        {
            throw new XPathException(e);
        }
    }

    private void Emit(char c)
    {
        try
        {
            _writer.WriteCodePoint(c);
        }
        catch (IOException e)
        {
            throw new XPathException(e);
        }
    }

    /// <summary>Ends the output: <c>null</c> if nothing was written, then closes or flushes the writer.</summary>
    public void Close()
    {
        if (_first && !_isJsonLines)
        {
            Emit("null");
        }
        try
        {
            if (_mustClose)
            {
                _writer.Close();
            }
            else
            {
                _writer.Flush();
            }
        }
        catch (IOException e)
        {
            throw new XPathException(e);
        }
    }
}
