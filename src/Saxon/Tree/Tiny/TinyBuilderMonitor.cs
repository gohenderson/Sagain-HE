// Ported from net/sf/saxon/tree/tiny/TinyBuilderMonitor.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;

namespace Sagain.Tree.Tiny;

/// <summary>
/// Sits in front of a <see cref="TinyBuilder"/> and remembers the node made by the next event of
/// a given kind.
/// </summary>
/// <remarks>
/// Java's version also has fields for a marked attribute or namespace that are never set; they
/// are left out.
/// </remarks>
internal class TinyBuilderMonitor : BuilderMonitor
{
    private readonly TinyBuilder _builder;
    private int _mark = -1;
    private int _markedNodeNr = -1;

    /// <summary>Creates a monitor in front of a builder.</summary>
    /// <param name="builder">The builder.</param>
    public TinyBuilderMonitor(TinyBuilder builder)
        : base(builder)
    {
        _builder = builder;
    }

    private int NextNodeNumber => _builder.Tree!.NumberOfNodes;

    /// <inheritdoc/>
    public override void MarkNextNode(int nodeKind) => _mark = nodeKind;

    /// <inheritdoc/>
    public override void StartDocument(int properties)
    {
        Mark(SaxonType.Document);
        base.StartDocument(properties);
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        Mark(SaxonType.Element);
        base.StartElement(elemName, type, attributes, namespaces, location, properties);
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        Mark(SaxonType.Text);
        base.Characters(chars, location, properties);
    }

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
        Mark(SaxonType.Comment);
        base.Comment(content, location, properties);
    }

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        Mark(SaxonType.ProcessingInstruction);
        base.ProcessingInstruction(name, data, location, properties);
    }

    private void Mark(int kind)
    {
        if (_mark == kind)
        {
            _markedNodeNr = NextNodeNumber;
        }

        _mark = -1;
    }

    /// <inheritdoc/>
    public override INodeInfo? MarkedNode => _markedNodeNr != -1 ? _builder.Tree!.GetNode(_markedNodeNr) : null;
}
