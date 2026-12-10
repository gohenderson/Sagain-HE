// Ported from net/sf/saxon/expr/elab/PushElaborator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Event;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Str;
using Saxon.Tree.Iter;
using Saxon.Value;

namespace Saxon.Expr.Elab;

/// <summary>
/// An elaborator for expressions evaluated naturally in push mode: the other ways run the push
/// function into a <see cref="SequenceCollector"/>.
/// </summary>
public abstract class PushElaborator : Elaborator
{
    /// <inheritdoc/>
    public override PullEvaluator ElaborateForPull()
    {
        var expr = Expression;
        if (Cardinality.AllowsMany(expr.Cardinality))
        {
            var pushEval = ElaborateForPush();
            return context =>
            {
                var controller = context.Controller ?? throw new InvalidOperationException("No controller available");
                var seq = controller.AllocateSequenceOutputter();
                Expression.DispatchTailCall(pushEval(new ComplexContentOutputter(seq), context));
                seq.Close();
                return seq.Iterate();
            };
        }
        var itemEval = ElaborateForItem();
        return context =>
        {
            var item = itemEval(context);
            return item is null ? EmptyIterator.Instance : SingletonIterator.MakeIterator(item);
        };
    }

    /// <inheritdoc/>
    public override ISequenceEvaluator Eagerly() =>
        Cardinality.AllowsMany(Expression.Cardinality)
            ? new EagerPullEvaluator(ElaborateForPull())
            : new OptionalItemEvaluator(ElaborateForItem());

    /// <inheritdoc/>
    public override PushEvaluator ElaborateForPush() => throw new NotSupportedException();

    /// <inheritdoc/>
    public override ItemEvaluator ElaborateForItem()
    {
        var pushEval = ElaborateForPush();
        return context =>
        {
            var controller = context.Controller ?? throw new InvalidOperationException("No controller available");
            var seq = controller.AllocateSequenceOutputter(1);
            Expression.DispatchTailCall(pushEval(new ComplexContentOutputter(seq), context));
            seq.Close();
            return seq.FirstItem;
        };
    }

    /// <inheritdoc/>
    public override BooleanEvaluator ElaborateForBoolean()
    {
        var pullEval = ElaborateForPull();
        return context => ExpressionTool.EffectiveBooleanValue(pullEval(context));
    }

    /// <inheritdoc/>
    public override UnicodeStringEvaluator ElaborateForUnicodeString(bool zeroLengthWhenAbsent)
    {
        var ie = ElaborateForItem();
        return context =>
        {
            var item = ie(context);
            return item is null ? HandleNullUnicodeString(zeroLengthWhenAbsent) : item.UnicodeStringValue;
        };
    }
}
