// Ported from net/sf/saxon/event/ProxyReceiver.java (Saxon-HE 13.1).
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
/// A filter on the push pipeline: it passes every event on to the next receiver, and a
/// subclass changes the events it wants to. (Java <c>ProxyReceiver</c>.)
/// </summary>
internal class ProxyReceiver : SequenceReceiver
{
    /// <summary>A filter in front of a receiver, sharing its pipeline.</summary>
    /// <param name="nextReceiver">The receiver to pass events to.</param>
    public ProxyReceiver(IReceiver nextReceiver)
        : base((nextReceiver ?? throw new ArgumentNullException(nameof(nextReceiver))).PipelineConfiguration)
    {
        NextReceiver = nextReceiver; // the Java's setPipelineConfiguration here changes nothing
    }

    /// <summary>The receiver events are passed to (Java <c>getNextReceiver</c>/<c>setUnderlyingReceiver</c>).</summary>
    public IReceiver NextReceiver { get; set; }

    /// <summary>The system identifier; setting it sets the next receiver's too.</summary>
    public override string? SystemId
    {
        get => SystemIdValue;
        set
        {
            if (!ReferenceEquals(value, SystemIdValue))
            {
                SystemIdValue = value;
                NextReceiver.SystemId = value;
            }
        }
    }

    /// <summary>The pipeline; setting it sets the next receiver's too.</summary>
    public override PipelineConfiguration PipelineConfiguration
    {
        get => PipelineConfigurationValue;
        set
        {
            if (!ReferenceEquals(PipelineConfigurationValue, value))
            {
                PipelineConfigurationValue = value;
                if (!ReferenceEquals(NextReceiver.PipelineConfiguration, value))
                {
                    NextReceiver.PipelineConfiguration = value;
                }
            }
        }
    }

    /// <inheritdoc/>
    public override NamePool NamePool => PipelineConfigurationValue.Configuration.NamePool;

    /// <inheritdoc/>
    public override void Open() => NextReceiver.Open();

    /// <inheritdoc/>
    public override void Close() => NextReceiver.Close();

    /// <inheritdoc/>
    public override void StartDocument(int properties) => NextReceiver.StartDocument(properties);

    /// <inheritdoc/>
    public override void EndDocument() => NextReceiver.EndDocument();

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties) =>
        NextReceiver.StartElement(elemName, type, attributes, namespaces, location, properties);

    /// <inheritdoc/>
    public override void EndElement() => NextReceiver.EndElement();

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties) =>
        NextReceiver.Characters(chars, location, properties);

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties) =>
        NextReceiver.ProcessingInstruction(name, data, location, properties);

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties) =>
        NextReceiver.Comment(content, location, properties);

    /// <inheritdoc/>
    public override void SetUnparsedEntity(string name, string systemId, string? publicId) =>
        NextReceiver.SetUnparsedEntity(name, systemId, publicId);

    /// <inheritdoc/>
    public override void Append(IItem item, ILocation location, int properties) =>
        NextReceiver.Append(item, location, properties);

    /// <summary>Whether the next receiver keeps type annotations.</summary>
    public override bool UsesTypeAnnotations => NextReceiver.UsesTypeAnnotations;
}
