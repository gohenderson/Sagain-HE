// Ported from net/sf/saxon/resource/XmlResource.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Resource;

/// <summary>
/// A resource read as XML: its item is a document node. (Java <c>XmlResource</c>.)
/// </summary>
internal class XmlResource : IResource
{
    private INodeInfo? _doc;
    private readonly IXPathContext _context;
    private readonly Configuration _config;
    private readonly AbstractResourceCollection.InputDetails? _details;

    /// <summary>Makes XML resources (the <see cref="ResourceFactory"/>).</summary>
    public static readonly ResourceFactory Factory = (context, details) =>
        new XmlResource(context ?? throw new ArgumentNullException(nameof(context)), details);

    /// <summary>Makes a resource of a document already built.</summary>
    /// <param name="doc">The document node.</param>
    public XmlResource(INodeInfo doc)
    {
        _doc = doc ?? throw new ArgumentNullException(nameof(doc));
        _config = doc.Configuration;
        _context = _config.ConversionContext;
    }

    /// <summary>Makes a resource of a document already built, checking its configuration.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="doc">The document node.</param>
    /// <exception cref="ArgumentException">The document belongs to another configuration.</exception>
    public XmlResource(IXPathContext context, INodeInfo doc)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _config = context.Configuration;
        _doc = doc ?? throw new ArgumentNullException(nameof(doc));
        if (_config != doc.Configuration)
        {
            throw new ArgumentException("Supplied node belongs to wrong configuration");
        }
    }

    /// <summary>Makes a resource to be parsed from its details.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="details">The details.</param>
    public XmlResource(IXPathContext context, AbstractResourceCollection.InputDetails details)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _config = context.Configuration;
        _details = details ?? throw new ArgumentNullException(nameof(details));
    }

    /// <inheritdoc/>
    public string? ResourceUri => _doc is null ? _details!.ResourceUri : _doc.SystemId;

    /// <inheritdoc/>
    /// <returns>The document node, or null if it can't be parsed and <c>on-error</c> isn't "fail".</returns>
    public IItem? GetItem()
    {
        if (_doc is null)
        {
            var details = _details!;
            var resourceUri = details.ResourceUri;
            var options = details.ParseOptions ?? _config.ParseOptions;
            StreamSource source;
            if (details.CharacterContent is not null)
            {
                source = new StreamSource(new StringReader(details.CharacterContent), resourceUri);
            }
            else if (details.BinaryContent is not null)
            {
                source = new StreamSource(new MemoryStream(details.BinaryContent), resourceUri);
            }
            else
            {
                try
                {
                    var stream = details.GetInputStream(_config);
                    source = new StreamSource(stream, resourceUri);
                }
                catch (IOException e)
                {
                    if (details.OnError == URIQueryParameters.OnErrorFail)
                    {
                        throw new XPathException(e.Message, e);
                    }
                    if (details.OnError == URIQueryParameters.OnErrorWarning)
                    {
                        _context.Controller!.Warning("collection(): failed to read XML file " + details.ResourceUri + ": " + e.Message, "FODC0005", null);
                    }
                    return null;
                }
            }
            try
            {
                _doc = _config.BuildDocumentTree(source, options).RootNode;
            }
            catch (XPathException e)
            {
                if (details.OnError == URIQueryParameters.OnErrorFail)
                {
                    throw e.WithMessage("collection(): failed to parse XML file " + source.SystemId + ": " + e.Message);
                }
                if (details.OnError == URIQueryParameters.OnErrorWarning)
                {
                    _context.Controller!.Warning("collection(): failed to parse XML file " + source.SystemId + ": " + e.Message, e.ShowErrorCode(), null);
                }
                _doc = null;
            }
            finally
            {
                source.Stream?.Dispose();
                source.Reader?.Dispose();
            }
        }
        return _doc;
    }

    /// <inheritdoc/>
    public string? ContentType => "application/xml";
}
