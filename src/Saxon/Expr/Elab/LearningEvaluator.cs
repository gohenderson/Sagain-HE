// Ported from net/sf/saxon/expr/elab/LearningEvaluator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Value;

namespace Sagain.Expr.Elab;

/// <summary>Evaluates lazily at first, and switches to eager evaluation once the first ten lazy results have all been read to the end.</summary>
internal sealed class LearningEvaluator : ISequenceEvaluator
{
    private const int EvalLimit = 10;
    private const int LearningLimit = 40;
    private readonly Expression _expression;
    private ISequenceEvaluator _evaluator;
    private int _completed;
    private int _count;

    /// <summary>A learning evaluator.</summary>
    /// <param name="expr">The expression.</param>
    /// <param name="lazy">The lazy evaluator to start with.</param>
    public LearningEvaluator(Expression expr, ISequenceEvaluator lazy)
    {
        _expression = expr;
        _evaluator = lazy;
    }

    /// <summary>A learning evaluator, or the lazy one itself for a literal.</summary>
    /// <param name="expr">The expression.</param>
    /// <param name="lazy">The lazy evaluator.</param>
    public static ISequenceEvaluator MakeLearningEvaluator(Expression expr, ISequenceEvaluator lazy) =>
        expr is Literal ? lazy : new LearningEvaluator(expr, lazy);

    /// <inheritdoc/>
    public ISequence Evaluate(IXPathContext context)
    {
        var numberStarted = Interlocked.Increment(ref _count);
        if (numberStarted > LearningLimit)
        {
            return _evaluator.Evaluate(context);
        }
        var result = _evaluator.Evaluate(context);
        if (result is Closure closure)
        {
            closure.SetLearningEvaluator(this, numberStarted);
        }
        return result;
    }

    /// <summary>
    /// Reports that a closure was read to the end. Once the first ten closures made have all
    /// been, evaluation becomes eager. (The statistics aren't updated thread-safely, as in the Java.)
    /// </summary>
    /// <param name="serialNumber">The closure's serial number.</param>
    public void ReportCompletion(int serialNumber)
    {
        var numberCompleted = Interlocked.Increment(ref _completed);
        var numberStarted = Volatile.Read(ref _count);
        if (numberCompleted >= EvalLimit && numberCompleted == numberStarted)
        {
            _evaluator = _expression.MakeElaborator().Eagerly();
        }
    }
}
