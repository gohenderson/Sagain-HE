// Ported from net/sf/saxon/serialize/XHTML5Emitter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Serialize;

/// <summary>The emitter of the xhtml output method for HTML 5.</summary>
internal class Xhtml5Emitter : XmlEmitter
{
    private static readonly HashSet<string> Html5Elements =
    [
        "a", "abbr", "address", "area", "article", "aside", "audio",
        "b", "base", "bdi", "bdo", "blockquote", "body", "br", "button",
        "canvas", "caption", "cite", "code", "col", "colgroup",
        "datalist", "dd", "del", "details", "dfn", "dialog", "div", "dl", "dt",
        "em", "embed",
        "fieldset", "figcaption", "figure", "footer", "form",
        "h1", "h2", "h3", "h4", "h5", "h6", "head", "header", "hgroup", "hr", "html",
        "i", "iframe", "img", "input", "ins",
        "kbd", "keygen",
        "label", "legend", "li", "link",
        "map", "mark", "menu", "meta", "meter",
        "nav", "noscript",
        "object", "ol", "optgroup", "option", "output",
        "p", "param", "pre", "progress",
        "q",
        "rp", "rt", "ruby",
        "s", "samp", "script", "section", "select", "small", "source", "span", "strong", "style", "sub", "summary", "sup",
        "table", "tbody", "td", "textarea", "tfoot", "th", "thead", "time", "title", "tr", "track",
        "u", "ul",
        "var", "video",
        "wbr",
    ];

    private static readonly HashSet<string> EmptyTags5 =
    [
        "area", "base", "br", "col", "embed", "hr", "img", "input", "keygen", "link", "meta", "param",
        "source", "track", "wbr",
    ];

    private static bool IsRecognizedHtmlElement(INodeName name) =>
        name.HasUri(NamespaceUri.Xhtml) ||
        (name.HasUri(NamespaceUri.Null) && Html5Elements.Contains(name.LocalPart.ToLowerInvariant()));

    /// <inheritdoc/>
    protected override void WriteDocType(INodeName? name, string displayName, string? systemId, string? publicId)
    {
        if (systemId is null && name is not null &&
            IsRecognizedHtmlElement(name) && string.Equals(name.LocalPart, "html", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                Writer!.WriteAscii("<!DOCTYPE "u8);
                Writer.Write(displayName);
                Writer.WriteCodePoint('>');
            }
            catch (IOException e)
            {
                throw new XPathException(e);
            }
        }
        else if (systemId is not null)
        {
            base.WriteDocType(name, displayName, systemId, publicId);
        }
    }

    /// <inheritdoc/>
    protected override bool WriteDocTypeWithNullSystemId() => true;

    /// <inheritdoc/>
    protected override void WriteEmptyElementTagCloser(string displayName, INodeName? nameCode)
    {
        if (nameCode is not null && IsRecognizedHtmlElement(nameCode) && EmptyTags5.Contains(nameCode.LocalPart))
        {
            Writer!.WriteAscii(StringConstants.EmptyTagEnd);
        }
        else
        {
            Writer!.WriteAscii(StringConstants.EmptyTagMiddle);
            Writer.Write(displayName);
            Writer.WriteCodePoint('>');
        }
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if (Started || !Whitespace.IsAllWhite(chars))
        {
            base.Characters(chars, location, properties);
        }
    }
}
