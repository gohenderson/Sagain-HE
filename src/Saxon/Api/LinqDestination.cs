// New in the port: SaxonCS's Saxon.Api.LinqDestination.
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Xml.Linq;
using Sagain.Event;
using Sagain.Serialize;

namespace Sagain.Api;

/// <summary>A destination that builds the result as a LINQ to XML <see cref="System.Xml.Linq.XDocument"/>.</summary>
public class LinqDestination : AbstractDestination
{
    /// <summary>A destination that builds a new document.</summary>
    public LinqDestination()
        : this(new XDocument())
    {
    }

    /// <summary>A destination that adds the result to a document, which must have no element yet if the result has one.</summary>
    /// <param name="doc">The document.</param>
    public LinqDestination(XDocument doc)
    {
        XDocument = doc ?? throw new ArgumentNullException(nameof(doc));
    }

    /// <summary>The document the result is built in.</summary>
    public XDocument XDocument { get; }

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
        var sn = properties.MakeSequenceNormalizer(new XmlWriterReceiver(pipe, XDocument.CreateWriter(), true));
        sn.OnClose(Helper.Listeners);
        return sn;
    }

    /// <summary>Does nothing: the nodes are added when the result is complete.</summary>
    public override void Close()
    {
    }
}
