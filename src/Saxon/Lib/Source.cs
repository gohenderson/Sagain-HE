// New in the port: what Saxon uses of javax.xml.transform.Source and its StreamSource, the
// result of resolving a resource.
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Lib;

/// <summary>
/// A resource that a resolver has found: Java's <c>javax.xml.transform.Source</c>, which
/// Saxon's resource resolvers return.
/// </summary>
public abstract class Source
{
    /// <summary>The resource's absolute URI, or null.</summary>
    public virtual string? SystemId { get; set; }
}

/// <summary>
/// A resource as a stream of bytes or of characters (Java's
/// <c>javax.xml.transform.stream.StreamSource</c>). With neither, the resource is read from
/// its <see cref="Source.SystemId"/>.
/// </summary>
public class StreamSource : Source
{
    /// <summary>Creates a source with no content yet.</summary>
    public StreamSource()
    {
    }

    /// <summary>Creates a source reading the given bytes.</summary>
    /// <param name="stream">The bytes, or null to read them from the system ID.</param>
    /// <param name="systemId">The resource's URI.</param>
    public StreamSource(Stream? stream, string? systemId)
    {
        Stream = stream;
        SystemId = systemId;
    }

    /// <summary>Creates a source reading the given characters.</summary>
    /// <param name="reader">The characters.</param>
    /// <param name="systemId">The resource's URI.</param>
    public StreamSource(TextReader reader, string? systemId)
    {
        Reader = reader ?? throw new ArgumentNullException(nameof(reader));
        SystemId = systemId;
    }

    /// <summary>The bytes of the resource, or null.</summary>
    public Stream? Stream { get; set; }

    /// <summary>The characters of the resource, or null.</summary>
    public TextReader? Reader { get; set; }
}
