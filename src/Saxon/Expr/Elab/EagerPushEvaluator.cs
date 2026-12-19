// Ported from net/sf/saxon/expr/elab/EagerPushEvaluator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Om;

namespace Sagain.Expr.Elab;

/// <summary>
/// Evaluates an expression eagerly, by running its push function into a sequence collector.
/// </summary>
/// <remarks>The Java unwraps an <c>UncheckedXPathException</c>; the port has none.</remarks>
internal sealed class EagerPushEvaluator : ISequenceEvaluator
{
    private readonly PushEvaluator _pusher;

    /// <summary>Makes the evaluator.</summary>
    /// <param name="select">The push function.</param>
    public EagerPushEvaluator(PushEvaluator select)
    {
        _pusher = select;
    }

    /// <inheritdoc/>
    public ISequence Evaluate(IXPathContext context)
    {
        var controller = context.Controller!;
        var seq = controller.AllocateSequenceOutputter();
        var output = new ComplexContentOutputter(seq);
        output.Open();
        var tail = _pusher(output, context);
        Expression.DispatchTailCall(tail);
        output.Close();
        return seq.Sequence;
    }
}
