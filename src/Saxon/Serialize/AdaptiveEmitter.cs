// Ported from net/sf/saxon/serialize/AdaptiveEmitter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Event;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Ma.Arrays;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Regex;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Serialize;

/// <summary>
/// The adaptive output method: writes each item in a form that shows what it is, such as
/// <c>xs:date("2024-01-01")</c>, <c>map{"a":1}</c> or <c>fn:abs#1</c>.
/// </summary>
/// <remarks>
/// The indentation for <c>indent=yes</c> is this emitter's own; the Java keeps it in a static
/// string that grows by 16 spaces on every call (SAXON-BUGS.md 61). The Java's
/// <c>setNormalizationForm</c>, which does nothing (normalization-form has no effect on the
/// adaptive method), isn't ported.
/// </remarks>
internal class AdaptiveEmitter : SequenceWriter
{
    private readonly IUnicodeWriter _writer;
    private CharacterMap? _characterMap;
    private string _itemSeparator = "\n";
    private bool _started;
    private bool _mustClose = true;
    private readonly int _hostLanguageVersion;
    private bool _indenting;
    private int _indentLevel;
    private bool _afterColon;

    private static readonly ARegularExpression MatchDoubleQuotationMark = ARegularExpression.Compile("\"", "");
    private static readonly UnicodeString TwoDoubleQuotationMarks = StringView.Of("\"\"");
    private static readonly UnicodeString OneDoubleQuotationMark = new UnicodeChar('"');
    private static readonly UnicodeString TrueCall = StringView.Of("true()");
    private static readonly UnicodeString FalseCall = StringView.Of("false()");

    /// <summary>An emitter that writes to the writer.</summary>
    /// <param name="pipe">The pipeline, which gives the host language's version.</param>
    /// <param name="writer">Where the output goes.</param>
    public AdaptiveEmitter(PipelineConfiguration pipe, IUnicodeWriter writer)
        : base(pipe)
    {
        _writer = writer;
        _hostLanguageVersion = (pipe ?? throw new ArgumentNullException(nameof(pipe))).HostLanguageVersion;
        OutputProperties = new OutputProperties();
    }

    /// <summary>The serialization parameters.</summary>
    public OutputProperties OutputProperties { get; private set; }

    /// <summary>Sets the serialization parameters.</summary>
    /// <param name="props">The parameters.</param>
    public void SetOutputProperties(OutputProperties props)
    {
        OutputProperties = props ?? throw new ArgumentNullException(nameof(props));
        var sep = props.GetProperty(SaxonOutputKeys.ItemSeparator);
        if (sep is not null && sep != "#absent")
        {
            _itemSeparator = sep;
        }
        _indenting = props.GetProperty(OutputKeys.Indent) == "yes";
    }

    /// <summary>Whether <see cref="Close"/> closes the writer (otherwise it flushes it).</summary>
    /// <param name="mustClose">True to close it.</param>
    public void SetMustClose(bool mustClose) => _mustClose = mustClose;

    /// <summary>Maps characters in strings with the character map.</summary>
    /// <param name="map">The map.</param>
    public void SetCharacterMap(CharacterMap map) => _characterMap = map;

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

    /// <inheritdoc/>
    public override void Write(IItem item)
    {
        if (_started)
        {
            Emit(_itemSeparator);
        }
        else
        {
            _started = true;
        }
        SerializeItem(item);
    }

    private void SerializeItem(IItem item)
    {
        // Serializing recurses once for each level of nested arrays and maps
        StackGuard.Check(StackGuard.ValueTooDeep);
        switch (SaxonType.UnlabelItem(item))
        {
            case AtomicValue atomic:
                Emit(SerializeAtomicValue(atomic));
                break;
            case INodeInfo node:
                SerializeNode(node);
                break;
            case MapItem map:
                SerializeMap(map);
                break;
            case ArrayItem array:
                SerializeArray(array);
                break;
            case IFunctionItem fn:
                SerializeFunction(fn);
                break;
        }
    }

