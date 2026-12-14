// Ported from net/sf/saxon/expr/NumberSequenceFormatter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using System.Globalization;
using System.Numerics;
using Saxon.Expr.Elab;
using Saxon.Expr.Number;
using Saxon.Expr.Parser;
using Saxon.Functions;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Str;
using Saxon.Trace;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Expr;

/// <summary>
/// The formatting half of <c>xsl:number</c>: it formats a sequence of numbers (the place
/// marker that <see cref="Instruct.NumberInstruction"/> computes, or the <c>value</c>
/// attribute's) as a string, using the <c>format</c>, <c>grouping-size</c>,
/// <c>grouping-separator</c>, <c>letter-value</c>, <c>ordinal</c>, <c>start-at</c> and
/// <c>lang</c> attributes.
/// </summary>
internal class NumberSequenceFormatter : Expression
{
    private static readonly System.Text.RegularExpressions.Regex JavaWhitespace = new("[ \t\n\u000B\f\r]+");

    private readonly Operand? _valueOp;
    private readonly Operand? _formatOp;
    private readonly Operand? _groupSizeOp;
    private readonly Operand? _groupSeparatorOp;
    private readonly Operand? _letterValueOp;
    private readonly Operand? _ordinalOp;
    private readonly Operand _startAtOp;
    private readonly Operand? _langOp;
    private readonly NumberFormatter? _formatter;
    private INumberer? _numberer;
    private readonly bool _backwardsCompatible;

    /// <summary>Makes the expression.</summary>
    /// <param name="value">The numbers to format.</param>
    /// <param name="format">The format, or null.</param>
    /// <param name="groupSize">The grouping size, or null.</param>
    /// <param name="groupSeparator">The grouping separator, or null.</param>
    /// <param name="letterValue">The letter value, or null.</param>
    /// <param name="ordinal">The ordinal attribute, or null.</param>
    /// <param name="startAt">The start-at value.</param>
    /// <param name="lang">The language, or null.</param>
    /// <param name="formatter">The formatter, if the format is known statically; or null.</param>
    /// <param name="backwardsCompatible">Whether XSLT 1.0 compatibility mode applies.</param>
    public NumberSequenceFormatter(Expression? value, Expression? format, Expression? groupSize, Expression? groupSeparator,
                                   Expression? letterValue, Expression? ordinal, Expression startAt, Expression? lang,
                                   NumberFormatter? formatter, bool backwardsCompatible)
    {
        if (value is not null)
        {
            _valueOp = new Operand(this, value, OperandRole.SingleAtomic);
        }
        if (format is not null)
        {
            _formatOp = new Operand(this, format, OperandRole.SingleAtomic);
        }
        if (groupSize is not null)
        {
            _groupSizeOp = new Operand(this, groupSize, OperandRole.SingleAtomic);
        }
        if (groupSeparator is not null)
        {
            _groupSeparatorOp = new Operand(this, groupSeparator, OperandRole.SingleAtomic);
        }
        if (letterValue is not null)
        {
            _letterValueOp = new Operand(this, letterValue, OperandRole.SingleAtomic);
        }
        if (ordinal is not null)
        {
            _ordinalOp = new Operand(this, ordinal, OperandRole.SingleAtomic);
        }
        _startAtOp = new Operand(this, startAt, OperandRole.SingleAtomic);
        if (lang is not null)
        {
            _langOp = new Operand(this, lang, OperandRole.SingleAtomic);
        }
        _formatter = formatter;
        _backwardsCompatible = backwardsCompatible;
        if (formatter is null && format is StringLiteral formatLiteral)
        {
            _formatter = new NumberFormatter();
            _formatter.Prepare(formatLiteral.Stringify());
        }
    }

    /// <inheritdoc/>
    public override Expression Simplify()
    {
        if (_valueOp is not null && !_valueOp.ChildExpression.ItemType.IsPlainType)
        {
            _valueOp.ChildExpression = Atomizer.MakeAtomizer(_valueOp.ChildExpression, null);
        }
        PreallocateNumberer(Configuration);
        return base.Simplify();
    }

    /// <summary>Makes the numberer now, if the language is known statically.</summary>
    /// <param name="config">The configuration.</param>
    /// <exception cref="XPathException">The language isn't a valid language code (XTDE0030).</exception>
    public void PreallocateNumberer(Configuration config)
    {
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        if (_langOp is null)
        {
            _numberer = config.MakeNumberer(null, null);
        }
        else if (_langOp.ChildExpression is StringLiteral langLiteral)
        {
            var language = langLiteral.Stringify();
            if (language.Length != 0)
            {
                var vf = StringConverter.StringToLanguage.Instance.Validate(StringView.Tidy(language));
                if (vf is not null)
                {
                    _langOp.ChildExpression = new StringLiteral(StringValue.EmptyString);
                    throw new XPathException("The lang attribute must be a valid language code", "XTDE0030")
                        .WithLocation(Location);
                }
            }
            _numberer = config.MakeNumberer(language, null);
        }
        // else we allocate a numberer at run-time
    }

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() =>
        OperandSparseList(_valueOp, _formatOp, _groupSizeOp, _groupSeparatorOp, _letterValueOp, _ordinalOp, _startAtOp, _langOp);

