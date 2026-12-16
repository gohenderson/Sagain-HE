// Ported from net/sf/saxon/expr/elab/SingleItemEvaluator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Expr.Elab;

/// <summary>Evaluates an expression that returns exactly one item, by item evaluation.</summary>
internal sealed class SingleItemEvaluator(ItemEvaluator evaluator) : ISequenceEvaluator
{
    /// <inheritdoc/>
    public ISequence Evaluate(IXPathContext context) =>
        evaluator(context) ?? throw new InvalidOperationException("Expected one item");
}
