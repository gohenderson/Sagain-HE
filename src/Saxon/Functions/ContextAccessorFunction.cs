// Ported from net/sf/saxon/functions/ContextAccessorFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;

namespace Sagain.Functions;

/// <summary>
/// A built-in function that reads the dynamic context, such as <c>position()</c> or the
/// zero-argument forms of <c>string()</c> and <c>name()</c>.
/// </summary>
internal abstract class ContextAccessorFunction : SystemFunction, IContextAccessorFunction
{
    /// <inheritdoc/>
    public virtual bool DependsOnContext => true;

    /// <inheritdoc/>
    public abstract IFunctionItem BindContext(IXPathContext context);

    /// <summary>Calls the function, bound to the context.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="arguments">The arguments.</param>
    public override ISequence Call(IXPathContext context, ISequence[] arguments) =>
        BindContext(context).Call(context, arguments);
}
