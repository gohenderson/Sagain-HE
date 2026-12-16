// Ported from net/sf/saxon/s9api/XdmDestination.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Om;
using Sagain.Serialize;

namespace Sagain.Api;

/// <summary>A destination that builds a tree, whose document node <see cref="XdmNode"/> gives afterwards.</summary>
public class XdmDestination : AbstractDestination
{
    private Builder? _builder;

    /// <summary>A destination that builds a tiny tree.</summary>
    public XdmDestination()
    {
    }

    /// <summary>The base URI of the tree's document node, which must be absolute; or null.</summary>
    /// <exception cref="ArgumentException">The URI isn't absolute.</exception>
    public Uri? BaseUri
    {
        get => DestinationBaseUri;
        set
        {
            if (value is not null && !value.IsAbsoluteUri)
            {
                throw new ArgumentException("Supplied base URI must be absolute");
            }
            DestinationBaseUri = value;
        }
    }

    /// <summary>The kind of tree to build; the tiny tree by default. <see cref="Api.TreeModel.Unspecified"/>
    /// is the tiny tree too.</summary>
    public TreeModel TreeModel
    {
        get => TreeModels.FromEngine(UnderlyingTreeModel);
        set => UnderlyingTreeModel = value.ToEngine();
    }

    /// <summary>The engine's tree model to build, or null for the tiny tree.</summary>
    internal Sagain.Om.TreeModel? UnderlyingTreeModel { get; set; } = Sagain.Om.TreeModel.TinyTree;

    /// <inheritdoc/>
    internal override IReceiver GetReceiver(PipelineConfiguration pipe, SerializationProperties properties)
    {
        if (pipe is null)
        {
            throw new ArgumentNullException(nameof(pipe));
        }
        if (properties is null)
        {
            throw new ArgumentNullException(nameof(properties));
        }
        // The Java falls back to the pipeline's parse options' tree model, which the port
        // doesn't have, and then to the tiny tree.
        var model = UnderlyingTreeModel ?? Sagain.Om.TreeModel.TinyTree;
        _builder = model.MakeBuilder(pipe);
        var systemId = BaseUri is null ? null : BaseUri.IsAbsoluteUri ? BaseUri.AbsoluteUri : BaseUri.OriginalString;
        if (systemId is not null)
        {
            _builder.UseEventLocation = false;
            _builder.BaseUri = systemId;
        }
        var sn = properties.MakeSequenceNormalizer(_builder);
        sn.SystemId = systemId;
        sn.OnClose(Helper.Listeners);
        return sn;
    }

    /// <summary>Does nothing.</summary>
    public override void Close()
    {
    }

    /// <summary>The document node of the tree that was built, or null if there's none.</summary>
    /// <exception cref="InvalidOperationException">Nothing has been built yet.</exception>
    public XdmNode? XdmNode
    {
        get
        {
            if (_builder is null)
            {
                throw new InvalidOperationException("The document has not yet been built");
            }
            var node = _builder.CurrentRoot;
            return node is null ? null : (XdmNode)XdmValue.Wrap(node);
        }
    }

    /// <summary>Forgets the tree, so the destination can be used again.</summary>
    public void Reset() => _builder = null;

    /// <summary>The base URI of the result: <see cref="AbstractDestination.DestinationBaseUri"/>.</summary>
#pragma warning disable IDE1006, CA1024 // Named as in SaxonCS
    public Uri? getDestinationBaseURI() => DestinationBaseUri;

    /// <summary>Sets the base URI of the result: <see cref="AbstractDestination.DestinationBaseUri"/>.</summary>
    /// <param name="uri">The URI.</param>
    public void setDestinationBaseURI(Uri? uri) => DestinationBaseUri = uri;
#pragma warning restore IDE1006, CA1024
}
