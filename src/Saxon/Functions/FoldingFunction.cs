// Ported from net/sf/saxon/functions/FoldingFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;

namespace Sagain.Functions;

/// <summary>A function, such as <c>sum()</c>, that computes its result by folding its first argument.</summary>
internal abstract class FoldingFunction : SystemFunction
{
    /// <summary>The fold for one call.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="additionalArguments">The arguments after the first.</param>
    /// <exception cref="Trans.XPathException">A dynamic error.</exception>
    public abstract IFold GetFold(IXPathContext context, params ISequence[] additionalArguments);

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var additionalArgs = new ISequence[arguments.Length - 1];
        Array.Copy(arguments, 1, additionalArgs, 0, additionalArgs.Length);
        var fold = GetFold(context, additionalArgs);
        var iter = arguments[0].Iterate();
        for (IItem? item; (item = iter.Next()) is not null;)
        {
            fold.ProcessItem(item);
            if (fold.IsFinished)
            {
                break;
            }
        }
        return fold.Result();
    }
}
