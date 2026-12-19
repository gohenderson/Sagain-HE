// Ported from net/sf/saxon/lib/ExtensionFunctionCall.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Om;

namespace Sagain.Lib;

/// <summary>
/// One call of an integrated extension function: <see cref="ExtensionFunctionDefinition.MakeCallExpression"/>
/// makes one for each call in a stylesheet or query, so it can keep information from the
/// static context.
/// </summary>
/// <remarks>
/// The deprecated <c>copyLocalData</c> and <c>getStreamingImplementation</c> (for Saxon-EE's
/// streaming) aren't ported.
/// </remarks>
internal abstract class ExtensionFunctionCall : ICallable
{
    /// <summary>The function's definition, set when the call is made.</summary>
    public ExtensionFunctionDefinition? Definition { get; set; }

    /// <summary>
    /// Supplies the static context of the call, which a function that needs it (for its
    /// namespaces or base URI, say) can keep. Does nothing by default.
    /// </summary>
    /// <param name="context">The static context.</param>
    /// <param name="locationId">Unused (0).</param>
    /// <param name="arguments">The argument expressions.</param>
    public virtual void SupplyStaticContext(IStaticContext context, int locationId, Expression[] arguments)
    {
    }

    /// <summary>
    /// Rewrites the call at compile time, given its arguments; returns null (the default) to
    /// keep the call.
    /// </summary>
    /// <param name="context">The static context.</param>
    /// <param name="arguments">The argument expressions.</param>
    public virtual Expression? Rewrite(IStaticContext context, Expression[] arguments) => null;

    /// <summary>Calls the function.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="arguments">The arguments, converted to the declared types.</param>
    /// <exception cref="Trans.XPathException">A dynamic error.</exception>
    public abstract ISequence Call(IXPathContext context, ISequence[] arguments);

    /// <summary>The effective boolean value of a call (by default, of the result of <see cref="Call"/>).</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="arguments">The arguments.</param>
    public virtual bool EffectiveBooleanValue(IXPathContext context, ISequence[] arguments) =>
        ExpressionTool.EffectiveBooleanValue(Call(context, arguments).Iterate());
}
