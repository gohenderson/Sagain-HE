// Ported from net/sf/saxon/event/Builder.java (Saxon-HE 13.1).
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
/// A receiver that builds a tree from the events it's given; each tree model has its own.
/// After the events, <see cref="CurrentRoot"/> is the root of the tree. (Java <c>Builder</c>.)
/// </summary>
/// <remarks>
/// The Java's constants for tree models are here for the code that chooses a model, with "Model"
/// added to their names (<c>TINY_TREE</c> is <see cref="TinyTreeModel"/>) so that they don't hide
/// the classes of those names in subclasses.
/// </remarks>
internal abstract class Builder : IReceiver
{
    /// <summary>No tree model chosen.</summary>
    public const int UnspecifiedTreeModel = -1;

    /// <summary>The linked tree.</summary>
    public const int LinkedTreeModel = 0;

    /// <summary>The tiny tree.</summary>
    public const int TinyTreeModel = 1;

    /// <summary>The tiny tree, with repeated text values shared.</summary>
    public const int TinyTreeCondensedModel = 2;

    /// <summary>A JDOM tree (Java only).</summary>
    public const int JdomTreeModel = 3;

    /// <summary>A JDOM2 tree (Java only).</summary>
    public const int Jdom2TreeModel = 4;

    /// <summary>An Axiom tree (Java only).</summary>
    public const int AxiomTreeModel = 5;

    /// <summary>A Domino tree (Saxon-EE).</summary>
    public const int DominoTreeModel = 6;

    private PipelineConfiguration _pipe;

    /// <summary>A builder for a pipeline.</summary>
    /// <param name="pipe">The pipeline.</param>
    protected Builder(PipelineConfiguration pipe)
    {
        _pipe = pipe ?? throw new ArgumentNullException(nameof(pipe));
        Config = pipe.Configuration;
        LineNumbering = Config.LineNumbering;
        NamePool = Config.NamePool;
    }

    /// <summary>The configuration.</summary>
    protected Configuration Config { get; private set; }

    /// <summary>The name pool.</summary>
    protected NamePool NamePool { get; private set; }

    /// <summary>The base URI of the tree, if known.</summary>
    public string? BaseUri { get; set; }

    /// <summary>Whether every node so far has the same base URI.</summary>
    protected bool UniformBaseUri { get; set; } = true;

    /// <summary>The root of the tree built (or being built), or null before it starts.</summary>
    public virtual INodeInfo? CurrentRoot { get; protected set; }

    /// <summary>Whether line and column numbers are kept for nodes.</summary>
    public bool LineNumbering { get; set; }

    /// <summary>
    /// Whether the system identifier of each event's location is kept for its node (rather
    /// than the builder's own); true by default (Java <c>isUseEventLocation</c>).
    /// </summary>
    public bool UseEventLocation { get; set; } = true;

    /// <summary>How long the tree is expected to last; <see cref="Om.Durability.Lasting"/> by default.</summary>
    public virtual Durability Durability { get; set; } = Durability.Lasting;

    /// <summary>Whether the tree has been started.</summary>
    protected bool Started { get; set; }

    /// <summary>Whether <see cref="Open"/> has been called.</summary>
    protected bool Opened { get; set; }

    /// <summary>
    /// Whether to log what tree is built, how long it took and (for a tiny tree) its size, as
    /// the command line's <c>-t</c> option asks. (Java <c>setTiming</c> and <c>isTiming</c>.)
    /// </summary>
    public bool IsTiming { get; set; }

    private long _startTime;

    /// <summary>The pipeline; setting it takes the configuration and name pool from it.</summary>
    public PipelineConfiguration PipelineConfiguration
    {
        get => _pipe;
        set
        {
            _pipe = value ?? throw new ArgumentNullException(nameof(value));
            Config = value.Configuration;
            LineNumbering = LineNumbering || Config.LineNumbering;
            NamePool = Config.NamePool;
        }
    }

    /// <summary>The configuration.</summary>
    public Configuration Configuration => Config;

    /// <summary>The system identifier (URI) of the document being built.</summary>
    public virtual string? SystemId { get; set; }

    /// <summary>
    /// A monitor to put in front of this builder to find the nodes it makes, or null if this
    /// tree model has none.
    /// </summary>
    public virtual BuilderMonitor? GetBuilderMonitor() => null;

    /// <summary>A name for the kind of tree built, for messages.</summary>
    protected virtual string TreeKind => GetType().Name;

    /// <summary>Starts building.</summary>
    public virtual void Open()
    {
        if (IsTiming && !Opened)
        {
            var sysId = SystemId ?? "(unknown systemId)";
            Configuration.Logger.LogInfo("Building " + TreeKind + " tree for " + sysId);
            _startTime = Trans.Timer.NanoTime();
        }
        Opened = true;
    }

    /// <summary>Ends building.</summary>
    public virtual void Close()
    {
        if (IsTiming && Opened)
        {
            var endTime = Trans.Timer.NanoTime();
            var logger = Configuration.Logger;
            logger.LogInfo("Tree built in " + Trans.Timer.ShowExecutionTimeNano(endTime - _startTime));
            if (CurrentRoot is Tree.Tiny.TinyDocumentImpl tinyDoc)
            {
                tinyDoc.ShowSize(logger);
            }
            _startTime = endTime;
        }
        Opened = false;
    }

    /// <summary>True: a builder keeps type annotations.</summary>
    public virtual bool UsesTypeAnnotations => true;

    /// <summary>False: a builder takes no items.</summary>
    public virtual bool HandlesAppend => false;

    /// <summary>Clears the builder so it can build another tree.</summary>
    public virtual void Reset()
    {
        SystemId = null;
        BaseUri = null;
        CurrentRoot = null;
        LineNumbering = false;
        Started = false;
        IsTiming = false;
        Opened = false;
    }

    /// <summary>Throws: a builder takes no items.</summary>
    /// <param name="item">The item.</param>
    /// <param name="location">Where it came from.</param>
    /// <param name="properties">Options.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
    public virtual void Append(IItem item, ILocation location, int properties) =>
        ReceiverDefaults.Append(this, item, location, properties);

    /// <inheritdoc/>
    public void Append(IItem item) => ReceiverDefaults.Append(this, item);

    /// <inheritdoc/>
    public abstract void StartDocument(int properties);

    /// <inheritdoc/>
    public abstract void EndDocument();

    /// <inheritdoc/>
    public abstract void SetUnparsedEntity(string name, string systemId, string? publicId);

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
}
