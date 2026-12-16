// Ported from net/sf/saxon/event/Sink.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;

namespace Sagain.Event;

/// <summary>A receiver that throws everything away.</summary>
internal class Sink(PipelineConfiguration pipe) : SequenceReceiver(pipe)
{
    /// <inheritdoc/>
    public override void Open()
    {
    }

    /// <inheritdoc/>
    public override void Close()
    {
    }

    /// <inheritdoc/>
    public override void StartDocument(int properties)
    {
    }

    /// <inheritdoc/>
    public override void EndDocument()
    {
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
    }

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
    }

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
    }

    /// <inheritdoc/>
    public override void Append(IItem item, ILocation location, int properties)
    {
    }

    /// <inheritdoc/>
    public override void SetUnparsedEntity(string name, string systemId, string? publicId)
    {
    }
}
