// New in the port: a resource (a document, text or binary), as SaxonCS's published API has it,
// over the Java's lib.Resource (Sagain.Lib.IResource).
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Api;

/// <summary>
/// A resource that a <see cref="ResourceResolver"/> finds or a collection holds: a document, a
/// text or binary data. <see cref="NodeResource"/>, <see cref="TextResource"/>,
/// <see cref="BinaryResource"/> and <see cref="XmlReaderResource"/> are the kinds.
/// </summary>
public interface IResource
{
    /// <summary>The resource's URI, or null.</summary>
    Uri? ResourceUri { get; }

    /// <summary>The resource's media type, such as <c>application/xml</c>, or null.</summary>
    string? ContentType { get; }

    /// <summary>The resource as an item: a document node, a string, or binary data (<c>xs:base64Binary</c>).</summary>
    XdmItem GetXdmItem();
}
