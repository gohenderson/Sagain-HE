// Ported from net/sf/saxon/expr/elab/FallbackElaborator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Expr.Elab;

/// <summary>
/// The elaborator for expressions that have none of their own: it calls the expression's own
/// evaluation methods (<see cref="Expression.Iterate"/> and so on).
/// </summary>
public class FallbackElaborator : Elaborator
{
    /// <inheritdoc/>
    public override ISequenceEvaluator Eagerly() => new EagerPullEvaluator(ElaborateForPull());

    /// <inheritdoc/>
    public override ISequenceEvaluator Lazily(bool repeatable, bool lazyEvaluationRequired) =>
        repeatable
            ? new MemoClosureEvaluator(Expression, ElaborateForPull())
            : new LazyPullEvaluator(ElaborateForPull());

    /// <inheritdoc/>
    public override PullEvaluator ElaborateForPull() => context => Expression.Iterate(context);

    /// <inheritdoc/>
    public override ItemEvaluator ElaborateForItem() => context => Expression.EvaluateItem(context);

    /// <inheritdoc/>
    public override BooleanEvaluator ElaborateForBoolean() => context => Expression.EffectiveBooleanValue(context);

    /// <inheritdoc/>
    public override UnicodeStringEvaluator ElaborateForUnicodeString(bool zeroLengthWhenAbsent)
    {
        if (zeroLengthWhenAbsent)
        {
            return context => Expression.EvaluateAsString(context);
        }
        return context => Expression.EvaluateItem(context)?.UnicodeStringValue;
    }
}
