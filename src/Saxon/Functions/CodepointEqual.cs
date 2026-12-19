// Ported from net/sf/saxon/functions/CodepointEqual.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:codepoint-equal()</c>.</summary>
internal class CodepointEqual : SystemFunction
{
    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var op1 = (StringValue?)arguments[0].Head();
        var op2 = (StringValue?)arguments[1].Head();
        if (op1 is null || op2 is null)
        {
            return EmptySequence.Instance;
        }
        return BooleanValue.Get(op1.UnicodeStringValue.Equals(op2.UnicodeStringValue));
    }
}
