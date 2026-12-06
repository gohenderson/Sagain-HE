// Ported from net/sf/saxon/expr/elab/ItemElaborator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Parser;
using Saxon.Tree.Iter;
using Saxon.Value;

namespace Saxon.Expr.Elab;

/// <summary>An elaborator for expressions that return at most one item: the other ways are derived from item evaluation.</summary>
public abstract class ItemElaborator : Elaborator
{
    /// <inheritdoc/>
    public override ISequenceEvaluator Eagerly()
    {
        var maybeEmpty = Cardinality.AllowsZero(Expression.Cardinality);
        var ie = ElaborateForItem();
        return maybeEmpty ? new OptionalItemEvaluator(ie) : new SingleItemEvaluator(ie);
    }

    /// <inheritdoc/>
    public override PullEvaluator ElaborateForPull()
    {
        var ie = ElaborateForItem();
        return context => SingletonIterator.MakeIterator(ie(context));
    }

    /// <inheritdoc/>
    public abstract override ItemEvaluator ElaborateForItem();

    /// <inheritdoc/>
    public override BooleanEvaluator ElaborateForBoolean()
    {
        var ie = ElaborateForItem();
        return context => ExpressionTool.EffectiveBooleanValue(ie(context));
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
