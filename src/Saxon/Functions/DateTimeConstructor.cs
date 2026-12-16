// Ported from net/sf/saxon/functions/DateTimeConstructor.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:dateTime()</c>, which combines a date and a time.</summary>
internal class DateTimeConstructor : SystemFunction
{
    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var arg0 = (DateValue?)arguments[0].Head();
        var arg1 = (TimeValue?)arguments[1].Head();
        if (arg0 is null || arg1 is null)
        {
            return EmptySequence.Instance;
        }
        return DateTimeValue.MakeDateTimeValue(arg0, arg1)!;
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new DateTimeFnElaborator();

    /// <summary>Evaluates <c>dateTime()</c>.</summary>
    public class DateTimeFnElaborator : ItemElaborator
    {
        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var sfc = (SystemFunctionCall)Expression;
            var arg0Eval = sfc.GetArg(0).MakeElaborator().ElaborateForItem();
            var arg1Eval = sfc.GetArg(1).MakeElaborator().ElaborateForItem();
            return context => DateTimeValue.MakeDateTimeValue((DateValue?)arg0Eval(context), (TimeValue?)arg1Eval(context));
        }
    }
}
