// Ported from net/sf/saxon/value/Closure.java (Saxon-HE 13.1).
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
/// The value of an expression that is evaluated lazily: the expression's evaluator and a saved
/// copy of the parts of the dynamic context it depends on (the local variables it uses and the
/// context item).
/// </summary>
internal abstract class Closure : ISequence, IContextOriginator
{
    /// <summary>Evaluates the expression.</summary>
    protected PullEvaluator? InputEvaluator { get; set; }

    /// <summary>The saved dynamic context.</summary>
    public XPathContextMajor? SavedXPathContext { get; protected set; }

    /// <summary>How deeply closures are nested in the saved variables.</summary>
    protected int Depth { get; set; }

    /// <summary>The learning evaluator to report to when the closure is read to the end, or null.</summary>
    protected LearningEvaluator? LearningEvaluator { get; set; }

    /// <summary>The closure's serial number, for the learning evaluator.</summary>
    protected int SerialNumber { get; set; }

    /// <summary>The expression (for diagnostics only).</summary>
    public Expression? Expression { get; protected set; }

    /// <summary>The iterator being read, once evaluation has started.</summary>
    protected ISequenceIterator? InputIterator { get; set; }

    /// <summary>
    /// Saves the parts of the dynamic context the expression depends on into
    /// <see cref="SavedXPathContext"/>: the local variables it uses (grounding closures nested
    /// ten deep, so they don't keep growing), and the context item.
    /// </summary>
    /// <param name="expression">The expression.</param>
    /// <param name="context">The dynamic context.</param>
    protected void SaveContext(Expression expression, IXPathContext context)
    {
        if (expression is null)
        {
            throw new ArgumentNullException(nameof(expression));
        }
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var saved = SavedXPathContext ?? throw new InvalidOperationException("No saved context");
        Expression = expression;
        if ((expression.Dependencies & StaticProperty.DependsOnLocalVariables) != 0)
        {
            var localStackFrame = context.StackFrame;
            var local = localStackFrame.Slots;
            var slotsUsed = expression.GetSlotsUsed();
            var stackFrameMap = localStackFrame.StackFrameMap;
            var savedStackFrame = new ISequence?[stackFrameMap?.NumberOfVariables ?? local.Length];
            foreach (var i in slotsUsed)
            {
                if (local[i] is Closure c)
                {
                    var cdepth = c.Depth;
                    if (cdepth >= 10)
                    {
                        local[i] = SequenceTool.ToGroundedValue(c.Iterate());
                    }
                    else if (cdepth + 1 > Depth)
                    {
                        Depth = cdepth + 1;
                    }
                }
                savedStackFrame[i] = local[i];
            }
            saved.SetStackFrame(stackFrameMap, savedStackFrame);
        }
        else if ((expression.Dependencies & StaticProperty.DependsOnOwnRangeVariables) != 0)
        {
            var localStackFrame = context.StackFrame;
            var stackFrameMap = localStackFrame.StackFrameMap;
            saved.SetStackFrame(stackFrameMap, new ISequence?[stackFrameMap?.NumberOfVariables ?? localStackFrame.Slots.Length]);
        }
        var currentIterator = context.CurrentIterator;
        if (currentIterator is not null)
        {
            saved.CurrentIterator = new ManualIterator(currentIterator.Current);
        }
    }

    /// <summary>Sets the learning evaluator to report to when the closure is read to the end.</summary>
    /// <param name="learningEvaluator">The learning evaluator.</param>
    /// <param name="serialNumber">The closure's serial number.</param>
    public void SetLearningEvaluator(LearningEvaluator learningEvaluator, int serialNumber)
    {
        LearningEvaluator = learningEvaluator;
        SerialNumber = serialNumber;
    }

    /// <inheritdoc/>
    public virtual IItem? Head() => Iterate().Next();

    /// <inheritdoc/>
    public abstract ISequenceIterator Iterate();

    /// <summary>Evaluates the closure fully, to a grounded value.</summary>
    public virtual IGroundedValue Reduce() => SequenceTool.ToGroundedValue(Iterate());

    /// <inheritdoc/>
    public virtual IGroundedValue Materialize() => SequenceTool.ToGroundedValue(Iterate());

    /// <inheritdoc/>
    public virtual ISequence MakeRepeatable() => Materialize();
}
