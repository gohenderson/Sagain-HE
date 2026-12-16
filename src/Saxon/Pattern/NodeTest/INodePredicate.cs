// Ported from net/sf/saxon/pattern/nodetest/NodePredicate.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Pattern.NodeTest;

/// <summary>
/// A condition on nodes, which the axis methods of <see cref="IGNode"/> use to filter what
/// they return. (Java <c>NodePredicate</c>.)
/// </summary>
/// <remarks>
/// It's an interface rather than a delegate, as in Saxonica's .NET build, because Saxon asks
/// a predicate what else it is (a <see cref="INodeTest"/>, an <see cref="INamedXNodePredicate"/>)
/// to choose faster ways of navigating.
/// </remarks>
internal interface INodePredicate
{
    /// <summary>Whether a node satisfies the condition.</summary>
    /// <param name="node">The node.</param>
    bool Test(IGNode node);
}
