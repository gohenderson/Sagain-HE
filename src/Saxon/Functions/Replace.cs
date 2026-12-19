// Ported from net/sf/saxon/functions/Replace.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:replace()</c>.</summary>
internal class Replace : RegexFunction
{
    private bool _replacementChecked;
    private int _version = 20;

    /// <summary>Makes <c>replace()</c> with XPath 3.1's rules (a regex matching "" is FORX0003).</summary>
    public static Replace Make20() => new() { _version = 20 };

    /// <summary>Makes <c>replace()</c> with XPath 4.0's rules.</summary>
    public static Replace Make40() => new() { _version = 40 };

    /// <inheritdoc/>
    protected override bool AllowRegexMatchingEmptyString() => _version >= 40;

    /// <inheritdoc/>
    /// <remarks>Checks a literal replacement string now, unless the flags may be "q".</remarks>
    public override Expression MakeFunctionCall(params Expression[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var doEarlyReplacementCheck = true;
        if (arguments.Length >= 4)
        {
            if (arguments[3] is StringLiteral flagsLiteral)
            {
                var flags = flagsLiteral.Stringify();
                if (flags.IndexOf('q') >= 0 || flags.IndexOf(';') >= 0)
                {
                    doEarlyReplacementCheck = false;
                }
            }
            else
            {
                doEarlyReplacementCheck = false;
            }
        }
        if (arguments[2] is StringLiteral repLiteral && doEarlyReplacementCheck)
        {
            // Do early checking of the replacement expression if known statically
            if (CheckReplacement(repLiteral.UnicodeString) is null)
            {
                _replacementChecked = true;
            }
        }
        return base.MakeFunctionCall(arguments);
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var arg0 = (StringValue?)arguments[0].Head();
        var input = arg0 is null ? EmptyUnicodeString.Instance : arg0.UnicodeStringValue;
        var re = GetRegularExpression(arguments, 1, 3)!;
        var replacementArg = arguments[2].Head();
        UnicodeString? replacement = null;
        Func<UnicodeString, UnicodeString[], UnicodeString>? action = null;
        if (replacementArg is StringValue)
        {
            replacement = replacementArg.UnicodeStringValue;
        }
        else if (replacementArg is IFunctionItem actionFn)
        {
            action = (matched, groups) =>
            {
                var groupItems = new List<IItem>(groups.Length);
                foreach (var group in groups)
                {
                    groupItems.Add(new StringValue(group, BuiltInAtomicType.UntypedAtomic));
                }
                var result = actionFn.Call(context,
                [
                    new StringValue(matched, BuiltInAtomicType.UntypedAtomic),
                    SequenceExtent.MakeSequenceExtent(groupItems),
                ]);
                var resultItem = result.Head();
                return resultItem is null ? EmptyUnicodeString.Instance : resultItem.UnicodeStringValue;
            };
        }
        if (replacement is not null && !_replacementChecked && re.Flags.IndexOf('q') < 0 && !re.IsPlatformNative)
        {
            // if it is a string literal, the check was done at compile time
            var msg = CheckReplacement(replacement);
            if (msg is not null)
            {
                throw new XPathException(msg, "FORX0004", context);
            }
        }
        if (replacement is not null)
        {
            return new StringValue(re.Replace(input, replacement));
        }
        if (action is not null)
        {
            return new StringValue(re.ReplaceWith(input, action));
        }
        return new StringValue(re.Replace(input, EmptyUnicodeString.Instance));
    }

    /// <summary>Checks a replacement string: null if it's right, or else what's wrong.</summary>
    /// <param name="rep">The replacement string.</param>
    public static string? CheckReplacement(UnicodeString rep)
    {
        if (rep is null)
        {
            throw new ArgumentNullException(nameof(rep));
        }
        for (long i = 0; i < rep.Length; i++)
        {
            var c = rep.CodePointAt(i);
            if (c == '$')
            {
                if (i + 1 < rep.Length)
                {
                    var next = rep.CodePointAt(++i);
                    if (next < '0' || next > '9')
                    {
                        return "Invalid replacement string in replace(): $ sign must be followed by digit 0-9";
                    }
                }
                else
                {
                    return "Invalid replacement string in replace(): $ sign at end of string";
                }
            }
            else if (c == '\\')
            {
                if (i + 1 < rep.Length)
                {
                    var next = rep.CodePointAt(++i);
                    if (next != '\\' && next != '$')
                    {
                        return "Invalid replacement string in replace(): \\ character must be followed by \\ or $";
                    }
                }
                else
                {
                    return "Invalid replacement string in replace(): \\ character at end of string";
                }
            }
        }
        return null;
    }
}
