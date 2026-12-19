// Ported from net/sf/saxon/functions/Translate.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Om;
using Sagain.Str;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:translate()</c>.</summary>
/// <remarks>Java's <c>IntToIntMap</c> is a <see cref="Dictionary{TKey, TValue}"/>.</remarks>
internal class Translate : SystemFunction, IStatefulSystemFunction
{
    private Dictionary<int, int>? _staticMap;

    /// <inheritdoc/>
    /// <remarks>Builds the map now if the second and third arguments are literals; gives null.</remarks>
    public override Expression? FixArguments(params Expression[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        if (arguments[1] is StringLiteral s1 && arguments[2] is StringLiteral s2)
        {
            _staticMap = BuildMap(s1.StringValue, s2.StringValue);
        }
        return null;
    }

    /// <summary>The map built from literal arguments, or null.</summary>
    public IReadOnlyDictionary<int, int>? StaticMap => _staticMap;

    /// <summary>Translates a string.</summary>
    /// <param name="sv0">The string.</param>
    /// <param name="sv1">The characters to replace.</param>
    /// <param name="sv2">Their replacements.</param>
    public static StringValue DoTranslate(StringValue sv0, StringValue sv1, StringValue sv2)
    {
        if (sv0 is null)
        {
            throw new ArgumentNullException(nameof(sv0));
        }
        if (sv1 is null)
        {
            throw new ArgumentNullException(nameof(sv1));
        }
        if (sv2 is null)
        {
            throw new ArgumentNullException(nameof(sv2));
        }
        if (sv0.StringLength * sv1.StringLength > 1000)
        {
            return TranslateUsingMap(sv0, BuildMap(sv1, sv2));
        }
        var tb = TwineBuilder.Make(sv0.StringLength32);
        var s2len = sv2.StringLength;
        foreach (var c in sv0.CodePoints())
        {
            var j = sv1.Content.IndexOf(c, 0);
            if (j < s2len)
            {
                tb = tb.Append(j < 0 ? c : sv2.Content.CodePointAt(j));
            }
        }
        return new StringValue(tb.ToUnicodeString());
    }

    private static Dictionary<int, int> BuildMap(StringValue arg1, StringValue arg2)
    {
        var map = new Dictionary<int, int>(arg1.StringLength32);
        var arg2len = arg2.StringLength;
        long i = 0;
        foreach (var ch in arg1.CodePoints())
        {
            if (!map.ContainsKey(ch))
            {
                map[ch] = i >= arg2len ? -1 : arg2.Content.CodePointAt(i);
            }
            i++;
        }
        return map;
    }

    /// <summary>Translates a string with a map from each character to its replacement (-1 to drop it).</summary>
    /// <param name="input">The string.</param>
    /// <param name="map">The map.</param>
    public static StringValue TranslateUsingMap(StringValue input, IReadOnlyDictionary<int, int> map)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        if (map is null)
        {
            throw new ArgumentNullException(nameof(map));
        }
        var tb = TwineBuilder.Make(input.StringLength32);
        foreach (var c in input.CodePoints())
        {
            if (!map.TryGetValue(c, out var newchar))
            {
                newchar = c;
            }
            if (newchar != -1)
            {
                tb = tb.Append(newchar);
            }
        }
        return new StringValue(tb.ToUnicodeString());
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var sv0 = (StringValue?)arguments[0].Head();
        if (sv0 is null)
        {
            return StringValue.EmptyString;
        }
        if (_staticMap is not null)
        {
            return TranslateUsingMap(sv0, _staticMap);
        }
        var sv1 = (StringValue)arguments[1].Head()!;
        var sv2 = (StringValue)arguments[2].Head()!;
        return DoTranslate(sv0, sv1, sv2);
    }

    /// <inheritdoc/>
    public SystemFunction Copy()
    {
        var copy = (Translate)MakeFunction(FunctionName.LocalPart, RetainedStaticContext, Arity);
        copy._staticMap = _staticMap;
        return copy;
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new TranslateFnElaborator();

    /// <summary>Evaluates <c>translate()</c>.</summary>
    public class TranslateFnElaborator : ItemElaborator
    {
        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var fnc = (SystemFunctionCall)Expression;
            var fn = (Translate)fnc.TargetFunction;
            var arg0Eval = fnc.GetArg(0).MakeElaborator().ElaborateForItem();
            var arg1Eval = fnc.GetArg(1).MakeElaborator().ElaborateForItem();
            var arg2Eval = fnc.GetArg(2).MakeElaborator().ElaborateForItem();
            var staticMap = fn.StaticMap;
            if (staticMap is not null)
            {
                return context =>
                {
                    var s0 = (StringValue?)arg0Eval(context);
                    if (s0 is null || s0.IsEmpty)
                    {
                        return StringValue.EmptyString;
                    }
                    return TranslateUsingMap(s0, staticMap);
                };
            }
            return context =>
            {
                var s0 = (StringValue?)arg0Eval(context);
                if (s0 is null || s0.IsEmpty)
                {
                    return StringValue.EmptyString;
                }
                var s1 = (StringValue)arg1Eval(context)!;
                var s2 = (StringValue)arg2Eval(context)!;
                return DoTranslate(s0, s1, s2);
            };
        }
    }
}
