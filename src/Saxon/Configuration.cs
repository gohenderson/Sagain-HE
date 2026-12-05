// Ported from net/sf/saxon/Configuration.java (in part) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;
using Saxon.Tree.Util;

namespace Saxon;

/// <summary>
/// The settings and shared resources that a group of documents, queries and stylesheets use
/// together. (Java <c>Configuration</c>.)
/// </summary>
/// <remarks>
/// Only the parts the node model needs are ported so far: the name pool, the allocator of
/// document numbers, and <see cref="IsStreamedNode"/>. The rest of the Java class (options,
/// resolvers, the schema and the factories for parsers, serializers and compilers) comes with
/// the packages that use it.
/// </remarks>
public class Configuration
{
    /// <summary>The name pool this configuration's documents, queries and stylesheets share.</summary>
    public NamePool NamePool { get; } = new();

    /// <summary>The allocator of document numbers, so each tree gets a different one.</summary>
    public DocumentNumberAllocator DocumentNumberAllocator { get; } = new();

    /// <summary>
    /// Whether a node is a streamed node. Always false: streaming needs Saxon-EE, as the Java
    /// says.
    /// </summary>
    /// <param name="node">The node.</param>
    public virtual bool IsStreamedNode(INodeInfo node) => false;
}
