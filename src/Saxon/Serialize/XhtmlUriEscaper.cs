// Ported from net/sf/saxon/serialize/XHTMLURIEscaper.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Api;
using Sagain.Event;
using Sagain.JavaText;
using Sagain.Om;
using Sagain.Type;

namespace Sagain.Serialize;

/// <summary>
/// A filter for the xhtml output method that %HH-escapes the non-ASCII characters of URI
/// attributes (escape-uri-attributes).
/// </summary>
/// <remarks>
/// It picks the attributes with <see cref="IsXhtmlUrlAttribute"/>: no-namespace attributes of
/// XHTML-namespace elements, case-sensitively. The Java has that test but calls the html
/// method's instead (SAXON-BUGS #63).
/// </remarks>
internal class XhtmlUriEscaper(IReceiver next) : HtmlUriEscaper(next)
{
    private static readonly HashSet<string> UrlTable = new(StringComparer.Ordinal);
    private static readonly HashSet<string> AttTable = new(StringComparer.Ordinal);

    static XhtmlUriEscaper()
    {
        SetUrlAttributeX("form", "action");
        SetUrlAttributeX("object", "archive");
        SetUrlAttributeX("body", "background");
        SetUrlAttributeX("q", "cite");
        SetUrlAttributeX("blockquote", "cite");
        SetUrlAttributeX("del", "cite");
        SetUrlAttributeX("ins", "cite");
        SetUrlAttributeX("object", "classid");
        SetUrlAttributeX("object", "codebase");
        SetUrlAttributeX("applet", "codebase");
        SetUrlAttributeX("object", "data");
        SetUrlAttributeX("button", "datasrc");
        SetUrlAttributeX("div", "datasrc");
        SetUrlAttributeX("input", "datasrc");
        SetUrlAttributeX("object", "datasrc");
        SetUrlAttributeX("select", "datasrc");
        SetUrlAttributeX("span", "datasrc");
        SetUrlAttributeX("table", "datasrc");
        SetUrlAttributeX("textarea", "datasrc");
        SetUrlAttributeX("script", "for");
        SetUrlAttributeX("a", "href");
        SetUrlAttributeX("a", "name"); // see the second note in section B.2.1 of the HTML 4 specification
        SetUrlAttributeX("area", "href");
        SetUrlAttributeX("link", "href");
        SetUrlAttributeX("base", "href");
        SetUrlAttributeX("img", "longdesc");
        SetUrlAttributeX("frame", "longdesc");
        SetUrlAttributeX("iframe", "longdesc");
        SetUrlAttributeX("head", "profile");
        SetUrlAttributeX("script", "src");
        SetUrlAttributeX("input", "src");
        SetUrlAttributeX("frame", "src");
        SetUrlAttributeX("iframe", "src");
        SetUrlAttributeX("img", "src");
        SetUrlAttributeX("img", "usemap");
        SetUrlAttributeX("input", "usemap");
        SetUrlAttributeX("object", "usemap");
    }

    private static void SetUrlAttributeX(string element, string attribute)
    {
        AttTable.Add(attribute);
        UrlTable.Add(element + "+" + attribute);
    }

    /// <summary>
    /// Whether an attribute holds a URI by the xhtml method's rule: a no-namespace attribute of
    /// an XHTML-namespace element, with the names in lower case (Java <c>isURLAttribute</c>).
    /// </summary>
    /// <param name="element">The element's name.</param>
    /// <param name="attribute">The attribute's name.</param>
    /// <returns>Whether it's a URI attribute.</returns>
    public static bool IsXhtmlUrlAttribute(INodeName element, INodeName attribute)
    {
        if (element is null)
        {
            throw new ArgumentNullException(nameof(element));
        }
        if (attribute is null)
        {
            throw new ArgumentNullException(nameof(attribute));
        }
        if (!element.HasUri(NamespaceUri.Xhtml) || !attribute.HasUri(NamespaceUri.Null))
        {
            return false;
        }
        var attName = attribute.LocalPart;
        return AttTable.Contains(attName) && UrlTable.Contains(element.LocalPart + "+" + attName);
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        if (attributes is null)
        {
            throw new ArgumentNullException(nameof(attributes));
        }
        CurrentElement = elemName;
        var atts2 = attributes;
        if (EscapeUriAttributes)
        {
            atts2 = attributes.Apply(att =>
            {
                if (ReceiverOption.Contains(att.Properties, ReceiverOption.DisableEscaping)
                    || !IsXhtmlUrlAttribute(elemName, att.NodeName)) // the Java's isUrlAttribute: bug 63
                {
                    return att;
                }
                var value = att.Value;
                var normalized = IsAllAscii(value) ? value : JavaNormalizer.Normalize(value, NormalizationForm.FormC);
                return new AttributeInfo(att.NodeName, att.Type, EscapeUrl(normalized, true), att.Location,
                    att.Properties | ReceiverOption.DisableCharacterMaps);
            });
        }
        NextReceiver.StartElement(elemName, type, atts2, namespaces, location, properties);
    }

    private static bool IsAllAscii(string value)
    {
        foreach (var c in value)
        {
            if (c > 127)
            {
                return false;
            }
        }
        return true;
    }
}
