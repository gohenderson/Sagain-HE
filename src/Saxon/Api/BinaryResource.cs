// New in the port: a resource that is binary data, as SaxonCS's published API has it.
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Api;

/// <summary>A resource that is binary data.</summary>
public class BinaryResource : IResource
{
    private readonly byte[] _content;

    /// <summary>A binary resource.</summary>
    /// <param name="content">The data.</param>
    /// <param name="systemId">The resource's URI, or null.</param>
    public BinaryResource(byte[] content, Uri? systemId)
    {
        _content = content ?? throw new ArgumentNullException(nameof(content));
        ResourceUri = systemId;
    }

    /// <summary>The resource's URI, or null.</summary>
    public Uri? ResourceUri { get; }

    /// <summary><c>application/binary</c>.</summary>
    public string ContentType => "application/binary";

    /// <summary>A new stream over the data.</summary>
    public Stream InputStream => new MemoryStream(_content, false);

    /// <summary>The data, as an <c>xs:base64Binary</c>.</summary>
    public XdmItem GetXdmItem() => new XdmAtomicValue(new Sagain.Value.Base64BinaryValue(_content));
}
