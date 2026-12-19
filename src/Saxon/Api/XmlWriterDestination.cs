// New in the port: SaxonCS's Saxon.Api.XmlWriterDestination.
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Xml;
using Sagain.Event;
using Sagain.Serialize;

namespace Sagain.Api;

/// <summary>
/// A destination that writes the result to a System.Xml <see cref="XmlWriter"/>, as events
/// rather than serialized text: the writer's own settings decide how it is written. A sequence
/// is made into a document first. Serialization parameters other than those for making a
/// document (such as <c>item-separator</c>) don't apply.
/// </summary>
public class XmlWriterDestination : AbstractDestination
{
    private readonly XmlWriter _writer;

    /// <summary>A destination that writes to a writer.</summary>
    /// <param name="writer">The writer.</param>
    public XmlWriterDestination(XmlWriter writer)
    {
        _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    }

    /// <summary>Whether the writer is closed when the result is complete; if not (the default), it is flushed.</summary>
    public bool CloseAfterUse { get; set; }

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
        var sn = properties.MakeSequenceNormalizer(new XmlWriterReceiver(pipe, _writer, CloseAfterUse));
        sn.OnClose(Helper.Listeners);
        return sn;
    }

    /// <summary>Does nothing: the writer is closed or flushed when the result is complete.</summary>
    public override void Close()
    {
    }
}
