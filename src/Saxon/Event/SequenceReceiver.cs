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
/// JNodes (XPath 4.0's nodes in JSON trees) aren't ported, so <see cref="Decompose"/> passes
/// over one, where the Java appends its content.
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

    /// <summary>Appends each item of each member of an array.</summary>
    /// <param name="array">The array.</param>
    /// <param name="location">The location, for diagnostics.</param>
    /// <param name="copyNamespaces">The options for copying elements.</param>
    protected void Flatten(Ma.Arrays.ArrayItem array, ILocation location, int copyNamespaces)
    {
        if (array is null)
        {
            throw new ArgumentNullException(nameof(array));
        }
        foreach (var member in array.Members())
        {
            SequenceTool.Supply(member.Iterate(), it => Append(it, location, copyNamespaces));
        }
    }

    /// <summary>
    /// Turns an item into events: an atomic value into text (with a space between adjacent
    /// atomic values), an array into its members' items, and a node into the events that copy it.
    /// </summary>
    /// <param name="item">The item, or null.</param>
    /// <param name="location">The location, for diagnostics.</param>
    /// <param name="copyNamespaces">The options for copying elements.</param>
    /// <exception cref="Trans.XPathException">The item is a map or function, or a free-standing
    /// attribute or namespace node.</exception>
    protected void Decompose(IItem? item, ILocation location, int copyNamespaces)
    {
        if (item is null)
        {
            return;
        }
        switch (item.Genre)
        {
            case Genre.Atomic:
            case Genre.External:
                if (PreviousAtomic)
                {
                    Characters(StringConstants.SingleSpace, location, ReceiverOption.None);
                }
                Characters(item.UnicodeStringValue, location, ReceiverOption.None);
                PreviousAtomic = true;
                break;
            case Genre.Array:
                Flatten((Ma.Arrays.ArrayItem)item, location, copyNamespaces);
                break;
            case Genre.Map:
            case Genre.Function:
                var thing = item is Ma.Map.MapItem ? "map" : "function item";
                var errorCode = ErrorCodeForDecomposingFunctionItems;
                if (errorCode.StartsWith("SENR", StringComparison.Ordinal))
                {
                    throw new Trans.XPathException("Cannot serialize a " + thing + " using this output method", errorCode, location);
                }
                throw new Trans.XPathException("Cannot add a " + thing + " to an XDM node tree", errorCode, location);
            case Genre.XNode:
                var node = (INodeInfo)item;
                var kind = node.NodeKind;
                if (node is Tree.Util.Orphan { IsDisableOutputEscaping: true })
                {
                    Characters(item.UnicodeStringValue, location, ReceiverOption.DisableEscaping);
                    PreviousAtomic = false;
                }
                else if (kind == SaxonType.Document)
                {
                    StartDocument(ReceiverOption.None); // so that namespaces or attributes in the content are caught
                    var children = node.IterateChildAxis(null);
                    for (var child = children.Next(); child is not null; child = children.Next())
                    {
                        Append(child, location, copyNamespaces);
                    }
                    PreviousAtomic = false;
                    EndDocument();
                }
                else if (kind is SaxonType.Attribute or SaxonType.Namespace)
                {
                    var description = kind == SaxonType.Attribute ? "attribute" : "namespace";
                    throw new Trans.XPathException("Sequence normalization: Cannot process free-standing "
                        + description + " node (" + node.DisplayName + ")", "SENR0001", location);
                }
                else
                {
                    var copyOptions = CopyOptions.TypeAnnotations;
                    if (ReceiverOption.Contains(copyNamespaces, ReceiverOption.AllNamespaces))
                    {
                        copyOptions |= CopyOptions.AllNamespaces;
                    }
                    node.Copy(this, copyOptions, location);
                    PreviousAtomic = false;
                }
                break;
            default:
                break;
        }
    }

    /// <summary>
    /// The error code for a map or function item that can't be turned into events: XTDE0450 in
    /// XSLT, XQTY0105 otherwise.
    /// </summary>
    protected virtual string ErrorCodeForDecomposingFunctionItems =>
        PipelineConfigurationValue.IsXslt ? "XTDE0450" : "XQTY0105";
}
