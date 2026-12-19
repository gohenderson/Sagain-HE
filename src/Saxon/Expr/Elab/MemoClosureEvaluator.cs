// Ported from net/sf/saxon/expr/elab/MemoClosureEvaluator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Value;

namespace Sagain.Expr.Elab;

/// <summary>Evaluates an expression lazily, as a closure that remembers its items, so it can be read more than once.</summary>
internal sealed class MemoClosureEvaluator : ISequenceEvaluator
{
    private readonly Expression _input;
    private readonly PullEvaluator _inputEvaluator;
    private readonly bool _singleton;

    /// <summary>An evaluator for an expression.</summary>
    /// <param name="input">The expression.</param>
    /// <param name="inputEvaluator">Its pull evaluator.</param>
    public MemoClosureEvaluator(Expression input, PullEvaluator inputEvaluator)
    {
        _input = input ?? throw new ArgumentNullException(nameof(input));
        _inputEvaluator = inputEvaluator;
        _singleton = !Cardinality.AllowsMany(input.Cardinality);
    }

    /// <inheritdoc/>
    public ISequence Evaluate(IXPathContext context) =>
        _singleton
            ? new SingletonClosure(_input, _inputEvaluator, context)
            : new MemoClosure(_input, _inputEvaluator, context);
}
