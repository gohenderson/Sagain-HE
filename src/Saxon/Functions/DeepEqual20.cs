// Ported from net/sf/saxon/functions/DeepEqual20.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;

namespace Sagain.Functions;

/// <summary>
/// The function <c>fn:deep-equal()</c> as Saxon-HE registers it: each call is passed to a
/// <see cref="DeepEqual"/> with the XPath 2.0 and 3.1 rules.
/// </summary>
internal class DeepEqual20 : CollatingFunctionFixed
{
    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        var deepEqual40 = (DeepEqual)DeepEqual.MakeDeepEqual(20)();
        deepEqual40.RetainedStaticContext = RetainedStaticContext;
        return deepEqual40.Call(context, arguments);
    }
}
