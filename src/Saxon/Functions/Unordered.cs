// Ported from net/sf/saxon/functions/Unordered.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;

namespace Sagain.Functions;

/// <summary>The function <c>fn:unordered()</c>: a call on it is its argument.</summary>
internal class Unordered : SystemFunction
{
    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments) =>
        (arguments ?? throw new ArgumentNullException(nameof(arguments)))[0];

    /// <inheritdoc/>
    public override Expression MakeFunctionCall(params Expression[] arguments) =>
        (arguments ?? throw new ArgumentNullException(nameof(arguments)))[0];
}
