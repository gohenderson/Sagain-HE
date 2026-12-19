// Ported from net/sf/saxon/pattern/NodePredicateLambda.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Pattern.NodeTest;

namespace Sagain.Pattern;

/// <summary>A node predicate made from a function. (Java <c>NodePredicateLambda</c>.)</summary>
internal sealed class NodePredicateLambda : INodePredicate
{
    private readonly Predicate<IGNode> _predicate;

    private NodePredicateLambda(Predicate<IGNode> predicate)
    {
        _predicate = predicate;
    }

    /// <summary>A node predicate that calls a function.</summary>
    /// <param name="predicate">The function.</param>
    public static INodePredicate Of(Predicate<IGNode> predicate) =>
        new NodePredicateLambda(predicate ?? throw new ArgumentNullException(nameof(predicate)));

    /// <summary>Whether the function is true for a node.</summary>
    /// <param name="node">The node.</param>
    public bool Test(IGNode node) => _predicate(node);
}