    private UnicodeString SerializeAtomicValue(AtomicValue value)
    {
        switch (value.PrimitiveType.Fingerprint)
        {
            case StandardNames.XsString:
            case StandardNames.XsAnyUri:
            case StandardNames.XsUntypedAtomic:
                {
                    var s = value.UnicodeStringValue;
                    s = MatchDoubleQuotationMark.Replace(s, TwoDoubleQuotationMarks);
                    if (_characterMap is not null)
                    {
                        s = _characterMap.Map(s, false);
                    }
                    return OneDoubleQuotationMark.Concat(s).Concat(OneDoubleQuotationMark);
                }
            case StandardNames.XsBoolean:
                return value.EffectiveBooleanValue() ? TrueCall : FalseCall;
            case StandardNames.XsDecimal:
            case StandardNames.XsInteger:
                return value.UnicodeStringValue;
            case StandardNames.XsDouble:
                return FormatNumber.FormatExponential((DoubleValue)value);
            case StandardNames.XsFloat:
            case StandardNames.XsDuration:
            case StandardNames.XsDateTime:
            case StandardNames.XsDate:
            case StandardNames.XsTime:
            case StandardNames.XsGYearMonth:
            case StandardNames.XsGMonth:
            case StandardNames.XsGMonthDay:
            case StandardNames.XsGYear:
            case StandardNames.XsGDay:
            case StandardNames.XsHexBinary:
            case StandardNames.XsBase64Binary:
                return StringView.Of(value.PrimitiveType.DisplayName + "(\"")
                    .Concat(value.UnicodeStringValue)
                    .Concat(StringView.Of("\")"));
            case StandardNames.XsDayTimeDuration:
            case StandardNames.XsYearMonthDuration:
                return StringView.Of("xs:duration(\"")
                    .Concat(value.UnicodeStringValue)
                    .Concat(StringView.Of("\")"));
            case StandardNames.XsQName:
            case StandardNames.XsNotation:
                {
                    var sq = ((QualifiedNameValue)value).StructuredQName;
                    return _hostLanguageVersion >= 40
                        ? StringView.Of("#" + (sq.HasUri(NamespaceUri.Null) ? sq.LocalPart : sq.EQName))
                        : StringView.Of(sq.EQName);
                }
            default:
                return StringView.Of("***");
        }
    }

