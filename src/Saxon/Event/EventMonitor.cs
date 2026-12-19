// Ported from net/sf/saxon/event/EventMonitor.java (Saxon-HE 13.1).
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
/// An outputter that passes every event on, noting whether any has been written: <c>xsl:try</c>
/// with <c>rollback-output="no"</c> writes through one, as an error after some output can't be caught.
/// </summary>
/// <param name="next">The outputter the events go to.</param>
internal class EventMonitor(IOutputter next) : AbstractOutputter
{
    private readonly IOutputter _next = next ?? throw new ArgumentNullException(nameof(next));

    /// <summary>Whether any event has been written.</summary>
    public bool HasBeenWrittenTo { get; private set; }

    /// <inheritdoc/>
    public override void StartDocument(int properties)
    {
        HasBeenWrittenTo = true;
        _next.StartDocument(properties);
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType typeCode, ILocation location, int properties)
    {
        HasBeenWrittenTo = true;
        _next.StartElement(elemName, typeCode, location, properties);
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
        HasBeenWrittenTo = true;
        _next.EndElement();
    }

    /// <inheritdoc/>
    public override void Attribute(INodeName attName, ISimpleType typeCode, string value, ILocation location, int properties)
    {
        HasBeenWrittenTo = true;
        _next.Attribute(attName, typeCode, value, location, properties);
    }

    /// <inheritdoc/>
    public override void DeclareNamespace(string prefix, NamespaceUri namespaceUri, int properties)
    {
        HasBeenWrittenTo = true;
        _next.DeclareNamespace(prefix, namespaceUri, properties);
    }

    /// <inheritdoc/>
    public override void StartContent()
    {
        HasBeenWrittenTo = true;
        _next.StartContent();
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        HasBeenWrittenTo = true;
        _next.Characters(chars, location, properties);
    }

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        HasBeenWrittenTo = true;
        _next.ProcessingInstruction(name, data, location, properties);
    }

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
        HasBeenWrittenTo = true;
        _next.Comment(content, location, properties);
    }

    /// <inheritdoc/>
    public override void Append(IItem item, ILocation location, int properties)
    {
        HasBeenWrittenTo = true;
        _next.Append(item, location, properties);
    }

    /// <inheritdoc/>
    public override void EndDocument()
    {
        HasBeenWrittenTo = true;
        _next.EndDocument();
    }
}
