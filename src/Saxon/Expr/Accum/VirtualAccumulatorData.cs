// Ported from net/sf/saxon/expr/accum/VirtualAccumulatorData.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Om;
using Sagain.Tree.Wrapper;

namespace Sagain.Expr.Accum;

/// <summary>
/// The values of an accumulator for a virtual copy that keeps them (<c>copy-of()</c>,
/// <c>snapshot()</c>): those of the original nodes.
/// </summary>
/// <param name="realData">The values for the original document.</param>
internal class VirtualAccumulatorData(IAccumulatorData realData) : IAccumulatorData
{
    /// <inheritdoc/>
    public Accumulator? Accumulator => realData.Accumulator;

    /// <inheritdoc/>
    public ISequence GetValue(INodeInfo node, bool postDescent) =>
        realData.GetValue(((VirtualCopy)node).OriginalNode, postDescent);
}
