// Ported from net/sf/saxon/event/SequenceReceiver.java (in part) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Api;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Str;
using Saxon.Type;

namespace Saxon.Event;

/// <summary>
/// A receiver that takes items as well as tree events. (Java <c>SequenceReceiver</c>.)
/// </summary>
/// <remarks>
/// Not yet ported: <c>decompose</c> and <c>flatten</c>, which turn an item into tree events
/// (they need arrays, maps, JNodes and orphan nodes, which come later).
/// </remarks>
public abstract class SequenceReceiver : IReceiver
{
    /// <summary>A receiver for a pipeline.</summary>
    /// <param name="pipe">The pipeline.</param>
    protected SequenceReceiver(PipelineConfiguration pipe)
    {
        PipelineConfigurationValue = pipe;
    }

    /// <summary>Whether the last thing appended was an atomic value (so the next needs a space before it).</summary>
    protected bool PreviousAtomic { get; set; }

    /// <summary>The pipeline, as a field the subclasses can set without side effects.</summary>
    protected PipelineConfiguration PipelineConfigurationValue { get; set; }

    /// <summary>The system identifier, as a field the subclasses can set without side effects.</summary>
    protected string? SystemIdValue { get; set; }

    /// <inheritdoc/>
    public virtual PipelineConfiguration PipelineConfiguration
    {
        get => PipelineConfigurationValue;
        set => PipelineConfigurationValue = value;
    }

    /// <summary>The configuration.</summary>
    public Configuration Configuration => PipelineConfigurationValue.Configuration;

    /// <inheritdoc/>
    public virtual string? SystemId
    {
        get => SystemIdValue;
        set => SystemIdValue = value;
    }

    /// <summary>Does nothing: unparsed entities are ignored unless a subclass keeps them.</summary>
    /// <param name="name">The entity's name.</param>
    /// <param name="systemId">Its system identifier.</param>
    /// <param name="publicId">Its public identifier.</param>
    public virtual void SetUnparsedEntity(string name, string systemId, string? publicId)
    {
    }

    /// <summary>Starts the stream.</summary>
    public virtual void Open() => PreviousAtomic = false;

    /// <inheritdoc/>
    public abstract void Append(IItem item, ILocation location, int properties);

    /// <inheritdoc/>
    public virtual void Append(IItem item) => Append(item, Loc.None, ReceiverOption.AllNamespaces);

    /// <summary>The name pool.</summary>
    public virtual NamePool NamePool => PipelineConfigurationValue.Configuration.NamePool;

    /// <summary>True: a sequence receiver takes items.</summary>
    public virtual bool HandlesAppend => true;

    /// <summary>False, unless a subclass says otherwise.</summary>
    public virtual bool UsesTypeAnnotations => false;

    /// <inheritdoc/>
    public abstract void StartDocument(int properties);

    /// <inheritdoc/>
    public abstract void EndDocument();

    /// <inheritdoc/>
    public abstract void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties);

    /// <inheritdoc/>
    public abstract void EndElement();

    /// <inheritdoc/>
    public abstract void Characters(UnicodeString chars, ILocation location, int properties);

    /// <inheritdoc/>
    public abstract void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties);

    /// <inheritdoc/>
    public abstract void Comment(UnicodeString content, ILocation location, int properties);

    /// <inheritdoc/>
    public abstract void Close();
}