    private static bool IsFixed(Operand? op) => op is null || op.ChildExpression is Literal;

    private bool HasFixedOperands()
    {
        foreach (var o in Operands())
        {
            if (!IsFixed(o))
            {
                return false;
            }
        }
        return true;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        OptimizeChildren(visitor, contextInfo);
        if (HasFixedOperands())
        {
            var val = EvaluateItem(visitor.StaticContext.MakeEarlyEvaluationContext())!;
            var literal = new StringLiteral((StringValue)val);
            ExpressionTool.CopyLocationInfo(this, literal);
            return literal;
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new NumberSequenceFormatter(
            _valueOp?.ChildExpression.Copy(rebindings), _formatOp?.ChildExpression.Copy(rebindings),
            _groupSizeOp?.ChildExpression.Copy(rebindings), _groupSeparatorOp?.ChildExpression.Copy(rebindings),
            _letterValueOp?.ChildExpression.Copy(rebindings), _ordinalOp?.ChildExpression.Copy(rebindings),
            _startAtOp.ChildExpression.Copy(rebindings), _langOp?.ChildExpression.Copy(rebindings),
            _formatter, _backwardsCompatible);
        ExpressionTool.CopyLocationInfo(this, exp);
        return exp;
    }

    /// <inheritdoc/>
    public override IItemType ItemType => BuiltInAtomicType.String;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override int GetImplementationMethod() => EvaluateMethod;

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) =>
        new StringValue(MakeElaborator().ElaborateForUnicodeString(true)(context)!);

