// Ported from net/sf/saxon/event/TreeReceiver.java (Saxon-HE 13.1).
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
/// A bridge between a <see cref="SequenceReceiver"/>, which takes events for building any kind
/// of sequence, and an ordinary <see cref="IReceiver"/>, which takes only the events that build
/// a tree. It turns each appended item into tree events; all other events pass through.
/// </summary>
/// <remarks>
/// <para>Adjacent atomic values appended become one text node, their strings separated by a
/// single space. A document node appended becomes its children; a document node inside one is
/// passed over, but still stops attribute and namespace nodes being added at that level.</para>
/// <para>The Java checks for a null next receiver in <c>setSystemId</c>,
/// <c>setPipelineConfiguration</c>, <c>open</c> and <c>close</c>, but its constructor has
/// already used it; here the constructor rejects null.</para>
/// </remarks>
internal class TreeReceiver : SequenceReceiver
{
    private int _level;

    // The events can include startElement/endElement pairs or startDocument/endDocument pairs
    // at any level. A startDocument/endDocument pair is ignored except at the outermost level,
    // except that a namespace or attribute node can't be sent at a document level.
    private bool[] _isDocumentLevel = new bool[20];

    /// <summary>Creates a receiver that passes tree events to another.</summary>
    /// <param name="nextInChain">The receiver that gets the tree events.</param>
    public TreeReceiver(IReceiver nextInChain)
        : base((nextInChain ?? throw new ArgumentNullException(nameof(nextInChain))).PipelineConfiguration)
    {
        NextReceiver = nextInChain;
        PreviousAtomic = false;
        PipelineConfiguration = nextInChain.PipelineConfiguration;
    }

    /// <summary>The receiver that gets the tree events.</summary>
    public IReceiver NextReceiver { get; }

    /// <summary>The system identifier, passed on to the next receiver when it changes.</summary>
    public override string? SystemId
    {
        get => SystemIdValue;
        set
        {
            if (value is not null && value != SystemIdValue)
            {
                SystemIdValue = value;
                NextReceiver.SystemId = value;
            }
        }
    }

    /// <summary>The pipeline, passed on to the next receiver when it changes.</summary>
    public override PipelineConfiguration PipelineConfiguration
    {
        get => PipelineConfigurationValue;
        set
        {
            if (PipelineConfigurationValue != value)
            {
                PipelineConfigurationValue = value;
                NextReceiver.PipelineConfiguration = value;
            }
        }
    }

    /// <summary>Starts the stream.</summary>
    public override void Open()
    {
        NextReceiver.Open();
        PreviousAtomic = false;
    }

    /// <summary>Ends the stream.</summary>
    public override void Close()
    {
        NextReceiver.Close();
        PreviousAtomic = false;
    }

    /// <summary>Starts a document node: passed on only at the outermost level.</summary>
    /// <param name="properties">The <see cref="ReceiverOption"/> flags.</param>
    public override void StartDocument(int properties)
    {
        if (_level == 0)
        {
            NextReceiver.StartDocument(properties);
        }
        if (_isDocumentLevel.Length - 1 < _level)
        {
            Array.Resize(ref _isDocumentLevel, _level * 2);
        }
        _isDocumentLevel[_level++] = true;
    }

    /// <summary>Ends a document node: passed on only at the outermost level.</summary>
    public override void EndDocument()
    {
        _level--;
        if (_level == 0)
        {
            NextReceiver.EndDocument();
        }
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        NextReceiver.StartElement(elemName, type, attributes, namespaces, location, properties);
        PreviousAtomic = false;
        if (_isDocumentLevel.Length - 1 < _level)
        {
            Array.Resize(ref _isDocumentLevel, _level * 2);
        }
        _isDocumentLevel[_level++] = false;
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
        NextReceiver.EndElement();
        PreviousAtomic = false;
        _level--;
    }

    /// <summary>Passes on text, unless it is empty.</summary>
    /// <param name="chars">The text.</param>
    /// <param name="location">The location, for diagnostics.</param>
    /// <param name="properties">The <see cref="ReceiverOption"/> flags.</param>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if (chars is null)
        {
            throw new ArgumentNullException(nameof(chars));
        }
        if (!chars.IsEmpty)
        {
            NextReceiver.Characters(chars, location, properties);
        }
        PreviousAtomic = false;
    }

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        NextReceiver.ProcessingInstruction(name, data, location, properties);
        PreviousAtomic = false;
    }

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
        NextReceiver.Comment(content, location, properties);
        PreviousAtomic = false;
    }

    /// <summary>Passes the unparsed entity on.</summary>
    /// <param name="name">The entity's name.</param>
    /// <param name="systemId">Its system identifier.</param>
    /// <param name="publicId">Its public identifier.</param>
    public override void SetUnparsedEntity(string name, string systemId, string? publicId) =>
        NextReceiver.SetUnparsedEntity(name, systemId, publicId);

    /// <summary>Turns an item into tree events (<see cref="SequenceReceiver.Decompose"/>).</summary>
    /// <param name="item">The item.</param>
    /// <param name="location">The location, for diagnostics.</param>
    /// <param name="properties">The options for copying elements.</param>
    public override void Append(IItem item, ILocation location, int properties) =>
        Decompose(item, location, properties);

    /// <summary>Whether the next receiver uses type annotations.</summary>
    public override bool UsesTypeAnnotations => NextReceiver.UsesTypeAnnotations;
}
