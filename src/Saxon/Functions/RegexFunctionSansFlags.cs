// Ported from net/sf/saxon/functions/RegexFunctionSansFlags.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>
/// A regex function called without its flags argument (<c>matches#2</c>, <c>replace#3</c>,
/// <c>tokenize#2</c>, <c>analyze-string#2</c>): it calls the same function with zero-length
/// flags.
/// </summary>
internal class RegexFunctionSansFlags : SystemFunction
{
    private SystemFunction AddFlagsArgument()
    {
        var config = RetainedStaticContext.Configuration;
        var version = RetainedStaticContext.PackageData.HostLanguageVersion;
        var fixedFn = config.MakeSystemFunction(FunctionName.LocalPart, Arity + 1, version)!;
        fixedFn.RetainedStaticContext = RetainedStaticContext;
        return fixedFn;
    }

    /// <inheritdoc/>
    public override Expression MakeFunctionCall(params Expression[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var withFlags = AddFlagsArgument();
        var newArgs = new Expression[arguments.Length + 1];
        Array.Copy(arguments, newArgs, arguments.Length);
        newArgs[arguments.Length] = new StringLiteral("");
        return withFlags.MakeFunctionCall(newArgs);
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var withFlags = AddFlagsArgument();
        var newArgs = new ISequence[arguments.Length + 1];
        Array.Copy(arguments, newArgs, arguments.Length);
        newArgs[arguments.Length] = StringValue.EmptyString;
        return withFlags.Call(context, newArgs);
    }
}
