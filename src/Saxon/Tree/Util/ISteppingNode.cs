// Ported from net/sf/saxon/tree/util/SteppingNode.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Tree.Util;

/// <summary>
/// A node that can step to its parent, siblings and first child directly, which lets
/// <see cref="SteppingNavigator"/> walk the descendants without axis iterators. (Java
/// <c>SteppingNode</c>.)
/// </summary>
internal interface ISteppingNode : INodeInfo
{
    /// <summary>The parent, or null for the root.</summary>
    new ISteppingNode? Parent { get; }

    /// <summary>The next sibling, or null if there is none.</summary>
    ISteppingNode? NextSibling { get; }

    /// <summary>The previous sibling, or null if there is none.</summary>
    ISteppingNode? PreviousSibling { get; }

    /// <summary>The first child, or null if there is none.</summary>
    ISteppingNode? FirstChild { get; }

    /// <summary>
    /// The next element in document order, within the subtree rooted at
    /// <paramref name="anchor"/>, with the given name.
    /// </summary>
    /// <param name="anchor">The root of the subtree to search, or null for the whole tree.</param>
    /// <param name="uri">The namespace the element must be in, or null for any.</param>
    /// <param name="local">The local name the element must have, or null for any.</param>
    ISteppingNode? GetSuccessorElement(ISteppingNode? anchor, NamespaceUri? uri, string? local);
}
