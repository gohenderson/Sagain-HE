// New in the port: SaxonCS's Saxon.Api.DomDestination.
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Xml;
using Sagain.Event;
using Sagain.Serialize;

namespace Sagain.Api;

/// <summary>
/// A destination that builds the result as System.Xml DOM nodes (<see cref="XmlDocument"/>),
/// in a new document or appended to an existing document, fragment or element.
/// </summary>
public class DomDestination : AbstractDestination
{
    private readonly XmlNode _attachmentPoint;

    /// <summary>A destination that builds a new document.</summary>
    public DomDestination()
        : this(new XmlDocument())
    {
    }

    /// <summary>A destination that adds the result to a document, which must have no element yet if the result has one.</summary>
    /// <param name="attachmentPoint">The document.</param>
    public DomDestination(XmlDocument attachmentPoint)
    {
        _attachmentPoint = attachmentPoint ?? throw new ArgumentNullException(nameof(attachmentPoint));
    }

    /// <summary>A destination that adds the result to the end of a document fragment.</summary>
    /// <param name="attachmentPoint">The fragment.</param>
    public DomDestination(XmlDocumentFragment attachmentPoint)
    {
        _attachmentPoint = attachmentPoint ?? throw new ArgumentNullException(nameof(attachmentPoint));
    }

    /// <summary>A destination that adds the result as the last children of an element.</summary>
    /// <param name="attachmentPoint">The element.</param>
    public DomDestination(XmlElement attachmentPoint)
    {
        _attachmentPoint = attachmentPoint ?? throw new ArgumentNullException(nameof(attachmentPoint));
    }

    /// <summary>The document the result is built in: the new one, or the attachment point's.</summary>
    public XmlDocument XmlDocument => _attachmentPoint as XmlDocument ?? _attachmentPoint.OwnerDocument!;

    /// <summary>The destination: itself.</summary>
    public IDestination UnderlyingDestination => this;

    /// <inheritdoc/>
    internal override IReceiver GetReceiver(PipelineConfiguration pipe, SerializationProperties properties)
    {
        if (pipe is null)
        {
            throw new ArgumentNullException(nameof(pipe));
        }
        if (properties is null)
        {
            throw new ArgumentNullException(nameof(properties));
        }
        var writer = _attachmentPoint.CreateNavigator()!.AppendChild();
        var sn = properties.MakeSequenceNormalizer(new XmlWriterReceiver(pipe, writer, true));
        sn.OnClose(Helper.Listeners);
        return sn;
    }

    /// <summary>Does nothing: the nodes are added when the result is complete.</summary>
    public override void Close()
    {
    }
}
