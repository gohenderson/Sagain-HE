// Ported from net/sf/saxon/event/Event.java (Saxon-HE 13.1).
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
/// A receiver event held for later, as an <see cref="EventBuffer"/> holds them: each kind of event
/// is a nested class, and <see cref="Replay"/> sends it to a receiver.
/// </summary>
/// <remarks>The Java's class is <c>Event</c>, which here would clash with the namespace.</remarks>
internal abstract class ReceiverEvent
{
    /// <summary>Sends the event to a receiver.</summary>
    /// <param name="output">The receiver.</param>
    public abstract void Replay(IReceiver output);

    /// <summary>startDocument.</summary>
    /// <param name="properties">The event's properties.</param>
    public sealed class StartDocument(int properties) : ReceiverEvent
    {
        /// <inheritdoc/>
        public override void Replay(IReceiver output) => output.StartDocument(properties);
    }

    /// <summary>endDocument.</summary>
    public sealed class EndDocument : ReceiverEvent
    {
        /// <inheritdoc/>
        public override void Replay(IReceiver output) => output.EndDocument();
    }

    /// <summary>startElement.</summary>
    /// <param name="name">The element's name.</param>
    /// <param name="type">Its type annotation.</param>
    /// <param name="attributes">Its attributes.</param>
    /// <param name="namespaces">Its in-scope namespaces.</param>
    /// <param name="location">Its location.</param>
    /// <param name="properties">The event's properties.</param>
    public sealed class StartElement(INodeName name, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties) : ReceiverEvent
    {
        /// <summary>The event's properties.</summary>
        public int Properties => properties;

        /// <inheritdoc/>
        public override void Replay(IReceiver output) =>
            output.StartElement(name, type, attributes, namespaces, location, properties);

        /// <summary>Sends the event to a receiver with other properties.</summary>
        /// <param name="output">The receiver.</param>
        /// <param name="newProperties">The properties to send.</param>
        public void Replay(IReceiver output, int newProperties) =>
            output.StartElement(name, type, attributes, namespaces, location, newProperties);
    }

    /// <summary>endElement.</summary>
    public sealed class EndElement : ReceiverEvent
    {
        /// <inheritdoc/>
        public override void Replay(IReceiver output) => output.EndElement();
    }

    /// <summary>characters.</summary>
    /// <param name="content">The characters.</param>
    /// <param name="location">Their location.</param>
    /// <param name="properties">The event's properties.</param>
    public sealed class Text(UnicodeString content, ILocation location, int properties) : ReceiverEvent
    {
        /// <inheritdoc/>
        public override void Replay(IReceiver output) => output.Characters(content, location, properties);
    }

    /// <summary>comment.</summary>
    /// <param name="content">The comment's text.</param>
    /// <param name="location">Its location.</param>
    /// <param name="properties">The event's properties.</param>
    public sealed class Comment(UnicodeString content, ILocation location, int properties) : ReceiverEvent
    {
        /// <inheritdoc/>
        public override void Replay(IReceiver output) => output.Comment(content, location, properties);
    }

    /// <summary>processingInstruction.</summary>
    /// <param name="target">The instruction's target.</param>
    /// <param name="content">Its data.</param>
    /// <param name="location">Its location.</param>
    /// <param name="properties">The event's properties.</param>
    public sealed class ProcessingInstruction(string target, UnicodeString content, ILocation location, int properties)
        : ReceiverEvent
    {
        /// <inheritdoc/>
        public override void Replay(IReceiver output) => output.ProcessingInstruction(target, content, location, properties);
    }

    /// <summary>append.</summary>
    /// <param name="item">The item.</param>
    /// <param name="location">Its location.</param>
    /// <param name="properties">The event's properties.</param>
    public sealed class Append(IItem item, ILocation location, int properties) : ReceiverEvent
    {
        /// <inheritdoc/>
        public override void Replay(IReceiver output) => output.Append(item, location, properties);
    }
}
