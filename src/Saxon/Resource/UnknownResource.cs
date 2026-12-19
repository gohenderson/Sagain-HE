// Ported from net/sf/saxon/resource/UnknownResource.java (Saxon-HE 13.1).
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
/// A resource whose media type isn't known until it is read: its first bytes decide, and the
/// resource is then read as that type. (Java <c>UnknownResource</c>.)
/// </summary>
/// <param name="context">The dynamic context.</param>
/// <param name="details">The details.</param>
internal class UnknownResource(IXPathContext context, AbstractResourceCollection.InputDetails details) : IResource
{
    private readonly Configuration _config = (context ?? throw new ArgumentNullException(nameof(context))).Configuration;

    /// <summary>Makes resources of unknown type (the <see cref="ResourceFactory"/>).</summary>
    public static readonly ResourceFactory Factory = (context, details) =>
        new UnknownResource(context ?? throw new ArgumentNullException(nameof(context)), details);

    /// <inheritdoc/>
    public string? ResourceUri => details.ResourceUri;

    /// <inheritdoc/>
    public IItem? GetItem()
    {
        byte[] content;
        if (details.BinaryContent is not null)
        {
            content = details.BinaryContent;
        }
        else
        {
            try
            {
                using var stream = details.GetInputStream(_config);
                content = BinaryResource.ReadBinaryFromStream(stream, details.ResourceUri);
            }
            catch (IOException e)
            {
                if (details.OnError == URIQueryParameters.OnErrorFail)
                {
                    throw new XPathException(e.Message, e);
                }
                return null;
            }
        }
        var mediaType = JavaContentTypes.GuessContentTypeFromStream(content);
        mediaType ??= context.Configuration.GetMediaTypeForFileExtension("");
        if (mediaType is null or "application/unknown")
        {
            mediaType = "application/binary";
        }
        details.ContentType = mediaType;
        details.BinaryContent = content;
        // The Java fails with a NullPointerException when no factory is registered for the
        // media type the content shows, such as image/png (bug 101); the port reads the
        // resource as binary, as AbstractResourceCollection.MakeResource does.
        var delegee = context.Configuration.GetResourceFactoryForMediaType(mediaType) ?? BinaryResource.Factory;
        var actual = delegee(context, details);
        return actual.GetItem();
    }

    /// <inheritdoc/>
    public string? ContentType => "application/xml";
}
