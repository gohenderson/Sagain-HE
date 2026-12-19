// Ported from net/sf/saxon/style/AttributeValueTemplate.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>
/// Compiles an attribute value template (or a text value template, or a shadow attribute): a
/// string with XPath expressions in curly braces.
/// </summary>
internal static class AttributeValueTemplate
{
    /// <summary>Compiles a value template into an expression that gives its string value.</summary>
    /// <param name="avt">The template.</param>
    /// <param name="env">The static context.</param>
    /// <exception cref="XPathException">A static error (XTSE0370 or XTSE0350 for unbalanced braces).</exception>
    public static Expression Make(string avt, IStaticContext env)
    {
        if (avt is null)
        {
            throw new ArgumentNullException(nameof(avt));
        }
        if (env is null)
        {
            throw new ArgumentNullException(nameof(env));
        }
        var components = new List<Expression>(5);
        var len = avt.Length;
        var last = 0;
        while (last < len)
        {
            var nextSingleLeftBrace = avt.IndexOf("{", last, StringComparison.Ordinal);
            var nextDoubleLeftBrace = avt.IndexOf("{{", last, StringComparison.Ordinal);
            var nextSingleRightBrace = avt.IndexOf("}", last, StringComparison.Ordinal);
            var nextDoubleRightBrace = avt.IndexOf("}}", last, StringComparison.Ordinal);

            if ((nextSingleLeftBrace < 0 || len < nextSingleLeftBrace) && (nextSingleRightBrace < 0 || len < nextSingleRightBrace))
            {
                // found end of string
                AddStringComponent(components, avt, last, len);
                break;
            }
            if (nextSingleRightBrace >= 0 && (nextSingleLeftBrace < 0 || nextSingleRightBrace < nextSingleLeftBrace))
            {
                // found a "}"
                if (nextSingleRightBrace != nextDoubleRightBrace)
                {
                    // a "}" that isn't a "}}"
                    throw new XPathException("Closing curly brace in attribute value template \"" + avt.Substring(0, len) + "\" must be doubled")
                        .WithErrorCode("XTSE0370").AsStaticError();
                }
                AddStringComponent(components, avt, last, nextSingleRightBrace + 1);
                last = nextSingleRightBrace + 2;
            }
            else if (nextDoubleLeftBrace >= 0 && nextDoubleLeftBrace == nextSingleLeftBrace)
            {
                // found a doubled "{{"
                AddStringComponent(components, avt, last, nextDoubleLeftBrace + 1);
                last = nextDoubleLeftBrace + 2;
            }
            else
            {
                // found a single "{"
                if (nextSingleLeftBrace > last)
                {
                    AddStringComponent(components, avt, last, nextSingleLeftBrace);
                }
                var parser = new XPathParser(env) { IsAllowAbsentExpression = true };
                var exp = parser.Parse(avt, nextSingleLeftBrace + 1, Tokenizer.ClosingCurly, env);
                exp.SetRetainedStaticContext(env.MakeRetainedStaticContext());
                exp = exp.Simplify();
                last = parser.Tokenizer.InputOffset + 1;
                if (last > avt.Length)
                {
                    throw new XPathException("Missing closing '}' after expression in value template `" + avt + "`", "XTSE0350");
                }
                var elem = ExpressionContext.GetXsltElement(env);
                if (elem is XSLAnalyzeString && IsIntegerOrIntegerPair(exp))
                {
                    env.IssueWarning("Found {" + ShowIntegers(exp) + "} in regex attribute: perhaps {{" +
                                     ShowIntegers(exp) + "}} was intended? (The attribute is an AVT, so curly braces should be doubled)",
                        SaxonErrorCode.SXWN9036, exp.Location);
                }
                if (env.IsInBackwardsCompatibleMode)
                {
                    components.Add(MakeFirstItem(exp, env));
                }
                else
                {
                    components.Add(XSLLeafNodeConstructor.MakeSimpleContentConstructor(
                        exp, new StringLiteral(StringValue.SingleSpace), env).Simplify());
                }
            }
        }

        Expression result;
        if (components.Count == 0)
        {
            result = new StringLiteral(StringValue.EmptyString);
        }
        else if (components.Count == 1)
        {
            result = components[0].Simplify();
        }
        else
        {
            result = SystemFunction.MakeCall("concat", new RetainedStaticContext(env), components.ToArray()).Simplify();
        }
        result.SetLocation(env.ContainingLocation);
        return result;
    }

    // Whether the expression is an integer literal or a literal pair of integers, which in the
    // regex of xsl:analyze-string was probably meant as a regex quantifier.
    private static bool IsIntegerOrIntegerPair(Expression exp)
    {
        if (exp is Literal lit)
        {
            var val = lit.GroundedValue;
            if (val is IntegerValue)
            {
                return true;
            }
            if (val.Length == 2)
            {
                return val.ItemAt(0) is IntegerValue && val.ItemAt(1) is IntegerValue;
            }
        }
        return false;
    }

    // The integer or pair of integers of such a literal, for the warning.
    private static string ShowIntegers(Expression exp)
    {
        if (exp is Literal lit)
        {
            var val = lit.GroundedValue;
            if (val is IntegerValue)
            {
                return val.ToString()!;
            }
            if (val.Length == 2 && val.ItemAt(0) is IntegerValue i0 && val.ItemAt(1) is IntegerValue i1)
            {
                return i0 + "," + i1;
            }
        }
        return "";
    }

    private static void AddStringComponent(List<Expression> components, string avt, int start, int end)
    {
        if (start < end)
        {
            components.Add(new StringLiteral(avt.Substring(start, end - start)));
        }
    }

    /// <summary>
    /// The first item of an expression's value, atomized and converted to a string: how an
    /// expression in an attribute value template is treated in backwards-compatible mode.
    /// </summary>
    /// <param name="exp">The expression.</param>
    /// <param name="env">The static context.</param>
    public static Expression MakeFirstItem(Expression exp, IStaticContext env)
    {
        if (exp is null)
        {
            throw new ArgumentNullException(nameof(exp));
        }
        if (env is null)
        {
            throw new ArgumentNullException(nameof(env));
        }
        if (Literal.IsEmptySequence(exp))
        {
            return exp;
        }
        var th = env.Configuration.TypeHierarchy;
        if (!exp.ItemType.IsPlainType)
        {
            exp = Atomizer.MakeAtomizer(exp, null);
        }
        if (Cardinality.AllowsMany(exp.Cardinality))
        {
            exp = FirstItemExpression.MakeFirstItemExpression(exp);
        }
        if (!th.IsSubType(exp.ItemType, BuiltInAtomicType.String))
        {
            var asc = new AtomicSequenceConverter(exp, BuiltInAtomicType.String);
            asc.AllocateConverterStatically(env.Configuration, false);
            exp = asc;
        }
        return exp;
    }
}
