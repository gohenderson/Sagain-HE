// Ported from net/sf/saxon/event/ProxyOutputter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;

namespace Sagain.Event;

/// <summary>An outputter that passes every event on to another; a base for filters.</summary>
internal class ProxyOutputter : AbstractOutputter
{
    /// <summary>Makes the outputter.</summary>
    /// <param name="next">The outputter that receives the events.</param>
    public ProxyOutputter(IOutputter next)
    {
        NextOutputter = next ?? throw new ArgumentNullException(nameof(next));
        PipelineConfiguration = next.PipelineConfiguration;
        SystemId = next.SystemId;
    }

    /// <summary>The outputter that receives the events.</summary>
    public IOutputter NextOutputter { get; }

    /// <inheritdoc/>
    public override void Open() => NextOutputter.Open();

    /// <inheritdoc/>
    public override void StartDocument(int properties) => NextOutputter.StartDocument(properties);

    /// <inheritdoc/>
    public override void EndDocument() => NextOutputter.EndDocument();

    /// <inheritdoc/>
    public override void SetUnparsedEntity(string name, string systemId, string? publicId) =>
        NextOutputter.SetUnparsedEntity(name, systemId, publicId);

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType typeCode, ILocation location, int properties) =>
        NextOutputter.StartElement(elemName, typeCode, location, properties);

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes, NamespaceMap namespaces,
        ILocation location, int properties) =>
        NextOutputter.StartElement(elemName, type, attributes, namespaces, location, properties);

    /// <inheritdoc/>
    public override void DeclareNamespace(string prefix, NamespaceUri namespaceUri, int properties) =>
        NextOutputter.DeclareNamespace(prefix, namespaceUri, properties);

    /// <inheritdoc/>
    public override void Attribute(INodeName attName, ISimpleType typeCode, string value, ILocation location, int properties) =>
        NextOutputter.Attribute(attName, typeCode, value, location, properties);

    /// <inheritdoc/>
    public override void StartContent() => NextOutputter.StartContent();

    /// <inheritdoc/>
    public override void EndElement() => NextOutputter.EndElement();

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties) =>
        NextOutputter.Characters(chars, location, properties);

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties) =>
        NextOutputter.ProcessingInstruction(name, data, location, properties);

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties) =>
        NextOutputter.Comment(content, location, properties);

    /// <inheritdoc/>
    public override void Append(IItem item, ILocation location, int properties) =>
        NextOutputter.Append(item, location, properties);

    /// <inheritdoc/>
    public override void Append(IItem item) => NextOutputter.Append(item);

    /// <inheritdoc/>
    public override void Close() => NextOutputter.Close();

    /// <inheritdoc/>
    public override bool UsesTypeAnnotations => NextOutputter.UsesTypeAnnotations;
}