    private void SerializeFunction(IFunctionItem fn)
    {
        var fname = fn.FunctionName;
        if (fname is null || fname.HasUri(NamespaceUri.Anonymous))
        {
            Emit("(anonymous-function)");
        }
        else if (fname.HasUri(NamespaceUri.Fn))
        {
            Emit("fn:" + fname.LocalPart);
        }
        else if (fname.HasUri(NamespaceUri.Math))
        {
            Emit("math:" + fname.LocalPart);
        }
        else if (fname.HasUri(NamespaceUri.MapFunctions))
        {
            Emit("map:" + fname.LocalPart);
        }
        else if (fname.HasUri(NamespaceUri.ArrayFunctions))
        {
            Emit("array:" + fname.LocalPart);
        }
        else if (fname.HasUri(NamespaceUri.Schema))
        {
            Emit("xs:" + fname.LocalPart);
        }
        else
        {
            Emit(fname.EQName);
        }
        Emit("#" + fn.Arity.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    private void SerializeNode(INodeInfo node)
    {
        switch (node.NodeKind)
        {
            case SaxonType.Attribute:
                Emit(node.DisplayName);
                Emit("=\"");
                Emit(EscapeAttributeValue(node.StringValue));
                Emit("\"");
                break;
            case SaxonType.Namespace:
                Emit(node.LocalPart.Length == 0 ? "xmlns" : "xmlns:" + node.LocalPart);
                Emit("=\"");
                Emit(EscapeAttributeValue(node.StringValue));
                Emit("\"");
                break;
            default:
                {
                    var props = new OutputProperties(OutputProperties);
                    props.SetProperty(OutputKeys.Method, "xml");
                    if (props.GetProperty(OutputKeys.OmitXmlDeclaration) is null)
                    {
                        props.SetProperty(OutputKeys.OmitXmlDeclaration, "no");
                    }
                    props.SetProperty(SaxonOutputKeys.Unfailing, "yes");
                    CharacterMapIndex? cmi = null;
                    if (_characterMap is not null)
                    {
                        // If several character maps have been combined, this name will have been generated.
                        // If only a single map was provided in the first place, this will be the name of that map.
                        props.SetProperty(SaxonOutputKeys.UseCharacterMaps, _characterMap.Name.ClarkName);
                        cmi = new CharacterMapIndex();
                        cmi.PutCharacterMap(_characterMap.Name, _characterMap);
                    }
                    var sw = new UnicodeBuilder();
                    Query.QueryResult.Serialize(node, sw, new SerializationProperties(props, cmi));
                    Emit(sw.ToUnicodeString());
                    break;
                }
        }
    }

    private static string EscapeAttributeValue(string value)
    {
        var sb = new StringBuilder(value.Length * 2);
        foreach (var c in value)
        {
            switch (c)
            {
                case '\r':
                    sb.Append("&#xD;");
                    break;
                case '\t':
                    sb.Append("&#x9;");
                    break;
                case '\n':
                    sb.Append("&#xA;");
                    break;
                case '&':
                    sb.Append("&amp;");
                    break;
                case '<':
                    sb.Append("&lt;");
                    break;
                case '>':
                    sb.Append("&gt;");
                    break;
                case '"':
                    sb.Append("&quot;");
                    break;
                default:
                    sb.Append(c);
                    break;
            }
        }
        return sb.ToString();
    }

    private void Indent(int level)
    {
        // As the Java's indentString.substring(0, level*2), with indentString a newline then
        // spaces: nothing at level 0, else a newline and 2*level-1 spaces.
        if (_indenting && level > 0)
        {
            Emit("\n" + new string(' ', (level * 2) - 1));
        }
    }

    private void SerializeArray(ArrayItem array)
    {
        if (_afterColon)
        {
            _indentLevel++;
        }
        else
        {
            Indent(_indentLevel++);
            _afterColon = false;
        }
        Emit("[");
        var first = true;
        foreach (var seq in array.Members())
        {
            if (first)
            {
                first = false;
            }
            else
            {
                Emit(",");
                Indent(_indentLevel);
            }
            OutputInternalSequence(seq);
        }
        Indent(--_indentLevel);
        Emit("]");
    }

    private void SerializeMap(MapItem map)
    {
        if (_afterColon)
        {
            _indentLevel++;
        }
        else
        {
            Indent(_indentLevel++);
            _afterColon = false;
        }
        Emit(_hostLanguageVersion >= 40 ? "{" : "map{");
        var first = true;
        foreach (var pair in map.KeyValuePairs())
        {
            if (first)
            {
                first = false;
            }
            else
            {
                Emit(",");
                Indent(_indentLevel);
            }
            SerializeItem(pair.Key);
            Emit(":");
            _afterColon = true;
            OutputInternalSequence(pair.Value);
            _afterColon = false;
        }
        Indent(--_indentLevel);
        Emit("}");
    }

    private void OutputInternalSequence(ISequence value)
    {
        var first = true;
        var iter = value.Iterate();
        var omitParens = value is IGroundedValue g && g.Length == 1;
        if (!omitParens)
        {
            Emit("(");
        }
        IItem? it;
        while ((it = iter.Next()) is not null)
        {
            if (!first)
            {
                Emit(",");
            }
            first = false;
            SerializeItem(it);
        }
        if (!omitParens)
        {
            Emit(")");
        }
    }

    /// <inheritdoc/>
    public override void Close()
    {
        base.Close();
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
