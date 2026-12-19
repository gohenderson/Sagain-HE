// Ported from net/sf/saxon/expr/elab/PullElaborator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Expr.Elab;

/// <summary>An elaborator for expressions evaluated naturally as iterators: the other ways are derived from pull.</summary>
internal abstract class PullElaborator : Elaborator
{
    /// <inheritdoc/>
    public abstract override PullEvaluator ElaborateForPull();

    /// <inheritdoc/>
    public override ISequenceEvaluator Eagerly() => new EagerPullEvaluator(ElaborateForPull());

    /// <inheritdoc/>
    public override ItemEvaluator ElaborateForItem()
    {
        var pull = ElaborateForPull();
        return context => pull(context).Next();
    }

    /// <inheritdoc/>
    public override BooleanEvaluator ElaborateForBoolean()
    {
        var expr = Expression;
        if (Cardinality.AllowsMany(expr.Cardinality))
        {
            var pull = ElaborateForPull();
            return context =>
            {
                try
                {
                    return ExpressionTool.EffectiveBooleanValue(pull(context));
                }
                catch (XPathException err) when (StackGuard.PassOn(err.MaybeWithLocation(expr.Location)))
                {
                    throw;
                }
            };
        }
        var item = ElaborateForItem();
        return context =>
        {
            try
            {
                return ExpressionTool.EffectiveBooleanValue(item(context));
            }
            catch (XPathException err) when (StackGuard.PassOn(err.MaybeWithLocation(expr.Location)))
            {
                throw;
            }
        };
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
