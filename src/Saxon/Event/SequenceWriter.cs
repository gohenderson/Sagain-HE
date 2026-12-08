// Ported from net/sf/saxon/event/SequenceWriter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Api;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Str;
using Saxon.Tree.Tiny;
using Saxon.Tree.Util;
using Saxon.Type;

namespace Saxon.Event;

/// <summary>
/// A receiver that turns its input into items and hands each one to <see cref="Write"/>:
/// tree events at the top level are built into a tree first.
/// </summary>
/// <remarks>
/// Trees are always tiny trees here: the Java's choice of tree model (<c>TreeModel</c>, and the
/// controller's builder) and mutable trees (the linked tree) come later.
/// </remarks>
public abstract class SequenceWriter(PipelineConfiguration pipe) : SequenceReceiver(pipe)
{
    private Builder? _builder;
    private int _level;

    /// <summary>Takes one item of the result.</summary>
    /// <param name="item">The item.</param>
    /// <exception cref="Trans.XPathException">The item can't be written.</exception>
    public abstract void Write(IItem item);

    /// <inheritdoc/>
    public override void StartDocument(int properties)
    {
        if (_builder is null)
        {
            CreateTree();
        }
        if (_level++ == 0)
        {
            _builder!.StartDocument(properties);
        }
    }

    /// <inheritdoc/>
    public override void SetUnparsedEntity(string name, string systemId, string? publicId) =>
        _builder?.SetUnparsedEntity(name, systemId, publicId);

    private void CreateTree()
    {
        var pipe = PipelineConfiguration;
        _builder = new TinyBuilder(pipe) { Durability = Durability.Temporary };
        _builder.PipelineConfiguration = pipe;
        _builder.SystemId = SystemId;
        _builder.BaseUri = SystemId;
        _builder.UseEventLocation = false;
        _builder.Open();
    }

    /// <inheritdoc/>
    public override void EndDocument()
    {
        if (--_level == 0)
        {
            _builder!.EndDocument();
            var doc = _builder.CurrentRoot!;
            // add the constructed document to the result sequence
            Append(doc, Loc.None, ReceiverOption.AllNamespaces);
            _builder = null;
            SystemId = null;
        }
        PreviousAtomic = false;
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        if (_builder is null)
        {
            CreateTree();
        }
        _builder!.StartElement(elemName, type, attributes, namespaces, location, properties);
        _level++;
        PreviousAtomic = false;
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
        _builder!.EndElement();
        if (--_level == 0)
        {
            _builder.Close();
            var element = _builder.CurrentRoot!;
            Append(element, Loc.None, ReceiverOption.AllNamespaces);
            _builder = null;
            SystemId = null;
        }
        PreviousAtomic = false;
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if (chars is null)
        {
            throw new ArgumentNullException(nameof(chars));
        }
        if (_level == 0)
        {
            Write(MakeOrphan(SaxonType.Text, null, chars));
        }
        else if (!chars.IsEmpty)
        {
            _builder!.Characters(chars, location, properties);
        }
        PreviousAtomic = false;
    }

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
        if (content is null)
        {
            throw new ArgumentNullException(nameof(content));
        }
        if (_level == 0)
        {
            Write(MakeOrphan(SaxonType.Comment, null, content));
        }
        else
        {
            _builder!.Comment(content, location, properties);
        }
        PreviousAtomic = false;
    }

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        if (data is null)
        {
            throw new ArgumentNullException(nameof(data));
        }
        if (_level == 0)
        {
            Write(MakeOrphan(SaxonType.ProcessingInstruction, new NoNamespaceName(name), data));
        }
        else
        {
            _builder!.ProcessingInstruction(name, data, location, properties);
        }
        PreviousAtomic = false;
    }

    private Orphan MakeOrphan(short kind, INodeName? name, UnicodeString value)
    {
        var o = new Orphan(Configuration);
        if (name is not null)
        {
            o.SetNodeName(name);
        }
        o.SetNodeKind(kind);
        o.SetStringValue(value.Tidy());
        return o;
    }

    /// <inheritdoc/>
    public override void Close()
    {
        PreviousAtomic = false;
        _builder?.Close();
    }

    /// <inheritdoc/>
    public override void Append(IItem item, ILocation location, int properties)
    {
        if (item is not null)
        {
            if (_level == 0)
            {
                Write(item);
                PreviousAtomic = false;
            }
            else
            {
                Decompose(item, location, properties);
            }
        }
    }

    /// <inheritdoc/>
    public override bool UsesTypeAnnotations => _builder is null || _builder.UsesTypeAnnotations;
}
