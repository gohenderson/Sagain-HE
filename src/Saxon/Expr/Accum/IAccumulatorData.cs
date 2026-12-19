// Ported from net/sf/saxon/expr/accum/IAccumulatorData.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Om;

namespace Sagain.Expr.Accum;

/// <summary>The values of an accumulator for the nodes of one document.</summary>
internal interface IAccumulatorData
{
    /// <summary>The accumulator, or null if not known.</summary>
    Accumulator? Accumulator { get; }

    /// <summary>The value of the accumulator before or after a node.</summary>
    /// <param name="node">The node.</param>
    /// <param name="postDescent">False for the value before the node's descendants, true for after.</param>
    /// <exception cref="Trans.XPathException">Computing the values failed.</exception>
    ISequence GetValue(INodeInfo node, bool postDescent);
}
