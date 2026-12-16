// Ported from net/sf/saxon/serialize/JSONSerializer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Linq;
using System.Text;
using Saxon.Event;
using Saxon.Lib;
using Saxon.Ma.Arrays;
using Saxon.Ma.Map;
using Saxon.Om;
using Saxon.Str;
using Saxon.Trans;
using Saxon.Value;

namespace Saxon.Serialize;

/// <summary>
/// The json output method: turns the items into calls on a <see cref="JsonEmitter"/>.
/// </summary>
/// <remarks>
/// The error for an item JSON can't hold (SERE0021) names its class as the Java does, as
/// <c>class net.sf.saxon.functions.Abs</c>, from the port's namespace and class name; where the
/// port renamed a class, the name is the port's.
/// </remarks>
internal class JsonSerializer : SequenceWriter
{
    private bool _allowDuplicateKeys;
    private string _nodeOutputMethod = "xml";
    private int _level;
    private int _topLevelCount;
    private int _maxLineLength = 80;
    private readonly JsonEmitter _emitter;
    private bool _isIndenting;
    private bool _isJsonLines;
    private IComparer<AtomicValue>? _propertySorter;
    private bool _unfailing;

    /// <summary>A serializer that writes through the emitter.</summary>
    /// <param name="pipe">The pipeline.</param>
    /// <param name="emitter">The emitter.</param>
    /// <param name="outputProperties">The serialization parameters.</param>
    public JsonSerializer(PipelineConfiguration pipe, JsonEmitter emitter, OutputProperties outputProperties)
        : base(pipe)
    {
        OutputProperties = outputProperties ?? throw new ArgumentNullException(nameof(outputProperties));
        SetOutputProperties(outputProperties);
        _emitter = emitter;
    }

    /// <summary>The serialization parameters.</summary>
    public OutputProperties OutputProperties { get; private set; }

    /// <summary>Sets the serialization parameters.</summary>
    /// <param name="details">The parameters.</param>
    public void SetOutputProperties(OutputProperties details)
    {
        OutputProperties = details ?? throw new ArgumentNullException(nameof(details));
        if (details.GetProperty(SaxonOutputKeys.AllowDuplicateNames) == "yes")
        {
            _allowDuplicateKeys = true;
        }
        if (details.GetProperty(OutputKeys.Indent) == "yes")
        {
            _isIndenting = true;
        }
        if (details.GetProperty(SaxonOutputKeys.JsonLines) == "yes")
        {
            _isJsonLines = true;
        }
        if (details.GetProperty(SaxonOutputKeys.Unfailing) == "yes")
        {
            _unfailing = true;
            _allowDuplicateKeys = true;
        }
        var jnom = details.GetProperty(SaxonOutputKeys.JsonNodeOutputMethod);
        if (jnom is not null)
        {
            _nodeOutputMethod = jnom;
        }
        var max = details.GetProperty(SaxonOutputKeys.LineLength);
        if (max is not null && int.TryParse(max, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n))
        {
            _maxLineLength = n;
        }
    }

    /// <summary>Sorts the keys of maps with the comparer.</summary>
    /// <param name="sorter">The comparer.</param>
    public void SetPropertySorter(IComparer<AtomicValue> sorter) => _propertySorter = sorter;

    /// <summary>Sorts the keys of maps by their string values, in code-unit order, as canonical JSON does.</summary>
    public void SetCanonicalPropertySorter() =>
        SetPropertySorter(Comparer<AtomicValue>.Create((a, b) => string.CompareOrdinal(a.StringValue, b.StringValue)));

    /// <summary>Normalizes strings to the given form.</summary>
    /// <param name="form">The form.</param>
    public void SetNormalizationForm(NormalizationForm form) => _emitter.SetNormalizationForm(form);

    /// <summary>Maps characters in strings with the character map.</summary>
    /// <param name="map">The map.</param>
    public void SetCharacterMap(CharacterMap map) => _emitter.SetCharacterMap(map);

