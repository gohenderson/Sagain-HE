// New in the port: a request for a resource, as SaxonCS's published API has it, over the Java's
// lib.ResourceRequest.
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;

namespace Sagain.Api;

/// <summary>A request for a resource, given to a <see cref="ResourceResolver"/>.</summary>
/// <remarks>
/// The SaxonCS shape of <see cref="Sagain.Lib.ResourceRequest"/>, which <see cref="Implementation"/>
/// gives: URIs are <see cref="System.Uri"/>s and the encoding is an <see cref="System.Text.Encoding"/>.
/// </remarks>
public class ResourceRequest
{
#pragma warning disable CA1707, IDE1006 // Named as in SaxonCS
    /// <summary>The nature of a binary resource.</summary>
    public const string BINARY_NATURE = Sagain.Lib.ResourceRequest.BinaryNature;

    /// <summary>The nature of a text resource (<c>unparsed-text()</c>).</summary>
    public const string TEXT_NATURE = Sagain.Lib.ResourceRequest.TextNature;

    /// <summary>The nature of an XML document.</summary>
    public const string XML_NATURE = Sagain.Lib.ResourceRequest.XmlNature;

    /// <summary>The nature of an XQuery module.</summary>
    public const string XQUERY_NATURE = Sagain.Lib.ResourceRequest.XQueryNature;

    /// <summary>The nature of a schema document.</summary>
    public const string XSD_NATURE = Sagain.Lib.ResourceRequest.XsdNature;

    /// <summary>The nature of a stylesheet module.</summary>
    public const string XSLT_NATURE = Sagain.Lib.ResourceRequest.XsltNature;
#pragma warning restore CA1707, IDE1006

    /// <summary>An empty request.</summary>
    public ResourceRequest()
        : this(new Sagain.Lib.ResourceRequest())
    {
    }

    internal ResourceRequest(Sagain.Lib.ResourceRequest request)
    {
        Implementation = request ?? throw new ArgumentNullException(nameof(request));
    }

    /// <summary>The underlying request.</summary>
    internal Sagain.Lib.ResourceRequest Implementation { get; }

    /// <summary>The absolute URI of the resource, or null if it couldn't be made absolute.</summary>
    public Uri? Uri
    {
        get => ToUri(Implementation.Uri);
        set => Implementation.Uri = value?.ToString();
    }

    /// <summary>The base URI the relative URI was resolved against, or null.</summary>
    public Uri? BaseUri
    {
        get => ToUri(Implementation.BaseUri);
        set => Implementation.BaseUri = value?.ToString();
    }

    /// <summary>The URI as written, before it was resolved, or null.</summary>
    public string? RelativeUri
    {
        get => Implementation.RelativeUri;
        set => Implementation.RelativeUri = value;
    }

    /// <summary>What kind of resource is wanted (one of the <c>..._NATURE</c> constants), or null for any.</summary>
    public string? Nature
    {
        get => Implementation.Nature;
        set => Implementation.Nature = value;
    }

    /// <summary>What the resource is wanted for, or null.</summary>
    public string? Purpose
    {
        get => Implementation.Purpose;
        set => Implementation.Purpose = value;
    }

    /// <summary>Whether the URI is a namespace URI (as for an XQuery module), not a location.</summary>
    public bool UriIsNamespace
    {
        get => Implementation.UriIsNamespace;
        set => Implementation.UriIsNamespace = value;
    }

    /// <summary>The encoding asked for (of a text resource), or null.</summary>
    public Encoding? Encoding
    {
        get
        {
            if (Implementation.RequestedEncoding is not { } name)
            {
                return null;
            }
            try
            {
                return Encoding.GetEncoding(name);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
        set => Implementation.RequestedEncoding = value?.WebName;
    }

    private static Uri? ToUri(string? s) =>
        s is not null && System.Uri.TryCreate(s, UriKind.RelativeOrAbsolute, out var uri) ? uri : null;
}
