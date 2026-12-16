// Ported from net/sf/saxon/event/OutputterEvent.java (Saxon-HE 13.1).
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
/// An outputter event held for later, as an <see cref="OutputterEventBuffer"/> holds them: each
/// kind of event is a nested class, and <see cref="Replay"/> sends it to an outputter.
/// </summary>
internal abstract class OutputterEvent
{
    /// <summary>Sends the event to an outputter.</summary>
    /// <param name="output">The outputter.</param>
    public abstract void Replay(IOutputter output);

    /// <summary>startDocument.</summary>
    /// <param name="properties">The event's properties.</param>
    public sealed class StartDocument(int properties) : OutputterEvent
    {
        /// <inheritdoc/>
        public override void Replay(IOutputter output) => output.StartDocument(properties);
    }

    /// <summary>endDocument.</summary>
    public sealed class EndDocument : OutputterEvent
    {
        /// <inheritdoc/>
        public override void Replay(IOutputter output) => output.EndDocument();
    }

    /// <summary>startElement, without its attributes and namespaces.</summary>
    /// <param name="name">The element's name.</param>
    /// <param name="type">Its type annotation.</param>
    /// <param name="location">Its location.</param>
    /// <param name="properties">The event's properties.</param>
    public sealed class StartElement(INodeName name, ISchemaType type, ILocation location, int properties) : OutputterEvent
    {
        /// <inheritdoc/>
        public override void Replay(IOutputter output) => output.StartElement(name, type, location, properties);
    }

    /// <summary>attribute (the Java's <c>Attribute</c>, renamed for .NET's naming rules).</summary>
    /// <param name="name">The attribute's name.</param>
    /// <param name="type">Its type annotation.</param>
    /// <param name="value">Its value.</param>
    /// <param name="location">Its location.</param>
    /// <param name="properties">The event's properties.</param>
    public sealed class AttributeEvent(INodeName name, ISimpleType type, string value, ILocation location, int properties)
        : OutputterEvent
    {
        /// <inheritdoc/>
        public override void Replay(IOutputter output) => output.Attribute(name, type, value, location, properties);
    }

    /// <summary>namespace (the Java's <c>Namespace</c>, renamed for .NET's naming rules).</summary>
    /// <param name="prefix">The prefix.</param>
    /// <param name="uri">The namespace URI.</param>
    /// <param name="properties">The event's properties.</param>
    public sealed class NamespaceEvent(string prefix, NamespaceUri uri, int properties) : OutputterEvent
    {
        /// <inheritdoc/>
        public override void Replay(IOutputter output) => output.DeclareNamespace(prefix, uri, properties);
    }

    /// <summary>startContent.</summary>
    public sealed class StartContent : OutputterEvent
    {
        /// <inheritdoc/>
        public override void Replay(IOutputter output) => output.StartContent();
    }

    /// <summary>endElement.</summary>
    public sealed class EndElement : OutputterEvent
    {
        /// <inheritdoc/>
        public override void Replay(IOutputter output) => output.EndElement();
    }

    /// <summary>characters.</summary>
    /// <param name="content">The characters.</param>
    /// <param name="location">Their location.</param>
    /// <param name="properties">The event's properties (such as disabling output escaping).</param>
    public sealed class Text(UnicodeString content, ILocation location, int properties) : OutputterEvent
    {
        /// <inheritdoc/>
        public override void Replay(IOutputter output) => output.Characters(content, location, properties);
    }

    /// <summary>comment.</summary>
    /// <param name="content">The comment.</param>
    /// <param name="location">Its location.</param>
    /// <param name="properties">The event's properties.</param>
    public sealed class Comment(UnicodeString content, ILocation location, int properties) : OutputterEvent
    {
        /// <inheritdoc/>
        public override void Replay(IOutputter output) => output.Comment(content, location, properties);
    }

    /// <summary>processingInstruction.</summary>
    /// <param name="target">The target.</param>
    /// <param name="content">The data.</param>
    /// <param name="location">Its location.</param>
    /// <param name="properties">The event's properties.</param>
    public sealed class ProcessingInstruction(string target, UnicodeString content, ILocation location, int properties)
        : OutputterEvent
    {
        /// <inheritdoc/>
        public override void Replay(IOutputter output) => output.ProcessingInstruction(target, content, location, properties);
    }

    /// <summary>append.</summary>
    /// <param name="item">The item.</param>
    /// <param name="location">Its location.</param>
    /// <param name="properties">The event's properties.</param>
    public sealed class Append(IItem item, ILocation location, int properties) : OutputterEvent
    {
        /// <inheritdoc/>
        public override void Replay(IOutputter output) => output.Append(item, location, properties);
    }
}
