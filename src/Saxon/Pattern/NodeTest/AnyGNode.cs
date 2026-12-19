// Ported from net/sf/saxon/pattern/nodetest/AnyGNode.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Tree.Tiny;

namespace Sagain.Pattern.NodeTest;

/// <summary>
/// The predicate every node satisfies. Axis methods treat it, like a null predicate, as no
/// filter at all. (Java <c>AnyGNode</c>.)
/// </summary>
/// <remarks>
/// The Java's single instance is <c>AnyGNode.TEST</c>; here it's <see cref="Instance"/>,
/// because a member can't be called <c>Test</c> as well as the method.
/// </remarks>
internal sealed class AnyGNode : INodePredicate, INodeVectorMatchMaker
{
    private AnyGNode()
    {
    }

    /// <summary>The only instance. (Java <c>AnyGNode.TEST</c>.)</summary>
    public static AnyGNode Instance { get; } = new();

    /// <summary>True, for any node.</summary>
    /// <param name="node">The node.</param>
    public bool Test(IGNode node) => true;

    /// <summary>A function that's true for every node number.</summary>
    /// <param name="tree">The tree (not used).</param>
    public Predicate<int> GetMatcher(INodeVectorTree tree) => _ => true;
}
