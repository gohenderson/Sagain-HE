// Ported from net/sf/saxon/event/TeeOutputter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;

namespace Sagain.Event;

/// <summary>Sends every event to two receivers.</summary>
internal class TeeOutputter : SequenceReceiver
{
    /// <summary>Makes the tee.</summary>
    /// <param name="seq1">The first receiver.</param>
    /// <param name="seq2">The second receiver.</param>
    public TeeOutputter(IReceiver seq1, IReceiver seq2)
        : base((seq1 ?? throw new ArgumentNullException(nameof(seq1))).PipelineConfiguration)
    {
        FirstDestination = seq1;
        SecondDestination = seq2 ?? throw new ArgumentNullException(nameof(seq2));
    }

    /// <summary>The first receiver.</summary>
    protected IReceiver FirstDestination { get; set; }

    /// <summary>The second receiver.</summary>
    protected IReceiver SecondDestination { get; set; }

    /// <inheritdoc/>
    public override void SetUnparsedEntity(string name, string systemId, string? publicId)
    {
        FirstDestination.SetUnparsedEntity(name, systemId, publicId);
        SecondDestination.SetUnparsedEntity(name, systemId, publicId);
    }

    /// <inheritdoc/>
    public override void Append(IItem item, ILocation location, int properties)
    {
        FirstDestination.Append(item, location, properties);
        SecondDestination.Append(item, location, properties);
    }

    /// <inheritdoc/>
    public override void Open()
    {
        base.Open();
        FirstDestination.Open();
        SecondDestination.Open();
    }

    /// <inheritdoc/>
    public override void StartDocument(int properties)
    {
        FirstDestination.StartDocument(properties);
        SecondDestination.StartDocument(properties);
    }

    /// <inheritdoc/>
    public override void EndDocument()
    {
        FirstDestination.EndDocument();
        SecondDestination.EndDocument();
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        FirstDestination.StartElement(elemName, type, attributes, namespaces, location, properties);
        SecondDestination.StartElement(elemName, type, attributes, namespaces, location, properties);
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
        FirstDestination.EndElement();
        SecondDestination.EndElement();
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        FirstDestination.Characters(chars, location, properties);
        SecondDestination.Characters(chars, location, properties);
    }

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        FirstDestination.ProcessingInstruction(name, data, location, properties);
        SecondDestination.ProcessingInstruction(name, data, location, properties);
    }

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
        FirstDestination.Comment(content, location, properties);
        SecondDestination.Comment(content, location, properties);
    }

    /// <inheritdoc/>
    public override void Close()
    {
        FirstDestination.Close();
        SecondDestination.Close();
    }

    /// <inheritdoc/>
    public override bool UsesTypeAnnotations => FirstDestination.UsesTypeAnnotations || SecondDestination.UsesTypeAnnotations;
}