    /// <inheritdoc/>
    public override void Write(IItem item)
    {
        if (_level == 0 && ++_topLevelCount >= 2)
        {
            if (_isJsonLines)
            {
                _emitter.NewLine();
            }
            else
            {
                throw new XPathException("JSON output method cannot handle sequences of two or more items", "SERE0023");
            }
        }
        switch (item)
        {
            case AtomicValue atomic:
                _emitter.WriteAtomicValue(atomic);
                break;
            case MapItem map:
                {
                    var keys = _allowDuplicateKeys ? null : new HashSet<UnicodeString>();
                    var oneLiner = !_isIndenting || IsOneLinerMap(map);
                    _emitter.StartMap(oneLiner);
                    var keyList = new List<AtomicValue>();
                    foreach (var pair in map.KeyValuePairs())
                    {
                        keyList.Add(pair.Key);
                    }
                    if (_propertySorter is not null)
                    {
                        // a stable sort, as Java's List.sort is
                        keyList = keyList.OrderBy(k => k, _propertySorter).ToList();
                    }
                    foreach (var key in keyList)
                    {
                        var stringKey = key.UnicodeStringValue;
                        _emitter.WriteKey(stringKey);
                        if (keys is not null && !keys.Add(stringKey))
                        {
                            throw new XPathException("Key value \"" + stringKey + "\" occurs more than once in JSON map", "SERE0022");
                        }
                        WriteSequence(map.Get(key)!.Materialize());
                    }
                    _emitter.EndMap();
                    break;
                }
            case ArrayItem array:
                {
                    var oneLiner = !_isIndenting || IsOneLinerArray(array);
                    _emitter.StartArray(oneLiner);
                    foreach (var member in array.Members())
                    {
                        WriteSequence(member.Materialize());
                    }
                    _emitter.EndArray();
                    break;
                }
            case INodeInfo node:
                _emitter.WriteAtomicValue(new StringValue(SerializeNode(node)));
                break;
            default:
                if (_unfailing)
                {
                    _emitter.WriteAtomicValue(new StringValue(item.UnicodeStringValue));
                }
                else
                {
                    throw new XPathException("JSON output method cannot handle an item of type " + JavaClassName(item.GetType()), "SERE0021");
                }
                break;
        }
    }

    // The Java's Class.toString(), from the port's namespace and class name.
    private static string JavaClassName(System.Type type)
    {
        var ns = type.Namespace ?? "";
        var java = ns == "Saxon" ? "net.sf.saxon"
            : ns.StartsWith("Saxon.", StringComparison.Ordinal) || ns.StartsWith("Sagain.", StringComparison.Ordinal)
                ? "net.sf.saxon." + ns.Substring(ns.IndexOf('.') + 1).ToLowerInvariant()
                : ns;
        return "class " + java + "." + type.Name;
    }

    private bool IsOneLinerArray(ArrayItem array)
    {
        var totalSize = 0;
        if (array.ArrayLength < 2)
        {
            return true;
        }
        foreach (var member in array.Members())
        {
            if (member is not AtomicValue atomic)
            {
                return false;
            }
            totalSize += (int)atomic.UnicodeStringValue.EstimatedLength + 1;
            if (totalSize > _maxLineLength)
            {
                return false;
            }
        }
        return true;
    }

    private bool IsOneLinerMap(MapItem map)
    {
        long totalSize = 0;
        if (map.Size < 2)
        {
            return true;
        }
        foreach (var entry in map.KeyValuePairs())
        {
            if (entry.Value is AtomicValue atomic)
            {
                totalSize += (int)entry.Key.UnicodeStringValue.EstimatedLength + atomic.UnicodeStringValue.EstimatedLength + 4;
            }
            else if (entry.Value.Length == 0)
            {
                totalSize += (int)entry.Key.UnicodeStringValue.EstimatedLength + 6; // ": null"
            }
            else
            {
                return false;
            }
            if (totalSize > _maxLineLength)
            {
                return false;
            }
        }
        return true;
    }

    // The node serialized with json-node-output-method (the Java's QueryResult.serialize).
    private string SerializeNode(INodeInfo node)
    {
        var props = new OutputProperties();
        props.SetProperty(OutputKeys.Method, _nodeOutputMethod);
        props.SetProperty(OutputKeys.Indent, "no");
        props.SetProperty(OutputKeys.OmitXmlDeclaration, "yes");
        var sw = new UnicodeBuilder();
        Query.QueryResult.Serialize(node, sw, new SerializationProperties(props));
        return JavaTrim(sw.ToString());
    }

    // Java's String.trim(): takes away characters up to U+0020 at both ends.
    internal static string JavaTrim(string s)
    {
        var start = 0;
        var end = s.Length;
        while (start < end && s[start] <= ' ')
        {
            start++;
        }
        while (end > start && s[end - 1] <= ' ')
        {
            end--;
        }
        return s.Substring(start, end - start);
    }

    private void WriteSequence(IGroundedValue seq)
    {
        var len = seq.Length;
        if (len == 0)
        {
            _emitter.WriteAtomicValue(null);
        }
        else if (len == 1)
        {
            _level++;
            Write(seq.Head()!);
            _level--;
        }
        else
        {
            throw new XPathException("JSON serialization: cannot handle a sequence of length "
                + len + " " + Err.DepictSequence(seq), "SERE0023");
        }
    }

    /// <inheritdoc/>
    public override void Close()
    {
        if (_topLevelCount == 0 && !_isJsonLines)
        {
            _emitter.WriteAtomicValue(null);
        }
        _emitter.Close();
        base.Close();
    }
}
