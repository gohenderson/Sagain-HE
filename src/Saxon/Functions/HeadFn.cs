// Ported from net/sf/saxon/functions/HeadFn.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Om;

namespace Saxon.Functions;

/// <summary>The function <c>fn:head()</c>: a call on it is a <see cref="FirstItemExpression"/>.</summary>
public class HeadFn : SystemFunction, IArityOneFunction
{
    /// <inheritdoc/>
    public override Expression MakeFunctionCall(params Expression[] arguments) =>
        FirstItemExpression.MakeFirstItemExpression((arguments ?? throw new ArgumentNullException(nameof(arguments)))[0]);

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments) =>
        SequenceTool.ItemOrEmpty((arguments ?? throw new ArgumentNullException(nameof(arguments)))[0].Head());

    /// <inheritdoc/>
    public ISequence Call1(IXPathContext context, ISequence arg0) =>
        SequenceTool.ItemOrEmpty((arg0 ?? throw new ArgumentNullException(nameof(arg0))).Head());
}
