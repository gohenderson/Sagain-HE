// Ported from net/sf/saxon/event/EventBuffer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;

namespace Sagain.Event;

/// <summary>
/// A receiver that keeps the events it is sent, to be sent on later with <see cref="Replay"/>.
/// </summary>
/// <param name="pipe">The pipeline.</param>
internal class EventBuffer(PipelineConfiguration pipe) : SequenceReceiver(pipe)
{
    private readonly List<ReceiverEvent> _buffer = [];

    /// <inheritdoc/>
    public override void Open()
    {
    }

    /// <inheritdoc/>
    public override void StartDocument(int properties) => _buffer.Add(new ReceiverEvent.StartDocument(properties));

    /// <inheritdoc/>
    public override void EndDocument() => _buffer.Add(new ReceiverEvent.EndDocument());

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties) =>
        _buffer.Add(new ReceiverEvent.StartElement(elemName, type, attributes, namespaces, location, properties));

    /// <inheritdoc/>
    public override void EndElement() => _buffer.Add(new ReceiverEvent.EndElement());

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties) =>
        _buffer.Add(new ReceiverEvent.Text(chars, location, properties));

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties) =>
        _buffer.Add(new ReceiverEvent.ProcessingInstruction(name, data, location, properties));

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties) =>
        _buffer.Add(new ReceiverEvent.Comment(content, location, properties));

    /// <inheritdoc/>
    public override void Append(IItem item, ILocation location, int properties) =>
        _buffer.Add(new ReceiverEvent.Append(item, location, properties));

    /// <inheritdoc/>
    public override void Close()
    {
    }

    /// <summary>Sends the events kept, in order, to a receiver.</summary>
    /// <param name="output">The receiver.</param>
    public void Replay(IReceiver output)
    {
        foreach (var e in _buffer)
        {
            e.Replay(output);
        }
    }
}
