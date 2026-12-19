// Ported from net/sf/saxon/value/SingletonClosure.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Om;
using Sagain.Tree.Iter;

namespace Sagain.Value;

/// <summary>A closure for an expression that returns at most one item, evaluated at most once.</summary>
/// <remarks>
/// The Java returns a <c>ReportingSingletonIterator</c> while a learning evaluator is
/// listening; here the completion is reported when the item is computed, which the Java
/// also does.
/// </remarks>
internal class SingletonClosure : Closure
{
    private readonly object _sync = new();
    private bool _built;
    private IItem? _value;

    /// <summary>A closure for an expression in a dynamic context.</summary>
    /// <param name="exp">The expression.</param>
    /// <param name="inputEvaluator">Its pull evaluator.</param>
    /// <param name="context">The dynamic context.</param>
    public SingletonClosure(Expression exp, PullEvaluator inputEvaluator, IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        InputEvaluator = inputEvaluator;
        SavedXPathContext = context.NewContext();
        SavedXPathContext.Origin = this;
        SaveContext(exp, context);
    }

    /// <inheritdoc/>
    public override ISequenceIterator Iterate()
    {
        var item = AsItem();
        return item is null ? EmptyIterator.Instance : new SingletonIterator(item);
    }

    /// <inheritdoc/>
    public override IItem? Head() => AsItem();

    /// <summary>The item, or null for an empty sequence; evaluated the first time it's asked for (Saxon bug 6161).</summary>
    public IItem? AsItem()
    {
        lock (_sync)
        {
            if (!_built)
            {
                _value = InputEvaluator!(SavedXPathContext!).Next();
                _built = true;
                SavedXPathContext = null; // let the saved variables be collected
                if (LearningEvaluator is not null)
                {
                    LearningEvaluator.ReportCompletion(SerialNumber);
                    LearningEvaluator = null;
                }
            }
            return _value;
        }
    }

    /// <summary>The item at a position: the item for 0, otherwise null.</summary>
    /// <param name="n">The position.</param>
    public IItem? ItemAt(int n) => n != 0 ? null : AsItem();

    /// <summary>The length: 0 or 1.</summary>
    public int GetLength() => AsItem() is null ? 0 : 1;

    /// <inheritdoc/>
    public override IGroundedValue Materialize() => SequenceTool.ItemOrEmpty(AsItem());

    /// <summary>This closure, which is repeatable already.</summary>
    public override ISequence MakeRepeatable() => this;

    /// <summary>Whether the item has been computed.</summary>
    public bool IsBuilt => _built;
}
