// Ported from net/sf/saxon/serialize/HTMLURIEscaper.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Api;
using Sagain.Event;
using Sagain.JavaText;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;

namespace Sagain.Serialize;

/// <summary>
/// A filter for the html output method that %HH-escapes the non-ASCII characters of URI
/// attributes (escape-uri-attributes), such as <c>a/@href</c>, matching names as written,
/// case-blind.
/// </summary>
/// <remarks>
/// Java's <c>escapeURL</c> takes a configuration it doesn't use; the port's
/// <see cref="EscapeUrl"/> doesn't.
/// </remarks>
internal class HtmlUriEscaper(IReceiver nextReceiver) : ProxyReceiver(nextReceiver)
{
    // two sets, so as not to build "element+attribute" for most attributes
    private static readonly HtmlTagHashSet UrlAttributes = new(47);
    private static readonly HtmlTagHashSet UrlCombinations = new(101);

    static HtmlUriEscaper()
    {
        SetUrlAttribute("form", "action");
        SetUrlAttribute("object", "archive");
        SetUrlAttribute("body", "background");
        SetUrlAttribute("q", "cite");
        SetUrlAttribute("blockquote", "cite");
        SetUrlAttribute("del", "cite");
        SetUrlAttribute("ins", "cite");
        SetUrlAttribute("object", "classid");
        SetUrlAttribute("object", "codebase");
        SetUrlAttribute("applet", "codebase");
        SetUrlAttribute("object", "data");
        SetUrlAttribute("button", "datasrc");
        SetUrlAttribute("div", "datasrc");
        SetUrlAttribute("input", "datasrc");
        SetUrlAttribute("object", "datasrc");
        SetUrlAttribute("select", "datasrc");
        SetUrlAttribute("span", "datasrc");
        SetUrlAttribute("table", "datasrc");
        SetUrlAttribute("textarea", "datasrc");
        SetUrlAttribute("script", "for");
        SetUrlAttribute("a", "href");
        SetUrlAttribute("a", "name"); // see the second note in section B.2.1 of the HTML 4 specification
        SetUrlAttribute("area", "href");
        SetUrlAttribute("link", "href");
        SetUrlAttribute("base", "href");
        SetUrlAttribute("img", "longdesc");
        SetUrlAttribute("frame", "longdesc");
        SetUrlAttribute("iframe", "longdesc");
        SetUrlAttribute("head", "profile");
        SetUrlAttribute("script", "src");
        SetUrlAttribute("input", "src");
        SetUrlAttribute("frame", "src");
        SetUrlAttribute("iframe", "src");
        SetUrlAttribute("img", "src");
        SetUrlAttribute("img", "usemap");
        SetUrlAttribute("input", "usemap");
        SetUrlAttribute("object", "usemap");
    }

    private static void SetUrlAttribute(string element, string attribute)
    {
        UrlAttributes.Add(attribute);
        UrlCombinations.Add(element + '+' + attribute);
    }

    /// <summary>The element being started.</summary>
    protected INodeName? CurrentElement { get; set; }

    /// <summary>Whether URI attributes are escaped.</summary>
    protected bool EscapeUriAttributes { get; set; } = true;

    /// <summary>Whether an attribute holds a URI, judged by the element's and attribute's names as written.</summary>
    /// <param name="element">The element's name.</param>
    /// <param name="attribute">The attribute's name.</param>
    /// <returns>Whether it's a URI attribute.</returns>
    public static bool IsUrlAttribute(INodeName element, INodeName attribute)
    {
        if (element is null)
        {
            throw new ArgumentNullException(nameof(element));
        }
        if (attribute is null)
        {
            throw new ArgumentNullException(nameof(attribute));
        }
        var attributeName = attribute.DisplayName;
        if (!UrlAttributes.Contains(attributeName))
        {
            return false;
        }
        return UrlCombinations.Contains(element.DisplayName + '+' + attributeName);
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
                !ReceiverOption.Contains(att.Properties, ReceiverOption.DisableEscaping)
                && IsUrlAttribute(elemName, att.NodeName)
                    ? new AttributeInfo(att.NodeName, att.Type, EscapeUrl(att.Value, true), att.Location,
                        att.Properties | ReceiverOption.DisableCharacterMaps)
                    : att);
        }
        NextReceiver.StartElement(elemName, type, atts2, namespaces, location, properties);
    }

    /// <summary>
    /// Escapes a URI as the html and xhtml output methods do: if it holds any character outside
    /// x20 to x7E, each such character becomes the %HH escapes of its UTF-8 bytes (after NFC,
    /// if asked).
    /// </summary>
    /// <param name="url">The URI.</param>
    /// <param name="normalize">Whether to apply Unicode normalization form C first.</param>
    /// <returns>The escaped URI.</returns>
    public static string EscapeUrl(string url, bool normalize)
    {
        if (url is null)
        {
            throw new ArgumentNullException(nameof(url));
        }
        // optimized for the usual case, a string all of ASCII
        foreach (var ch in StringTool.CodePoints(url))
        {
            if (ch < 32 || ch > 126)
            {
                return ReallyEscapeUrl(normalize ? JavaNormalizer.Normalize(url, NormalizationForm.FormC) : url);
            }
        }
        return url;
    }

    private static string ReallyEscapeUrl(string url)
    {
        const string Hex = "0123456789ABCDEF";
        var sb = new StringBuilder(url.Length + 20);
        Span<byte> bytes = stackalloc byte[6];
        foreach (var ch in StringTool.CodePoints(url))
        {
            if (ch < 32 || ch > 126)
            {
                var n = EncodeUtf8(ch, bytes);
                for (var i = 0; i < n; i++)
                {
                    sb.Append('%').Append(Hex[bytes[i] / 16]).Append(Hex[bytes[i] % 16]);
                }
            }
            else
            {
                sb.Append((char)ch);
            }
        }
        return sb.ToString();
    }

    // The Java's UTF8CharacterSet.encode: UTF-8 of any code point (a lone surrogate too).
    private static int EncodeUtf8(int cp, Span<byte> output)
    {
        if (cp < 0x80)
        {
            output[0] = (byte)cp;
            return 1;
        }
        Span<byte> reversed = stackalloc byte[6];
        var bi = 0;
        var lastPrefix = 0xC0;
        var lastMask = 0x1F;
        while (true)
        {
            reversed[bi++] = (byte)(0x80 | (cp & 0x3F));
            cp >>= 6;
            if ((cp & ~lastMask) == 0)
            {
                reversed[bi++] = (byte)(lastPrefix | cp);
                break;
            }
            lastPrefix = 0x80 | (lastPrefix >> 1);
            lastMask >>= 1;
        }
        for (var i = 0; i < bi; i++)
        {
            output[i] = reversed[bi - 1 - i];
        }
        return bi;
    }
}
