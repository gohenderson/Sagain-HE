// Ported from net/sf/saxon/functions/RegexFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Regex;
using Sagain.Str;
using Sagain.Trans;

namespace Sagain.Functions;

/// <summary>
/// The base of the functions that take a regular expression: <c>matches()</c>, <c>replace()</c>,
/// <c>tokenize()</c> and <c>analyze-string()</c>. If the regular expression and the flags are
/// string literals, the expression is compiled once, when the call is made.
/// </summary>
internal abstract class RegexFunction : SystemFunction, IStatefulSystemFunction
{
    private IRegularExpression? _staticRegex;

    /// <summary>The regular expression compiled when the call was made, or null.</summary>
    public IRegularExpression? StaticRegex => _staticRegex;

    private void TryToBindRegularExpression(Expression[] arguments)
    {
        // For all these functions, the regular expression is the second argument, and the flags
        // argument is the last argument.
        if (arguments[1] is StringLiteral reLiteral && arguments[arguments.Length - 1] is StringLiteral flagsLiteral)
        {
            try
            {
                var config = RetainedStaticContext.Configuration;
                var re = reLiteral.GroundedValue.UnicodeStringValue;
                var flags = flagsLiteral.Stringify();
                var hostLang = "XP" + RetainedStaticContext.PackageData.HostLanguageVersion;
                if (config.XsdVersion == Configuration.Xsd11)
                {
                    hostLang += "/XSD11";
                }
                var warnings = new List<string>(1);
                _staticRegex = config.CompileRegularExpression(re, flags, hostLang, warnings);
                if (!AllowRegexMatchingEmptyString() && _staticRegex.Matches(EmptyUnicodeString.Instance))
                {
                    _staticRegex = null;
                    // will cause a dynamic error
                }
            }
            catch (XPathException)
            {
                // If the regex is invalid, we leave it to be evaluated again at execution time
            }
        }
    }

    /// <inheritdoc/>
    public SystemFunction Copy()
    {
        var copy = (RegexFunction)MakeFunction(FunctionName.LocalPart, RetainedStaticContext, Arity);
        copy._staticRegex = _staticRegex;
        return copy;
    }

    /// <summary>Whether the regular expression may match a zero-length string (if not, it's FORX0003).</summary>
    protected abstract bool AllowRegexMatchingEmptyString();

    /// <inheritdoc/>
    public override Expression MakeFunctionCall(params Expression[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        TryToBindRegularExpression(arguments);
        return base.MakeFunctionCall(arguments);
    }

    /// <inheritdoc/>
    public override Expression? MakeOptimizedFunctionCall(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo,
                                                          params Expression[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        TryToBindRegularExpression(arguments);
        return base.MakeOptimizedFunctionCall(visitor, contextInfo, arguments);
    }

    /// <summary>
    /// The regular expression: the one compiled when the call was made, or else one compiled
    /// now from the arguments. Null for an empty regular expression argument in XPath 4.0
    /// (<c>tokenize()</c> only).
    /// </summary>
    /// <param name="args">The arguments of the call.</param>
    /// <param name="regexPos">Which argument is the regular expression.</param>
    /// <param name="flagsPos">Which argument is the flags (past the end if there's none).</param>
    /// <exception cref="XPathException">The regular expression or the flags are wrong.</exception>
    protected IRegularExpression? GetRegularExpression(ISequence[] args, int regexPos, int flagsPos)
    {
        if (args is null)
        {
            throw new ArgumentNullException(nameof(args));
        }
        if (_staticRegex is not null)
        {
            return _staticRegex;
        }
        var config = RetainedStaticContext.Configuration;
        var regexItem = args[regexPos].Head();
        if (regexItem is null)
        {
            // for XPath 4.0 tokenize() only
            if (RetainedStaticContext.PackageData.HostLanguageVersion >= 40)
            {
                return null;
            }
            throw new XPathException("Regular expression argument must not be an empty sequence (unless 4.0 is enabled)", "XPTY0004")
            {
                IsTypeError = true,
            };
        }
        var regexArg = regexItem.UnicodeStringValue;

        var version = RetainedStaticContext.PackageData.HostLanguageVersion;
        var flags = "";
        if (flagsPos < args.Length)
        {
            var flagsItem = args[flagsPos].Head(); // May generally be empty in XPath 4.0
            if (flagsItem is null && version < 40)
            {
                throw new XPathException("Flags argument must not be an empty sequence (unless 4.0 is enabled)", "XPTY0004")
                {
                    IsTypeError = true,
                };
            }
            flags = flagsItem is null ? "" : flagsItem.StringValue;
        }
        var hostLang = version >= 40 ? "XP40" : "XP31";
        if (config.XsdVersion == Configuration.Xsd11)
        {
            hostLang += "/XSD11";
        }
        var warnings = new List<string>(1);
        var regex = config.CompileRegularExpression(regexArg, flags, hostLang, warnings);

        if (!AllowRegexMatchingEmptyString() && regex.Matches(EmptyUnicodeString.Instance))
        {
            throw new XPathException("The regular expression must not be one that matches a zero-length string", "FORX0003");
        }
        return regex;
    }
}
