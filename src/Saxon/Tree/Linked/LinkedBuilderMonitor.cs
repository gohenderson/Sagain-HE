// Ported from net/sf/saxon/tree/linked/LinkedBuilderMonitor.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;

namespace Sagain.Tree.Linked;

/// <summary>
/// Sits in front of a <see cref="LinkedTreeBuilder"/> to find the node made by the next event
/// of a kind. (Java <c>LinkedBuilderMonitor</c>.)
/// </summary>
internal class LinkedBuilderMonitor : BuilderMonitor
{
    private readonly LinkedTreeBuilder _builder;
    private int _mark = -1;
    private INodeInfo? _markedNode;

    /// <summary>A monitor in front of a builder.</summary>
    /// <param name="builder">The builder.</param>
    public LinkedBuilderMonitor(LinkedTreeBuilder builder)
        : base(builder)
    {
        _builder = builder;
    }

    /// <inheritdoc/>
    public override void MarkNextNode(int nodeKind) => _mark = nodeKind;

    /// <inheritdoc/>
    public override void StartDocument(int properties)
    {
        base.StartDocument(properties);
        if (_mark == SaxonType.Document)
        {
            _markedNode = _builder.CurrentParentNode;
        }
        _mark = -1;
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        base.StartElement(elemName, type, attributes, namespaces, location, properties);
        if (_mark == SaxonType.Element)
        {
            _markedNode = _builder.CurrentParentNode;
        }
        _mark = -1;
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        base.Characters(chars, location, properties);
        if (_mark == SaxonType.Text)
        {
            _markedNode = _builder.CurrentLeafNode;
        }
        _mark = -1;
    }

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
        base.Comment(content, location, properties);
        if (_mark == SaxonType.Comment)
        {
            _markedNode = _builder.CurrentLeafNode;
        }
        _mark = -1;
    }

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        base.ProcessingInstruction(name, data, location, properties);
        if (_mark == SaxonType.ProcessingInstruction)
        {
            _markedNode = _builder.CurrentLeafNode;
        }
        _mark = -1;
    }

    /// <inheritdoc/>
    public override INodeInfo? MarkedNode => _markedNode;
}
