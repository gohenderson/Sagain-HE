// Ported from net/sf/saxon/event/PIGrabber.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Tree.Util;
using Sagain.Type;
using ResourceRequest = Sagain.Lib.ResourceRequest;

namespace Sagain.Event;

/// <summary>
/// A filter that looks for <c>xml-stylesheet</c> processing instructions before the document
/// element, keeps those that match the criteria, and stops the parse at the first start tag.
/// <see cref="GetAssociatedStylesheets"/> then gives a source for each stylesheet they name.
/// </summary>
/// <remarks>
/// The Java accepts the types <c>text/xml</c>, <c>application/xml</c>, <c>text/xsl</c>,
/// <c>applicaton/xsl</c> and <c>application/xml+xslt</c>; the last two are misspellings, so the
/// port accepts <c>application/xsl</c> and <c>application/xslt+xml</c> in their place
/// (SAXON-BUGS.md). The Java gives a stylesheet read from a SAX source the configuration's
/// style parser; the port has no SAX sources.
/// </remarks>
/// <param name="next">The receiver to pass events on to (usually a <see cref="Sink"/>).</param>
internal class PIGrabber(IReceiver next) : ProxyReceiver(next)
{
    private const string StartMarker = "#start#";

    private readonly List<string> _stylesheets = [];
    private Configuration? _config;
    private string? _reqMedia;
    private string? _reqTitle;

    /// <summary>The configuration, for resolving the stylesheets' URIs.</summary>
    public Configuration Factory
    {
        get => _config ?? Configuration;
        set => _config = value;
    }

    /// <summary>The base URI for the <c>href</c> pseudo-attributes.</summary>
    public string? BaseUri { get; set; }

    /// <summary>The resolver to try first for the <c>href</c> pseudo-attributes, or null.</summary>
    public IResourceResolver? ResourceResolver { get; set; }

    /// <summary>Whether the parse stopped because the document element was reached (rather than
    /// for an error, such as a parse error).</summary>
    public bool IsTerminated { get; private set; }

    /// <summary>Sets the criteria a stylesheet must meet.</summary>
    /// <param name="media">The media asked for, or null. Saxon doesn't implement CSS 3 media
    /// queries: by default the media is ignored; <see cref="Configuration.MediaQueryEvaluator"/>
    /// decides.</param>
    /// <param name="title">The title asked for, or null.</param>
    public void SetCriteria(string? media, string? title)
    {
        _reqMedia = media;
        _reqTitle = title;
    }

    /// <summary>Stops the parse at the first start tag.</summary>
    /// <exception cref="XPathException">Always.</exception>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        IsTerminated = true;
        throw new XPathException(StartMarker);
    }

    /// <summary>Notes an <c>xml-stylesheet</c> processing instruction that matches the criteria.</summary>
    /// <exception cref="XPathException">A matching instruction has no <c>href</c>, or its
    /// pseudo-attributes aren't valid (SXCH0005).</exception>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        if (name != "xml-stylesheet")
        {
            return;
        }
        var value = (data ?? throw new ArgumentNullException(nameof(data))).ToString();
        var piMedia = ProcInstParser.GetPseudoAttribute(value, "media");
        var piTitle = ProcInstParser.GetPseudoAttribute(value, "title");
        var piType = ProcInstParser.GetPseudoAttribute(value, "type");
        var piAlternate = ProcInstParser.GetPseudoAttribute(value, "alternate");

        if (piType is null)
        {
            return;
        }

        var preferred = piTitle is null && (piAlternate is null || piAlternate == "no");
        if ((piType is "text/xml" or "application/xml" or "text/xsl" or "application/xsl" or "application/xslt+xml")
            && (_reqMedia is null || piMedia is null || Configuration.MediaQueryEvaluator.Compare(piMedia, _reqMedia) == 0)
            && (preferred || _reqTitle is null || piTitle == _reqTitle))
        {
            var href = ProcInstParser.GetPseudoAttribute(value, "href")
                ?? throw new XPathException("xml-stylesheet PI has no href attribute");
            if (preferred)
            {
                _stylesheets.Insert(0, href);
            }
            else
            {
                _stylesheets.Add(href);
            }
        }
    }

    /// <summary>The stylesheets that matched, each as a source, the preferred ones first.</summary>
    /// <returns>The sources, or null if no stylesheet matched.</returns>
    /// <exception cref="XPathException">A URI can't be resolved.</exception>
    public IReadOnlyList<Source>? GetAssociatedStylesheets()
    {
        if (_stylesheets.Count == 0)
        {
            return null;
        }
        var config = Factory;
        var result = new Source[_stylesheets.Count];
        var request = new ResourceRequest
        {
            BaseUri = BaseUri,
            Nature = ResourceRequest.XsltNature,
            Purpose = ResourceRequest.AnyPurpose,
        };
        for (var i = 0; i < _stylesheets.Count; i++)
        {
            var href = _stylesheets[i];
            request.RelativeUri = href;
            try
            {
                request.Uri = Functions.ResolveUri.MakeAbsolute(href, BaseUri).ToString();
            }
            catch (FormatException e)
            {
                throw new XPathException(e.Message, e);
            }
            result[i] = request.Resolve(ResourceResolver, config.ResourceResolver, new DirectResourceResolver(config))
                ?? throw new XPathException("Cannot resolve stylesheet " + request.Uri);
        }
        return result;
    }
}
