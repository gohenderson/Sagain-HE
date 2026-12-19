// Ported from net/sf/saxon/functions/Substring.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Numerics;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:substring()</c>, with two or three arguments.</summary>
internal class Substring : SystemFunction
{
    /// <inheritdoc/>
    /// <remarks>Drops a call on <c>number()</c> around an integer start or length.</remarks>
    public override Expression TypeCheckCaller(FunctionCall caller, ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (caller is null)
        {
            throw new ArgumentNullException(nameof(caller));
        }
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var e2 = base.TypeCheckCaller(caller, visitor, contextInfo);
        if (!ReferenceEquals(e2, caller))
        {
            return e2;
        }
        var th = visitor.Configuration.TypeHierarchy;
        if (caller.GetArg(1).IsCallOn<Number_1>())
        {
            var a1 = ((StaticFunctionCall)caller.GetArg(1)).GetArg(0);
            if (th.IsSubType(a1.ItemType, BuiltInAtomicType.Integer))
            {
                caller.SetArg(1, a1);
            }
        }
        if (Arity > 2 && caller.GetArg(2).IsCallOn<Number_1>())
        {
            var a2 = ((StaticFunctionCall)caller.GetArg(2)).GetArg(0);
            if (th.IsSubType(a2.ItemType, BuiltInAtomicType.Integer))
            {
                caller.SetArg(2, a2);
            }
        }
        return caller;
    }

    /// <summary>The substring from a position to the end.</summary>
    /// <param name="sv">The string.</param>
    /// <param name="start">The position of the first character (from 1).</param>
    public static StringValue DoSubstring(StringValue sv, NumericValue start)
    {
        if (sv is null)
        {
            throw new ArgumentNullException(nameof(sv));
        }
        if (start is null)
        {
            throw new ArgumentNullException(nameof(start));
        }
        var slength = sv.StringLength;
        long lstart;
        if (start is Int64Value iv)
        {
            lstart = iv.ToLong();
            if (lstart > slength)
            {
                return StringValue.EmptyString;
            }
            else if (lstart <= 0)
            {
                lstart = 1;
            }
        }
        else
        {
            if (start.IsNaN)
            {
                return StringValue.EmptyString;
            }
            else if (start.Signum <= 0)
            {
                return sv;
            }
            else if (start.CompareTo(slength) > 0)
            {
                return StringValue.EmptyString;
            }
            else
            {
                lstart = JavaNumbers.Round(start.ToDouble());
            }
        }
        if (lstart > slength)
        {
            return StringValue.EmptyString;
        }
        return new StringValue(sv.Content.Substring((int)lstart - 1, slength));
    }

    /// <summary>The substring of a given length from a position.</summary>
    /// <param name="sv">The string.</param>
    /// <param name="start">The position of the first character (from 1).</param>
    /// <param name="len">The number of characters.</param>
    public static StringValue DoSubstring(StringValue sv, NumericValue start, NumericValue len)
    {
        if (sv is null)
        {
            throw new ArgumentNullException(nameof(sv));
        }
        if (start is null)
        {
            throw new ArgumentNullException(nameof(start));
        }
        if (len is null)
        {
            throw new ArgumentNullException(nameof(len));
        }
        var slength = sv.StringLength;
        long lstart;
        if (start is Int64Value iv)
        {
            lstart = iv.ToLong();
            if (lstart > slength)
            {
                return StringValue.EmptyString;
            }
        }
        else
        {
            if (start.IsNaN)
            {
                return StringValue.EmptyString;
            }
            else if (start.CompareTo(slength) > 0)
            {
                return StringValue.EmptyString;
            }
            else
            {
                var dstart = start.ToDouble();
                lstart = double.IsInfinity(dstart) ? -int.MaxValue : JavaNumbers.Round(dstart);
            }
        }
        long llen;
        if (len is Int64Value lv)
        {
            llen = lv.ToLong();
            if (llen <= 0)
            {
                return StringValue.EmptyString;
            }
        }
        else
        {
            if (len.IsNaN)
            {
                return StringValue.EmptyString;
            }
            if (len.Signum <= 0)
            {
                return StringValue.EmptyString;
            }
            var dlen = len.ToDouble();
            llen = double.IsInfinity(dlen) ? int.MaxValue : JavaNumbers.Round(len.ToDouble());
        }
        var lend = lstart + llen;
        if (lend < lstart)
        {
            return StringValue.EmptyString;
        }
        var a1 = unchecked((int)lstart) - 1;
        if (a1 >= slength)
        {
            return StringValue.EmptyString;
        }
        long a2 = Math.Min(slength, unchecked((int)lend) - 1);
        if (a1 < 0)
        {
            if (a2 < 0)
            {
                return StringValue.EmptyString;
            }
            a1 = 0;
        }
        return new StringValue(sv.Content.Substring(a1, a2));
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var arg0 = (StringValue?)arguments[0].Head();
        if (arg0 is null)
        {
            return StringValue.EmptyString;
        }
        var arg1 = (NumericValue)arguments[1].Head()!;
        if (arguments.Length == 2)
        {
            return DoSubstring(arg0, arg1);
        }
        var arg2 = (NumericValue?)arguments[2].Head();
        if (arg2 is null)
        {
            if (RetainedStaticContext.PackageData.HostLanguageVersion < 40)
            {
                throw EmptyLengthError();
            }
            return DoSubstring(arg0, arg1);
        }
        return DoSubstring(arg0, arg1, arg2);
    }

    private static XPathException EmptyLengthError() =>
        new XPathException("3rd argument of substring() must not be an empty sequence (unless 4.0 is enabled)", "XPTY0004")
        {
            IsTypeError = true,
        };

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new SubstringFnElaborator();

    /// <summary>Evaluates <c>substring()</c>.</summary>
    public class SubstringFnElaborator : ItemElaborator
    {
        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var fnc = (SystemFunctionCall)Expression;
            var arg0Eval = fnc.GetArg(0).MakeElaborator().ElaborateForItem();
            var arg1Eval = fnc.GetArg(1).MakeElaborator().ElaborateForItem();
            var nullable = Cardinality.AllowsZero(fnc.GetArg(0).Cardinality);
            if (fnc.Arity == 2)
            {
                return context =>
                {
                    var sv = (StringValue?)arg0Eval(context);
                    if (nullable && sv is null)
                    {
                        return StringValue.EmptyString;
                    }
                    var start = (NumericValue)arg1Eval(context)!;
                    return DoSubstring(sv!, start);
                };
            }
            var arg2Eval = fnc.GetArg(2).MakeElaborator().ElaborateForItem();
            var disallowEmpty = fnc.RetainedStaticContext!.PackageData.HostLanguageVersion < 40;
            return context =>
            {
                var sv = (StringValue?)arg0Eval(context);
                if (nullable && sv is null)
                {
                    return StringValue.EmptyString;
                }
                var start = (NumericValue)arg1Eval(context)!;
                var len = (NumericValue?)arg2Eval(context);
                if (len is null)
                {
                    if (disallowEmpty)
                    {
                        throw EmptyLengthError();
                    }
                    return DoSubstring(sv!, start);
                }
                return DoSubstring(sv!, start, len);
            };
        }
    }
}
