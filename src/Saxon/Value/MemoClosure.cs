// Ported from net/sf/saxon/value/MemoClosure.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Om;
using Sagain.Tree.Iter;

namespace Sagain.Value;

/// <summary>
/// A closure that remembers the items it has read, so it can be read more than once and the
/// expression is evaluated at most once.
/// </summary>
internal class MemoClosure : Closure
{
    private readonly object _sync = new();
    private ISequence? _sequence;

    /// <summary>A closure for an expression in a dynamic context.</summary>
    /// <param name="expr">The expression.</param>
    /// <param name="inputEvaluator">Its pull evaluator.</param>
    /// <param name="context">The dynamic context.</param>
    public MemoClosure(Expression expr, PullEvaluator inputEvaluator, IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        InputEvaluator = inputEvaluator;
        var c2 = context.NewContext();
        c2.Origin = this;
        SavedXPathContext = c2;
        SaveContext(expr, context);
    }

    /// <inheritdoc/>
    public override ISequenceIterator Iterate()
    {
        lock (_sync)
        {
            MakeSequence();
            return _sequence!.Iterate();
        }
    }

    private void MakeSequence()
    {
        if (_sequence is null)
        {
            InputIterator = InputEvaluator!(SavedXPathContext!);
            if (InputIterator is IGroundedIterator { IsActuallyGrounded: true } gi)
            {
                _sequence = gi.Materialize();
                LearningEvaluator?.ReportCompletion(SerialNumber);
            }
            else
            {
                _sequence = SequenceTool.ToMemoSequence(InputIterator);
                if (_sequence is MemoSequence ms && LearningEvaluator is not null)
                {
                    ms.SetLearningEvaluator(LearningEvaluator, SerialNumber);
                }
            }
        }
    }

    /// <summary>The item at a position (from 0), or null.</summary>
    /// <param name="n">The position.</param>
    public IItem? ItemAt(int n)
    {
        lock (_sync)
        {
            MakeSequence();
            return _sequence switch
            {
                IGroundedValue gv => gv.ItemAt(n),
                MemoSequence ms => ms.ItemAt(n),
                _ => throw new InvalidOperationException(),
            };
        }
    }

    /// <inheritdoc/>
    public override IGroundedValue Reduce() =>
        _sequence as IGroundedValue ?? SequenceTool.ToGroundedValue(Iterate());

    /// <summary>This closure, which is repeatable already.</summary>
    public override ISequence MakeRepeatable() => this;

    /// <summary>The sequence as it is so far, or null if evaluation hasn't started.</summary>
    public ISequence? SequenceAsIs => _sequence;
}
