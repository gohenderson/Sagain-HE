// Ported from net/sf/saxon/om/TreeModel.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Tree.Linked;
using Sagain.Tree.Tiny;

namespace Sagain.Om;

/// <summary>
/// A kind of tree to build documents as: the tiny tree (the default), the condensed tiny tree,
/// or the linked tree (mutable or not). (Java <c>TreeModel</c>.)
/// </summary>
internal abstract class TreeModel
{
    /// <summary>The tiny tree (Java <c>TINY_TREE</c>).</summary>
    public static TreeModel TinyTree { get; } = new TinyTreeModel();

    /// <summary>The tiny tree, sharing repeated text and attribute values (Java <c>TINY_TREE_CONDENSED</c>).</summary>
    public static TreeModel TinyTreeCondensed { get; } = new TinyTreeCondensedModel();

    /// <summary>The linked tree, which can be changed in place (Java <c>LINKED_TREE</c>).</summary>
    public static TreeModel LinkedTree { get; } = new LinkedTreeModel(true);

    /// <summary>The linked tree, not to be changed (Java <c>IMMUTABLE_LINKED_TREE</c>).</summary>
    public static TreeModel ImmutableLinkedTree { get; } = new LinkedTreeModel(false);

    /// <summary>Makes a builder for a tree of this kind.</summary>
    /// <param name="pipe">The pipeline.</param>
    public abstract Builder MakeBuilder(PipelineConfiguration pipe);

    /// <summary>The model's constant in <see cref="Builder"/>, such as <see cref="Builder.TinyTreeModel"/>.</summary>
    public virtual int SymbolicValue => Builder.UnspecifiedTreeModel;

    /// <summary>The tree model with a constant of <see cref="Builder"/>.</summary>
    /// <param name="symbolicValue">The constant.</param>
    /// <exception cref="ArgumentException">There is no such model.</exception>
    public static TreeModel GetTreeModel(int symbolicValue) => symbolicValue switch
    {
        Builder.TinyTreeModel => TinyTree,
        Builder.TinyTreeCondensedModel => TinyTreeCondensed,
        Builder.LinkedTreeModel => LinkedTree,
        _ => throw new ArgumentException("tree model " + symbolicValue, nameof(symbolicValue)),
    };

    /// <summary>Whether trees of this kind can be changed in place.</summary>
    public virtual bool IsMutable => false;

    /// <summary>Whether trees of this kind can hold schema type annotations.</summary>
    public virtual bool IsSchemaAware => false;

    /// <summary>The model's name.</summary>
    public virtual string Name => ToString() ?? "";

    /// <summary>The tiny tree (Java <c>TinyTree</c>, the name of the property here).</summary>
    private sealed class TinyTreeModel : TreeModel
    {
        public override Builder MakeBuilder(PipelineConfiguration pipe) =>
            new TinyBuilder(pipe) { Statistics = pipe.Configuration.TreeStatistics.SourceDocumentStatistics };

        public override int SymbolicValue => Builder.TinyTreeModel;

        public override bool IsSchemaAware => true;

        public override string Name => "TinyTree";
    }

    /// <summary>The condensed tiny tree (Java <c>TinyTreeCondensed</c>, the name of the property here).</summary>
    private sealed class TinyTreeCondensedModel : TreeModel
    {
        public override Builder MakeBuilder(PipelineConfiguration pipe) =>
            new TinyBuilderCondensed(pipe) { Statistics = pipe.Configuration.TreeStatistics.SourceDocumentStatistics };

        public override int SymbolicValue => Builder.TinyTreeCondensedModel;

        public override bool IsSchemaAware => true;

        public override string Name => "TinyTreeCondensed";
    }

    /// <summary>The linked tree (Java <c>LinkedTree</c>, the name of the property here).</summary>
    private sealed class LinkedTreeModel(bool mutable) : TreeModel
    {
        public override Builder MakeBuilder(PipelineConfiguration pipe) =>
            new LinkedTreeBuilder(pipe, mutable ? Durability.Mutable : Durability.Lasting);

        public override int SymbolicValue => Builder.LinkedTreeModel;

        public override bool IsSchemaAware => true;

        public override string Name => "LinkedTree";

        public override bool IsMutable => mutable;
    }
}
