// Ported from net/sf/saxon/functions/Data_1.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;

namespace Sagain.Functions;

/// <summary>The function <c>fn:data()</c> with one argument; a call on it is an <see cref="Atomizer"/>.</summary>
internal class Data_1 : SystemFunction
{
    /// <inheritdoc/>
    public override Expression MakeFunctionCall(params Expression[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        return Atomizer.MakeAtomizer(arguments[0], null);
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var arg = arguments[0];
        if (arg is IItem item)
        {
            return item.Atomize();
        }
        var a = Atomizer.GetAtomizingIterator(arg.Iterate(), false);
        return SequenceTool.ToLazySequence(a);
    }
}
