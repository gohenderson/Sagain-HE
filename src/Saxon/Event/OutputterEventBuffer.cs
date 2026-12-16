// Ported from net/sf/saxon/event/OutputterEventBuffer.java (Saxon-HE 13.1).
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
/// An outputter that keeps the events it is sent, to be sent on later with <see cref="Replay"/>:
/// <c>xsl:try</c> writes to one, so that nothing reaches the result if an error is caught.
/// </summary>
/// <remarks>The events keep their properties, so a text node can keep its disabled output
/// escaping ("sticky" disable-output-escaping).</remarks>
internal class OutputterEventBuffer : AbstractOutputter
{
    private List<OutputterEvent> _buffer = [];

    /// <summary>Uses a list of its own to hold the events.</summary>
    /// <param name="buffer">The list.</param>
    public void SetBuffer(List<OutputterEvent> buffer) => _buffer = buffer ?? throw new ArgumentNullException(nameof(buffer));

    /// <inheritdoc/>
    public override void StartDocument(int properties) => _buffer.Add(new OutputterEvent.StartDocument(properties));

    /// <inheritdoc/>
    public override void EndDocument() => _buffer.Add(new OutputterEvent.EndDocument());

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType typeCode, ILocation location, int properties) =>
        _buffer.Add(new OutputterEvent.StartElement(elemName, typeCode, location, properties));

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes, NamespaceMap namespaces,
        ILocation location, int properties)
    {
        if (attributes is null)
        {
            throw new ArgumentNullException(nameof(attributes));
        }
        if (namespaces is null)
        {
            throw new ArgumentNullException(nameof(namespaces));
        }
        _buffer.Add(new OutputterEvent.StartElement(elemName, type, location, properties));
        foreach (var att in attributes)
        {
            _buffer.Add(new OutputterEvent.AttributeEvent(att.NodeName, att.Type, att.Value, att.Location, att.Properties));
        }
        foreach (var binding in namespaces)
        {
            _buffer.Add(new OutputterEvent.NamespaceEvent(binding.Prefix, binding.NamespaceUri, properties));
        }
        _buffer.Add(new OutputterEvent.StartContent());
    }

    /// <inheritdoc/>
    public override void Attribute(INodeName attName, ISimpleType typeCode, string value, ILocation location, int properties) =>
        _buffer.Add(new OutputterEvent.AttributeEvent(attName, typeCode, value, location, properties));

    /// <inheritdoc/>
    public override void DeclareNamespace(string prefix, NamespaceUri namespaceUri, int properties) =>
        _buffer.Add(new OutputterEvent.NamespaceEvent(prefix, namespaceUri, properties));

    /// <inheritdoc/>
    public override void StartContent() => _buffer.Add(new OutputterEvent.StartContent());

    /// <inheritdoc/>
    public override void EndElement() => _buffer.Add(new OutputterEvent.EndElement());

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties) =>
        _buffer.Add(new OutputterEvent.Text(chars, location, properties));

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties) =>
        _buffer.Add(new OutputterEvent.ProcessingInstruction(name, data, location, properties));

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties) =>
        _buffer.Add(new OutputterEvent.Comment(content, location, properties));

    /// <inheritdoc/>
    public override void Append(IItem item, ILocation location, int properties) =>
        _buffer.Add(new OutputterEvent.Append(item, location, properties));

    /// <inheritdoc/>
    public override void Close()
    {
        // no action
    }

    /// <summary>Sends the events kept to an outputter.</summary>
    /// <param name="output">The outputter.</param>
    /// <exception cref="Trans.XPathException">The outputter's error.</exception>
    public void Replay(IOutputter output)
    {
        if (output is null)
        {
            throw new ArgumentNullException(nameof(output));
        }
        foreach (var e in _buffer)
        {
            e.Replay(output);
        }
    }

    /// <summary>Whether no events have been kept.</summary>
    public bool IsEmpty => _buffer.Count == 0;

    /// <summary>Forgets the events kept.</summary>
    public void Reset() => _buffer.Clear();
}
