// Ported from net/sf/saxon/event/AbstractOutputter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;

namespace Sagain.Event;

/// <summary>The base of outputters: it spreads a whole start tag into separate events.</summary>
internal abstract class AbstractOutputter : IOutputter
{
    private PipelineConfiguration? _pipelineConfiguration;

    /// <inheritdoc/>
    public virtual PipelineConfiguration PipelineConfiguration
    {
        get => _pipelineConfiguration ?? throw new InvalidOperationException("The outputter has no pipeline configuration");
        set => _pipelineConfiguration = value;
    }

    /// <summary>The configuration.</summary>
    public Configuration Configuration => PipelineConfiguration.Configuration;

    /// <inheritdoc/>
    public virtual string? SystemId { get; set; }

    /// <inheritdoc/>
    public virtual void Open()
    {
    }

    /// <inheritdoc/>
    public abstract void StartDocument(int properties);

    /// <inheritdoc/>
    public abstract void EndDocument();

    /// <inheritdoc/>
    public virtual void SetUnparsedEntity(string name, string systemId, string? publicId)
    {
    }

    /// <inheritdoc/>
    public abstract void StartElement(INodeName elemName, ISchemaType typeCode, ILocation location, int properties);

    /// <inheritdoc/>
    public virtual void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes, NamespaceMap namespaces,
        ILocation location, int properties) =>
        SpreadStartElement(elemName, type, attributes, namespaces, location, properties, this);

    /// <summary>Writes a whole start tag as a start event, namespace and attribute events, and <c>StartContent</c>.</summary>
    /// <param name="elemName">The element's name.</param>
    /// <param name="type">Its type annotation.</param>
    /// <param name="attributes">Its attributes.</param>
    /// <param name="namespaces">Its namespaces.</param>
    /// <param name="location">Where it was made.</param>
    /// <param name="properties">Options (<see cref="ReceiverOption"/>).</param>
    /// <param name="output">Where to write the events.</param>
    protected static void SpreadStartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes, NamespaceMap namespaces,
        ILocation location, int properties, IOutputter output)
    {
        if (attributes is null)
        {
            throw new ArgumentNullException(nameof(attributes));
        }
        if (namespaces is null)
        {
            throw new ArgumentNullException(nameof(namespaces));
        }
        if (output is null)
        {
            throw new ArgumentNullException(nameof(output));
        }
        output.StartElement(elemName, type, location, properties);
        foreach (var ns in namespaces)
        {
            output.DeclareNamespace(ns.Prefix, ns.NamespaceUri, properties);
        }
        foreach (var att in attributes)
        {
            output.Attribute(att.NodeName, att.Type, att.Value, att.Location, att.Properties);
        }
        output.StartContent();
    }

    /// <inheritdoc/>
    /// <remarks>Java <c>namespace</c>, a C# keyword.</remarks>
    public abstract void DeclareNamespace(string prefix, NamespaceUri namespaceUri, int properties);

    /// <inheritdoc/>
    public virtual void Namespaces(INamespaceBindingSet bindings, int properties)
    {
        if (bindings is null)
        {
            throw new ArgumentNullException(nameof(bindings));
        }
        foreach (var nb in bindings)
        {
            DeclareNamespace(nb.Prefix, nb.NamespaceUri, properties);
        }
    }

    /// <inheritdoc/>
    public abstract void Attribute(INodeName attName, ISimpleType typeCode, string value, ILocation location, int properties);

    /// <inheritdoc/>
    public virtual void StartContent()
    {
    }

    /// <inheritdoc/>
    public abstract void EndElement();

    /// <inheritdoc/>
    public abstract void Characters(UnicodeString chars, ILocation location, int properties);

    /// <inheritdoc/>
    public abstract void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties);

    /// <inheritdoc/>
    public abstract void Comment(UnicodeString content, ILocation location, int properties);

    /// <inheritdoc/>
    public virtual void Append(IItem item, ILocation location, int properties) => throw new NotSupportedException();

    /// <inheritdoc/>
    public virtual void Append(IItem item) => Append(item, Loc.None, ReceiverOption.AllNamespaces);

    /// <inheritdoc/>
    public virtual IUniStringConsumer GetStringReceiver(bool asTextNode, ILocation loc) =>
        asTextNode
            ? new TextStringReceiver(this, loc)
            : new StringItemReceiver(this);

    // The Java's anonymous consumer for asTextNode: the string is written as characters.
    private sealed class TextStringReceiver(AbstractOutputter outputter, ILocation loc) : AbstractUniStringConsumer
    {
        private readonly UnicodeBuilder _buffer = new();

        public override IUniStringConsumer Accept(UnicodeString chars)
        {
            _buffer.Accept(chars);
            return this;
        }

        public override void Close() => outputter.Characters(_buffer.ToUnicodeString(), loc, ReceiverOption.None);
    }

    // The Java's anonymous consumer otherwise: the string is appended as an xs:string item.
    private sealed class StringItemReceiver(AbstractOutputter outputter) : AbstractUniStringConsumer
    {
        private readonly UnicodeBuilder _buffer = new();

        public override IUniStringConsumer Accept(UnicodeString chars)
        {
            _buffer.Accept(chars);
            return this;
        }

        public override void Close() => outputter.Append(new Value.StringValue(_buffer.ToUnicodeString()));
    }

    /// <inheritdoc/>
    public virtual void Close()
    {
    }

    /// <inheritdoc/>
    public virtual bool UsesTypeAnnotations => false;

    /// <inheritdoc/>
    public virtual bool HandlesAppend => true;
}
