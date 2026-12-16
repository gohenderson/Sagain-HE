// Ported from net/sf/saxon/expr/accum/FailedAccumulatorData.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Expr.Accum;

/// <summary>
/// The values of an accumulator whose computation failed: asking for one raises the error.
/// </summary>
/// <param name="acc">The accumulator.</param>
/// <param name="error">The error.</param>
internal class FailedAccumulatorData(Accumulator acc, XPathException error) : IAccumulatorData
{
    /// <inheritdoc/>
    public Accumulator? Accumulator { get; } = acc;

    /// <inheritdoc/>
    public ISequence GetValue(INodeInfo node, bool postDescent) => throw error;
}
