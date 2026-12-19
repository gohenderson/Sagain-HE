// Ported from net/sf/saxon/functions/Adjust_2.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The functions <c>fn:adjust-date-to-timezone()</c> and the like, with two arguments.</summary>
internal class Adjust_2 : SystemFunction
{
    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var input = (CalendarValue?)arguments[0].Head();
        if (input is null)
        {
            return EmptySequence.Instance;
        }
        var tz = (DayTimeDurationValue?)arguments[1].Head();
        return tz is null ? input.RemoveTimezone() : input.AdjustTimezone(tz);
    }
}
