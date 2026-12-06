// Ported from net/sf/saxon/functions/StaticContextAccessor.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Value;

namespace Saxon.Functions;

/// <summary>A function that gets a value from the static context, such as <c>fn:default-collation()</c>.</summary>
public abstract class StaticContextAccessor : SystemFunction
{
    /// <summary>Gets the value.</summary>
    /// <param name="rsc">The static context.</param>
    public abstract AtomicValue Evaluate(RetainedStaticContext rsc);

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments) => Evaluate(RetainedStaticContext);

    /// <inheritdoc/>
    public override Expression MakeFunctionCall(params Expression[] arguments) => Literal.MakeLiteral(Evaluate(RetainedStaticContext));

    /// <summary>The function <c>fn:default-collation()</c>.</summary>
    public class DefaultCollation : StaticContextAccessor
    {
        /// <inheritdoc/>
        public override AtomicValue Evaluate(RetainedStaticContext rsc)
        {
            if (rsc is null)
            {
                throw new ArgumentNullException(nameof(rsc));
            }
            return new StringValue(rsc.DefaultCollationName);
        }
    }
}
