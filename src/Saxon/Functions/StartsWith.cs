// Ported from net/sf/saxon/functions/StartsWith.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:starts-with()</c>, with the collation bound.</summary>
internal class StartsWith : CollatingFunctionFixed
{
    /// <inheritdoc/>
    public override bool IsSubstringMatchingFunction => true;

    /// <inheritdoc/>
    public override Expression? MakeOptimizedFunctionCall(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo,
                                                          params Expression[] arguments)
    {
        if (ReferenceEquals(StringCollator, CodepointCollator.Instance))
        {
            return new CodepointCall(this, arguments);
        }
        return base.MakeOptimizedFunctionCall(visitor, contextInfo, arguments);
    }

    /// <summary>A call with the code point collation. (An anonymous class in the Java.)</summary>
    private sealed class CodepointCall : SystemFunctionCall.Optimized
    {
        public CodepointCall(StartsWith fn, Expression[] arguments)
            : base(fn, arguments)
        {
        }

        public override bool EffectiveBooleanValue(IXPathContext context)
        {
            var s0 = GetArg(0).EvaluateAsString(context).ToString();
            var s1 = GetArg(1).EvaluateAsString(context).ToString();
            return s0.StartsWith(s1, StringComparison.Ordinal);
        }
    }

    /// <summary>Whether <paramref name="arg0"/> starts with <paramref name="arg1"/>, by a collation.</summary>
    /// <param name="arg0">The string, or null.</param>
    /// <param name="arg1">The other string, or null.</param>
    /// <param name="collator">The collation.</param>
    public static bool DoStartsWith(UnicodeString? arg0, UnicodeString? arg1, ISubstringMatcher collator)
    {
        if (collator is null)
        {
            throw new ArgumentNullException(nameof(collator));
        }
        if (arg1 is null || arg1.IsEmpty || collator.IsEqualToEmpty(arg1))
        {
            return true;
        }
        if (arg0 is null || arg0.IsEmpty)
        {
            return false;
        }
        return collator.StartsWith(arg0, arg1);
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var s0 = GetUniStringArg(arguments[0]);
        var s1 = GetUniStringArg(arguments[1]);
        return BooleanValue.Get(DoStartsWith(s0, s1, (ISubstringMatcher)StringCollator!));
    }
}
