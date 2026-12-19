// Ported from net/sf/saxon/functions/AvailableEnvironmentVariables.java (Saxon-HE 13.1).
// Copyright (c) 2010-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:available-environment-variables()</c>.</summary>
internal class AvailableEnvironmentVariables : SystemFunction
{
    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var config = context.Configuration;
        var myList = new List<IItem>();
        if (config.AllowExternalFunctions)
        {
            foreach (var s in config.EnvironmentVariableResolver.GetAvailableEnvironmentVariables())
            {
                myList.Add(new StringValue(s));
            }
        }
        return SequenceExtent.MakeSequenceExtent(myList);
    }

    /// <inheritdoc/>
    public override Expression MakeFunctionCall(params Expression[] arguments) => new NotPreEvaluated(this, arguments);

    // A call that isn't evaluated at compile time.
    private sealed class NotPreEvaluated(SystemFunction target, Expression[] arguments) : SystemFunctionCall(target, arguments)
    {
        public override Expression PreEvaluate(ExpressionVisitor visitor) => this;
    }
}