    /// <summary>
    /// The integers of a <c>start-at</c> value, separated by whitespace (as Java's
    /// <c>String.split</c> and <c>Integer.parseInt</c> read them).
    /// </summary>
    /// <param name="value">The value.</param>
    /// <exception cref="XPathException">A component isn't an integer, or there is none (XTDE0030).</exception>
    public IList<int> ParseStartAtValue(string value)
    {
        var list = new List<int>();
        var tokens = new List<string>(JavaWhitespace.Split(value ?? throw new ArgumentNullException(nameof(value))));
        // Java's split drops trailing empty strings
        while (tokens.Count > 1 && tokens[tokens.Count - 1].Length == 0)
        {
            tokens.RemoveAt(tokens.Count - 1);
        }
        foreach (var tok in tokens)
        {
            if (!int.TryParse(tok, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n))
            {
                throw new XPathException("Invalid start-at value: non-integer component {" + tok + "}")
                    .WithErrorCode("XTDE0030")
                    .WithLocation(Location);
            }
            list.Add(n);
        }
        if (list.Count == 0)
        {
            throw new XPathException("Invalid start-at value: no numeric components found")
                .WithErrorCode("XTDE0030").WithLocation(Location);
        }
        return list;
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new NumberSequenceFormatterElaborator();

    private sealed class NumberSequenceFormatterElaborator : StringElaborator
    {
        public override UnicodeStringEvaluator ElaborateForUnicodeString(bool zeroLengthWhenAbsent)
        {
            var expr = (NumberSequenceFormatter)Expression;
            var startAtEvaluator = expr._startAtOp.ChildExpression.MakeElaborator().ElaborateForString(true);
            var valueEvaluator = expr._valueOp!.ChildExpression.MakeElaborator().ElaborateForPull();
            var groupSizeEvaluator = expr._groupSizeOp?.ChildExpression.MakeElaborator().ElaborateForString(true);
            var groupSeparatorEvaluator = expr._groupSeparatorOp?.ChildExpression.MakeElaborator().ElaborateForString(true);
            var langEvaluator = expr._langOp?.ChildExpression.MakeElaborator().ElaborateForString(true);
            var ordinalEvaluator = expr._ordinalOp?.ChildExpression.MakeElaborator().ElaborateForString(true);
            var letterValueEvaluator = expr._letterValueOp?.ChildExpression.MakeElaborator().ElaborateForString(true);
            var formatEvaluator = expr._formatter is not null
                ? null
                : expr._formatOp!.ChildExpression.MakeElaborator().ElaborateForString(true);
            return context =>
            {
                // the numbers: longs, BigIntegers, or strings for values that aren't numbers
                var vec = new List<object>(4);
                var rules = context.Configuration.ConversionRules;
                var startAv = startAtEvaluator(context)!;
                var startValues = expr.ParseStartAtValue(startAv);
                using var iter = valueEvaluator(context);
                var pos = 0;
                while (iter.Next() is AtomicValue val)
                {
                    if (expr._backwardsCompatible && vec.Count != 0)
                    {
                        break;
                    }
                    var startValue = startValues.Count > pos ? startValues[pos] : startValues[startValues.Count - 1];
                    pos++;
                    try
                    {
                        var num = val as NumericValue ?? Number_1.Convert(val, context.Configuration);
                        if (num.IsNaN)
                        {
                            throw new XPathException("NaN"); // thrown to be caught
                        }
                        num = num.Round(0);
                        if (num.CompareTo(Int64Value.MaxLong) > 0)
                        {
                            var bi = ((IntegerValue)Converter.Convert(num, BuiltInAtomicType.Integer, rules)).AsBigInteger();
                            if (startValue != 1)
                            {
                                bi += new BigInteger(startValue - 1);
                            }
                            vec.Add(bi);
                        }
                        else
                        {
                            if (num.CompareTo(Int64Value.Zero) < 0)
                            {
                                throw new XPathException("The numbers to be formatted must not be negative");
                            }
                            var i = ((NumericValue)Converter.Convert(num, BuiltInAtomicType.Integer, rules)).ToLong();
                            i += startValue - 1;
                            vec.Add(i);
                        }
                    }
                    catch (XPathException err)
                    {
                        if (expr._backwardsCompatible)
                        {
                            vec.Add("NaN");
                        }
                        else
                        {
                            vec.Add(val.UnicodeStringValue);
                            throw new XPathException("Cannot convert supplied value to an integer. " + err.Message)
                                .WithErrorCode("XTDE0980")
                                .WithLocation(expr.Location)
                                .WithXPathContext(context);
                        }
                    }
                }
                if (expr._backwardsCompatible && vec.Count == 0)
                {
                    vec.Add("NaN");
                }
                var gpsize = 0;
                var gpseparator = "";
                string? ordinalVal = null;
                if (groupSizeEvaluator is not null)
                {
                    var g = groupSizeEvaluator(context)!;
                    if (!int.TryParse(g, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out gpsize))
                    {
                        throw new XPathException("grouping-size must be numeric")
                            .WithXPathContext(context)
                            .WithErrorCode("XTDE0030")
                            .WithLocation(expr.Location);
                    }
                }
                if (groupSeparatorEvaluator is not null)
                {
                    gpseparator = groupSeparatorEvaluator(context)!;
                }
                if (ordinalEvaluator is not null)
                {
                    ordinalVal = ordinalEvaluator(context);
                }
                var numb = expr._numberer;
                if (numb is null)
                {
                    if (langEvaluator is null)
                    {
                        numb = context.Configuration.MakeNumberer(null, null);
                    }
                    else
                    {
                        var language = langEvaluator(context)!;
                        var vf = StringConverter.StringToLanguage.Instance.Validate(StringView.Tidy(language));
                        if (vf is not null)
                        {
                            throw new XPathException("The lang attribute of xsl:number must be a valid language code", "XTDE0030");
                        }
                        numb = context.Configuration.MakeNumberer(language, null);
                    }
                }
                string letterVal;
                if (letterValueEvaluator is null)
                {
                    letterVal = "";
                }
                else
                {
                    letterVal = letterValueEvaluator(context)!;
                    if (letterVal is not ("alphabetic" or "traditional"))
                    {
                        throw new XPathException("letter-value must be \"traditional\" or \"alphabetic\"")
                            .WithXPathContext(context)
                            .WithErrorCode("XTDE0030")
                            .WithLocation(expr.Location);
                    }
                }
                NumberFormatter nf;
                if (expr._formatter is null)
                {
                    // format not known until run-time
                    nf = new NumberFormatter();
                    nf.Prepare(formatEvaluator!(context)!);
                }
                else
                {
                    nf = expr._formatter;
                }
                return nf.Format(vec, gpsize, gpseparator, letterVal, ordinalVal, numb);
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("numSeqFmt", this);
        if (_backwardsCompatible)
        {
            output.EmitAttribute("flags", "1");
        }
        ExportOperand(output, "value", _valueOp);
        ExportOperand(output, "format", _formatOp);
        ExportOperand(output, "startAt", _startAtOp);
        ExportOperand(output, "lang", _langOp);
        ExportOperand(output, "ordinal", _ordinalOp);
        ExportOperand(output, "gpSep", _groupSeparatorOp);
        ExportOperand(output, "gpSize", _groupSizeOp);
        output.EndElement();
    }

    private static void ExportOperand(ExpressionPresenter output, string role, Operand? op)
    {
        if (op is not null)
        {
            output.SetChildRole(role);
            op.ChildExpression.Export(output);
        }
    }
}
