// Ported from net/sf/saxon/functions/EnvironmentVariable.java (Saxon-HE 13.1).
// Copyright (c) 2010-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Security;
using Sagain.Expr;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:environment-variable()</c>.</summary>
internal class EnvironmentVariable : SystemFunction
{
    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        return (ISequence?)GetVariable((StringValue)arguments[0].Head()!, context) ?? EmptySequence.Instance;
    }

    // The variable's value; "" when external functions aren't allowed (or the resolver may not
    // be asked), and null when there is no such variable.
    private static StringValue? GetVariable(StringValue environVar, IXPathContext context)
    {
        var config = context.Configuration;
        var resolver = config.EnvironmentVariableResolver;
        var environVarName = environVar.StringValue;
        var environValue = "";
        if (config.AllowExternalFunctions)
        {
            try
            {
                var value = resolver.GetEnvironmentVariable(environVarName);
                if (value is null)
                {
                    return null;
                }
                environValue = value;
            }
            catch (Exception e) when (e is SecurityException or NullReferenceException)
            {
                // no action
            }
        }
        return new StringValue(environValue);
    }
}
