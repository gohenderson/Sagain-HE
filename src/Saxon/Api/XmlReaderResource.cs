// New in the port: a resource that is an XML document read by an XmlReader, as SaxonCS's
// published API has it.
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Xml;

namespace Saxon.Api;

/// <summary>A resource that is an XML document an <see cref="System.Xml.XmlReader"/> reads, built by a document builder.</summary>
public class XmlReaderResource : IResource
{
    private readonly DocumentBuilder _builder;
    private XdmNode? _node;

    /// <summary>A resource read by a reader.</summary>
    /// <param name="builder">The document builder that builds the document.</param>
    /// <param name="parser">The reader.</param>
    public XmlReaderResource(DocumentBuilder builder, XmlReader parser)
    {
        _builder = builder ?? throw new ArgumentNullException(nameof(builder));
        XmlReader = parser ?? throw new ArgumentNullException(nameof(parser));
    }

    /// <summary>The reader.</summary>
    public XmlReader XmlReader { get; }

    /// <summary>The reader's base URI, or null.</summary>
    public Uri? ResourceUri =>
        XmlReader.BaseURI is { Length: > 0 } s && Uri.TryCreate(s, UriKind.RelativeOrAbsolute, out var u) ? u : null;

    /// <summary><c>application/xml</c>.</summary>
    public string ContentType => "application/xml";

    /// <summary>The document, built the first time it is asked for.</summary>
    /// <exception cref="SaxonApiException">The document can't be read.</exception>
    public XdmItem GetXdmItem() => _node ??= _builder.Build(XmlReader);
}
