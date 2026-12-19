// Ported from net/sf/saxon/functions/Matches.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:matches()</c>.</summary>
internal class Matches : RegexFunction
{
    /// <inheritdoc/>
    protected override bool AllowRegexMatchingEmptyString() => true;

    /// <summary>Whether a string contains a match for a regular expression compiled now.</summary>
    /// <param name="input">The string.</param>
    /// <param name="regex">The regular expression; null gives false.</param>
    /// <param name="flags">The flags.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">The regular expression or the flags are wrong (FORX0002, FORX0001).</exception>
    public bool EvalMatches(UnicodeString input, UnicodeString? regex, UnicodeString flags, IXPathContext context)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        if (flags is null)
        {
            throw new ArgumentNullException(nameof(flags));
        }
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (regex is null)
        {
            return false;
        }
        Regex.IRegularExpression re;
        try
        {
            var version = RetainedStaticContext.PackageData.HostLanguageVersion;
            var lang = version switch
            {
                20 => "XP20",
                30 => "XP30",
                31 => "XP31",
                40 => "XP40",
                _ => "XP31",
            };
            if (context.Configuration.XsdVersion == Configuration.Xsd11)
            {
                lang += "/XSD11";
            }
            re = context.Configuration.CompileRegularExpression(regex, flags.ToString(), lang, null);
        }
        catch (XPathException err) when (StackGuard.PassOn(err.MaybeWithErrorCode("FORX0002").MaybeWithContext(context)))
        {
            throw;
        }
        return re.ContainsMatch(input);
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var re = GetRegularExpression(arguments, 1, 2)!;
        var arg = (StringValue?)arguments[0].Head();
        var input = arg is null ? EmptyUnicodeString.Instance : arg.UnicodeStringValue;
        return BooleanValue.Get(re.ContainsMatch(input));
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new MatchesFnElaborator();

    /// <summary>Evaluates <c>matches()</c>.</summary>
    public class MatchesFnElaborator : BooleanElaborator
    {
        /// <inheritdoc/>
        public override BooleanEvaluator ElaborateForBoolean()
        {
            var fnc = (SystemFunctionCall)Expression;
            var fn = (Matches)fnc.TargetFunction;
            var arg0Eval = fnc.GetArg(0).MakeElaborator().ElaborateForUnicodeString(true);
            var staticRegex = fn.StaticRegex;
            if (staticRegex is null)
            {
                var arg1Eval = fnc.GetArg(1).MakeElaborator().ElaborateForUnicodeString(true);
                UnicodeStringEvaluator arg2Eval = fn.Arity == 3
                    ? fnc.GetArg(2).MakeElaborator().ElaborateForUnicodeString(true)
                    : _ => EmptyUnicodeString.Instance;
                return context =>
                {
                    try
                    {
                        return fn.EvalMatches(arg0Eval(context)!, arg1Eval(context), arg2Eval(context)!, context);
                    }
                    catch (XPathException err)
                        when (StackGuard.PassOn(err.MaybeWithLocation(fnc.Location).MaybeWithContext(context)))
                    {
                        throw;
                    }
                };
            }
            return context => staticRegex.ContainsMatch(arg0Eval(context)!);
        }
    }
}
