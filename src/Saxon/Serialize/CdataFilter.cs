// Ported from net/sf/saxon/serialize/CDATAFilter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Serialize.CharCode;
using Sagain.Str;
using Sagain.Type;

namespace Sagain.Serialize;

/// <summary>
/// A filter that writes the text of the cdata-section-elements as CDATA sections (with any
/// character the encoding can't hold, or <c>]]&gt;</c>, outside them).
/// </summary>
internal class CdataFilter(IReceiver next) : ProxyReceiver(next)
{
    /// <summary>The start of a CDATA section.</summary>
    public static readonly UnicodeString CdataOpen = Latin1.Of("<![CDATA[");

    /// <summary>The end of a CDATA section.</summary>
    public static readonly UnicodeString CdataClose = Latin1.Of("]]>");

    /// <summary>The end of a CDATA section and the start of another.</summary>
    public static readonly UnicodeString CdataCloseAndReopen = Latin1.Of("]]><![CDATA[");

    private UnicodeBuilder _buffer = new();
    private readonly Stack<INodeName> _stack = new();
    private HashSet<INodeName> _nameList = [];
    private ICharacterSet _characterSet = Utf8CharacterSet.Instance;
    private bool _conditional;

    /// <summary>Sets the serialization parameters: the cdata-section-elements, the encoding, and saxon:conditional-cdata.</summary>
    /// <param name="details">The parameters.</param>
    /// <exception cref="Trans.XPathException">The encoding isn't known.</exception>
    public void SetOutputProperties(OutputProperties details)
    {
        if (details is null)
        {
            throw new ArgumentNullException(nameof(details));
        }
        GetCdataElements(details);
        _characterSet = Configuration.CharacterSetFactory.GetCharacterSet(details);
        _conditional = details.GetProperty(SaxonOutputKeys.ConditionalCdata) == "yes";
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        Flush();
        _stack.Push(elemName);
        NextReceiver.StartElement(elemName, type, attributes, namespaces, location, properties);
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
        Flush();
        _stack.Pop();
        NextReceiver.EndElement();
    }

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        Flush();
        NextReceiver.ProcessingInstruction(name, data, location, properties);
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if (!ReceiverOption.Contains(properties, ReceiverOption.DisableEscaping))
        {
            _buffer.Append((chars ?? throw new ArgumentNullException(nameof(chars))).ToString());
        }
        else
        {
            Flush();
            NextReceiver.Characters(chars, location, properties);
        }
    }

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
        Flush();
        NextReceiver.Comment(content, location, properties);
    }

    private void Flush()
    {
        var end = (int)_buffer.Length;
        if (end == 0)
        {
            return;
        }
        // text that isn't in an element isn't written as CDATA
        var cdata = _stack.Count != 0 && IsCdata(_stack.Peek());
        var content = _buffer.ToUnicodeString();
        if (cdata && _conditional && content.IndexOf('<') < 0 && content.IndexOf('&') < 0)
        {
            cdata = false;
        }
        if (cdata)
        {
            if (NextReceiver is UnicodeNormalizer normalizer)
            {
                var normal = normalizer.Normalize(content, true);
                _buffer = new UnicodeBuilder();
                _buffer.Accept(normal);
                end = (int)_buffer.Length;
            }
            var bufferContent = _buffer.ToUnicodeString();
            var start = 0;
            var k = 0;
            while (k < end)
            {
                var next = bufferContent.CodePointAt(k);
                if (next != 0 && _characterSet.InCharset(next))
                {
                    k++;
                }
                else
                {
                    FlushCdata(bufferContent.Substring(start, k));
                    while (true)
                    {
                        NextReceiver.Characters(bufferContent.Substring(k, k + 1), Loc.None, ReceiverOption.DisableCharacterMaps);
                        k++;
                        if (k >= end)
                        {
                            break;
                        }
                        next = bufferContent.CodePointAt(k);
                        if (_characterSet.InCharset(next))
                        {
                            break;
                        }
                    }
                    start = k;
                }
            }
            FlushCdata(bufferContent.Substring(start, end));
        }
        else
        {
            NextReceiver.Characters(content, Loc.None, ReceiverOption.None);
        }
        _buffer.Clear();
    }

    private void FlushCdata(UnicodeString data)
    {
        data = data.Tidy();
        if (data.IsEmpty)
        {
            return;
        }
        var len = data.Length;
        const int chprop = ReceiverOption.DisableEscaping | ReceiverOption.DisableCharacterMaps;
        var loc = Loc.None;
        NextReceiver.Characters(CdataOpen, loc, chprop);
        long i = 0;
        long doneto = 0;
        while (i < len - 2)
        {
            if (data.CodePointAt(i) == ']' && data.CodePointAt(i + 1) == ']' && data.CodePointAt(i + 2) == '>')
            {
                NextReceiver.Characters(data.Substring(doneto, i + 2), loc, chprop);
                NextReceiver.Characters(CdataCloseAndReopen, loc, chprop);
                doneto = i + 2;
            }
            else if (data.CodePointAt(i) == 0)
            {
                NextReceiver.Characters(data.Substring(doneto, i), loc, chprop);
                doneto = i + 1;
            }
            i++;
        }
        NextReceiver.Characters(data.Substring(doneto, len), loc, chprop);
        NextReceiver.Characters(CdataClose, loc, chprop);
    }

    /// <summary>Whether an element's text is written as CDATA.</summary>
    /// <param name="elementName">The element's name.</param>
    protected virtual bool IsCdata(INodeName elementName) => _nameList.Contains(elementName);

    private void GetCdataElements(OutputProperties details)
    {
        var isHtml = details.GetProperty(OutputKeys.Method) == "html";
        var isHtml5 = isHtml && details.GetProperty(OutputKeys.Version) == "5.0";
        var isHtml4 = isHtml && !isHtml5;
        var cdata = details.GetProperty(OutputKeys.CdataSectionElements);
        if (cdata is null)
        {
            _nameList = [];
            return;
        }
        _nameList = new HashSet<INodeName>();
        foreach (var expandedName in cdata.Split([' ', '\t', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries))
        {
            var sq = StructuredQName.FromClarkName(expandedName);
            var uri = sq.NamespaceUri;
            if (!isHtml || (isHtml4 && !uri.Equals(NamespaceUri.Null))
                || (isHtml5 && !uri.Equals(NamespaceUri.Null) && !uri.Equals(NamespaceUri.Xhtml)))
            {
                _nameList.Add(new FingerprintedQName("", uri, sq.LocalPart));
            }
        }
    }
}
