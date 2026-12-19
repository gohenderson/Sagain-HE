// Ported from net/sf/saxon/serialize/HTMLIndenter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;

namespace Sagain.Serialize;

/// <summary>Indents HTML and XHTML output, leaving inline and preformatted elements alone.</summary>
/// <remarks>The Java's unused fields (<c>indentChars</c> and the method name) aren't ported.</remarks>
internal class HtmlIndenter : ProxyReceiver
{
    private static readonly HashSet<string> InlineTable =
    [
        "a", "abbr", "acronym", "applet", "area",
        "audio", "b", "basefont", "bdi", "bdo", "big", "br", "button", "canvas", "cite", "code", "data",
        "datalist", "del", "dfn", "em", "embed", "font", "i", "iframe", "img", "input", "ins",
        "kbd", "label", /*"link" -- excluded, see bug 3877,*/ "map",
        "mark", "math", "meter", "noscript", "object", "output", "picture",
        "progress", "q", "ruby", "s", "samp", "script", "select", "small", "span",
        "strike", "strong", "sub", "sup", "svg", "template", "textarea",
        "time", "tt", "u", "var", "video", "wbr",
    ];

    private static readonly HashSet<string> FormattedTable = ["pre", "script", "style", "textarea", "title", "xmp"];

    private const int IsInline = 1;
    private const int IsFormatted = 2;
    private const int IsSuppressed = 4;

    private int _level;
    private bool _sameLine;
    private bool _inFormattedTag;
    private bool _afterInline;
    private bool _afterEndElement;
    private int[] _propertyStack = new int[20];
    private HashSet<string>? _suppressed;

    /// <summary>An indenter in front of the receiver.</summary>
    /// <param name="nextReceiver">The rest of the pipeline.</param>
    /// <param name="method">The output method (html, xhtml or xhtml5), which the Java doesn't use either.</param>
    public HtmlIndenter(IReceiver nextReceiver, string method)
        : base(nextReceiver)
    {
        _ = method;
    }

    /// <summary>Reads suppress-indentation from the serialization parameters.</summary>
    /// <param name="props">The parameters.</param>
    public void SetOutputProperties(OutputProperties props)
    {
        var s = (props ?? throw new ArgumentNullException(nameof(props))).GetProperty(SaxonOutputKeys.SuppressIndentation);
        if (s is not null)
        {
            _suppressed = [];
            foreach (var eqName in s.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
            {
                _suppressed.Add(FingerprintedQName.FromEQName(eqName).LocalPart.ToLowerInvariant());
            }
        }
    }

    /// <summary>How an element is treated: inline, preformatted and suppressed, as flags.</summary>
    /// <param name="name">The element's name.</param>
    public int ClassifyTag(INodeName name)
    {
        var local = (name ?? throw new ArgumentNullException(nameof(name))).LocalPart.ToLowerInvariant();
        var r = 0;
        if (InlineTable.Contains(local))
        {
            r |= IsInline;
        }
        if (FormattedTable.Contains(local))
        {
            r |= IsFormatted;
        }
        if (_suppressed is not null && _suppressed.Contains(local))
        {
            r |= IsSuppressed;
        }
        return r;
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        var withinSuppressed = _level == 0 ? 0 : (_propertyStack[_level - 1] & IsSuppressed);
        var tagProps = ClassifyTag(elemName) | withinSuppressed;
        if (_level >= _propertyStack.Length)
        {
            Array.Resize(ref _propertyStack, _level * 2);
        }
        _propertyStack[_level] = tagProps;
        var inlineTag = (tagProps & IsInline) != 0;
        if (!inlineTag && !_inFormattedTag && !_afterInline && withinSuppressed == 0 && _level != 0)
        {
            Indent();
        }
        NextReceiver.StartElement(elemName, type, attributes, namespaces, location, properties);
        _inFormattedTag = _inFormattedTag || ((tagProps & IsFormatted) != 0);
        _level++;
        _sameLine = true;
        _afterInline = false;
        _afterEndElement = false;
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
        _level--;
        var thisInline = (_propertyStack[_level] & IsInline) != 0;
        var thisFormatted = (_propertyStack[_level] & IsFormatted) != 0;
        var thisSuppressed = (_propertyStack[_level] & IsSuppressed) != 0;
        if (_afterEndElement && !thisInline && !thisSuppressed && !_afterInline && !_sameLine && !_inFormattedTag)
        {
            Indent();
            _afterInline = false;
        }
        else
        {
            _afterInline = thisInline;
        }
        NextReceiver.EndElement();
        _inFormattedTag = _inFormattedTag && !thisFormatted;
        _sameLine = false;
        _afterEndElement = true;
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if (chars is null)
        {
            throw new ArgumentNullException(nameof(chars));
        }
        var withinSuppressed = _level == 0 ? 0 : (_propertyStack[_level - 1] & IsSuppressed);
        if (_inFormattedTag ||
            withinSuppressed > 0 ||
            ReceiverOption.Contains(properties, ReceiverOption.UseNullMarkers) ||
            ReceiverOption.Contains(properties, ReceiverOption.DisableEscaping))
        {
            NextReceiver.Characters(chars, location, properties);
        }
        else
        {
            var t = chars.Tidy();
            long lastNl = 0;
            long i = 0;
            foreach (var ch in t.CodePoints())
            {
                if (ch == '\n' || (i - lastNl > LineLength && ch == ' '))
                {
                    _sameLine = false;
                    NextReceiver.Characters(t.Substring(lastNl, i), location, properties);
                    Indent();
                    lastNl = i + 1;
                    while (lastNl < t.Length && t.CodePointAt(lastNl) == ' ')
                    {
                        lastNl++;
                    }
                }
                i++;
            }
            if (lastNl < t.Length)
            {
                NextReceiver.Characters(t.Substring(lastNl, t.Length), location, properties);
            }
        }
        _afterInline = false;
        _afterEndElement = false;
    }

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        if (_afterEndElement && _level != 0 && (_propertyStack[_level - 1] & IsInline) == 0)
        {
            Indent();
        }
        NextReceiver.ProcessingInstruction(name, data, location, properties);
        _afterEndElement = false;
    }

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
        if (_afterEndElement && _level != 0 && (_propertyStack[_level - 1] & IsInline) == 0)
        {
            Indent();
        }
        NextReceiver.Comment(content, location, properties);
        _afterEndElement = false;
    }

    /// <summary>The length of line after which a space in text starts a new line: 80.</summary>
    protected virtual int LineLength => 80;

    private void Indent()
    {
        var spaces = _level * Indentation;
        NextReceiver.Characters(IndentWhitespace.Of(1, spaces), Loc.None, ReceiverOption.None);
        _sameLine = false;
    }

    /// <summary>The number of spaces for each level: 3.</summary>
    protected virtual int Indentation => 3;
}
