// New in the port: SaxonCS's Saxon.Api.TreeModel, naming the engine's Sagain.Om.TreeModel kinds.
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Api;

/// <summary>The kind of tree to build for a document.</summary>
public enum TreeModel
{
    /// <summary>The linked tree (<see cref="Sagain.Om.TreeModel.LinkedTree"/>).</summary>
    LinkedTree,

    /// <summary>The tiny tree (<see cref="Sagain.Om.TreeModel.TinyTree"/>).</summary>
    TinyTree,

    /// <summary>The tiny tree, sharing repeated text and attribute values (<see cref="Sagain.Om.TreeModel.TinyTreeCondensed"/>).</summary>
    TinyTreeCondensed,

    /// <summary>Not given: the configuration's default tree model applies.</summary>
    Unspecified,
}

/// <summary>Maps <see cref="TreeModel"/> to and from the engine's tree models.</summary>
internal static class TreeModels
{
    /// <summary>The engine's tree model, or null for <see cref="TreeModel.Unspecified"/>.</summary>
    internal static Sagain.Om.TreeModel? ToEngine(this TreeModel model) => model switch
    {
        TreeModel.LinkedTree => Sagain.Om.TreeModel.LinkedTree,
        TreeModel.TinyTree => Sagain.Om.TreeModel.TinyTree,
        TreeModel.TinyTreeCondensed => Sagain.Om.TreeModel.TinyTreeCondensed,
        TreeModel.Unspecified => null,
        _ => throw new ArgumentOutOfRangeException(nameof(model), model, null),
    };

    /// <summary>The enum value for an engine tree model; an immutable linked tree is a linked tree.</summary>
    internal static TreeModel FromEngine(Sagain.Om.TreeModel? model) =>
        model is null ? TreeModel.Unspecified
        : model == Sagain.Om.TreeModel.TinyTree ? TreeModel.TinyTree
        : model == Sagain.Om.TreeModel.TinyTreeCondensed ? TreeModel.TinyTreeCondensed
        : model == Sagain.Om.TreeModel.LinkedTree || model == Sagain.Om.TreeModel.ImmutableLinkedTree ? TreeModel.LinkedTree
        : TreeModel.Unspecified;
}
