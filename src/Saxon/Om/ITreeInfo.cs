// Ported from net/sf/saxon/om/TreeInfo.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Om;

/// <summary>
/// What's known about a whole tree (usually a document) rather than about each node: its
/// root, its document number, IDs and unparsed entities. (Java <c>TreeInfo</c>.)
/// </summary>
/// <remarks>
/// The Java's defaults, which implementations write out (.NET Framework has no default
/// interface methods): <see cref="IsTyped"/> and <see cref="IsMutable"/> are false, and
/// <see cref="Durability"/> is <see cref="Om.Durability.Mutable"/> for a mutable tree and
/// <see cref="Om.Durability.Lasting"/> otherwise.
/// </remarks>
public interface ITreeInfo
{
    /// <summary>The root node: usually a document node, but any parentless node can be a root.</summary>
    INodeInfo RootNode { get; }

    /// <summary>The configuration the tree belongs to.</summary>
    Configuration Configuration { get; }

    /// <summary>
    /// A number that identifies the tree within its configuration, and orders nodes in
    /// different trees.
    /// </summary>
    long DocumentNumber { get; }

    /// <summary>Whether the tree may hold type annotations other than xs:untyped and xs:untypedAtomic.</summary>
    bool IsTyped { get; }

    /// <summary>Whether the tree's names have fingerprints in the configuration's name pool.</summary>
    bool IsFingerprinted { get; }

    /// <summary>Whether the tree can be changed (by XQuery Update).</summary>
    bool IsMutable { get; }

    /// <summary>
    /// The element with a given ID (an attribute of type xs:ID, or xml:id), or null if there's
    /// none.
    /// </summary>
    /// <param name="id">The ID.</param>
    /// <param name="getParent">
    /// True to return the parent of an element whose content is the ID (for an element of type
    /// xs:ID), false to return that element.
    /// </param>
    INodeInfo? SelectId(string id, bool getParent);

    /// <summary>The names of the unparsed entities the document declares.</summary>
    IEnumerable<string> GetUnparsedEntityNames();

    /// <summary>
    /// An unparsed entity's system identifier (its absolute URI) and public identifier ("" if
    /// it has none), or null if the document declares no entity of that name.
    /// </summary>
    /// <param name="name">The entity's name.</param>
    IReadOnlyList<string>? GetUnparsedEntity(string name);

    /// <summary>Keeps a value with the tree under a key, for the application's own use.</summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value (may be null).</param>
    void SetUserData(string key, object? value);

    /// <summary>The value kept under a key by <see cref="SetUserData"/>, or null.</summary>
    /// <param name="key">The key.</param>
    object? GetUserData(string key);

    /// <summary>How long the tree's nodes are expected to last.</summary>
    Durability Durability { get; }

    /// <summary>
    /// The space-stripping rule applied while the tree was built, so that it isn't applied
    /// twice: <see cref="NoElementsSpaceStrippingRule"/> unless set.
    /// (Java <c>get/setSpaceStrippingRule</c>.)
    /// </summary>
    ISpaceStrippingRule SpaceStrippingRule { get; set; }
}
