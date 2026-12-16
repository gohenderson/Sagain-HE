// Ported from net/sf/saxon/expr/Calculator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Diagnostics.CodeAnalysis;
using Sagain.Expr.Parser;
using Sagain.Numerics;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// Arithmetic on atomic values: one calculator for each operator and pair of primitive operand
/// types, found with <see cref="GetCalculator"/>.
/// </summary>
/// <remarks>
/// <para>The Java's <c>XPathContext</c> argument, used only for the implicit timezone and error
/// locations, may be null here. Float arithmetic casts each result to <c>float</c>, so that it is
/// rounded to single precision as in Java on every runtime.</para>
/// <para>The calculator names (<see cref="Code"/>) and sets are as in the Java, for exported
/// packages.</para>
/// </remarks>
[SuppressMessage("Design", "CA1034:Nested types should not be visible", Justification = "The calculators are the Java's public nested classes.")]
internal abstract class Calculator
{
    /// <summary>The operator <c>+</c>.</summary>
    public const int PlusOp = 0;

    /// <summary>The operator <c>-</c>.</summary>
    public const int MinusOp = 1;

    /// <summary>The operator <c>*</c>.</summary>
    public const int TimesOp = 2;

    /// <summary>The operator <c>div</c>.</summary>
    public const int DivOp = 3;

    /// <summary>The operator <c>mod</c>.</summary>
    public const int ModOp = 4;

    /// <summary>The operator <c>idiv</c>.</summary>
    public const int IdivOp = 5;

    private static readonly OperatorSymbol[] Tokens =
    {
        OperatorSymbol.Plus, OperatorSymbol.Minus, OperatorSymbol.Times, OperatorSymbol.Div, OperatorSymbol.Mod, OperatorSymbol.IDiv,
    };

    /// <summary>The operator symbol for an operator code such as <see cref="PlusOp"/>.</summary>
    /// <param name="op">The operator code.</param>
    public static OperatorSymbol GetArithmeticOperatorSymbol(int op) => Tokens[op];

    /// <summary>The calculator's short code, such as "i+i" for integer plus integer.</summary>
    public string Code => GetType().Name
        .Replace("Any", "a")
        .Replace("Double", "d")
        .Replace("Float", "f")
        .Replace("Decimal", "c")
        .Replace("Integer", "i")
        .Replace("Numeric", "n")
        .Replace("DateTime", "t")
        .Replace("Duration", "u")
        .Replace("Plus", "+")
        .Replace("Minus", "-")
        .Replace("Times", "*")
        .Replace("Div", "/")
        .Replace("Idiv", "~")
        .Replace("Mod", "%");

    /// <summary>Computes the result.</summary>
    /// <param name="a">The first operand.</param>
    /// <param name="b">The second operand.</param>
    /// <param name="c">The dynamic context, if any.</param>
    /// <exception cref="XPathException">The operation fails, such as division by zero.</exception>
    public abstract AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c);

    /// <summary>The type of the result, given the operands' types.</summary>
    /// <param name="typeA">The first operand's type.</param>
    /// <param name="typeB">The second operand's type.</param>
    public abstract IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB);

    /// <summary>The calculators for any types, which choose at run time.</summary>
    public static readonly IReadOnlyList<Calculator?> AnyAny = Array.AsReadOnly(new Calculator?[]
    {
        new AnyPlusAny(), new AnyMinusAny(), new AnyTimesAny(), new AnyDivAny(), new AnyModAny(), new AnyIdivAny(),
    });

    /// <summary>The calculators for two doubles.</summary>
    public static readonly IReadOnlyList<Calculator?> DoubleDouble = Array.AsReadOnly(new Calculator?[]
    {
        new DoublePlusDouble(), new DoubleMinusDouble(), new DoubleTimesDouble(), new DoubleDivDouble(), new DoubleModDouble(), new DoubleIdivDouble(),
    });

    /// <summary>The calculators for two floats.</summary>
    public static readonly IReadOnlyList<Calculator?> FloatFloat = Array.AsReadOnly(new Calculator?[]
    {
        new FloatPlusFloat(), new FloatMinusFloat(), new FloatTimesFloat(), new FloatDivFloat(), new FloatModFloat(), new FloatIdivFloat(),
    });

    /// <summary>The calculators for two decimals.</summary>
    public static readonly IReadOnlyList<Calculator?> DecimalDecimal = Array.AsReadOnly(new Calculator?[]
    {
        new DecimalPlusDecimal(), new DecimalMinusDecimal(), new DecimalTimesDecimal(), new DecimalDivDecimal(), new DecimalModDecimal(), new DecimalIdivDecimal(),
    });

    /// <summary>The calculators for two integers.</summary>
    public static readonly IReadOnlyList<Calculator?> IntegerInteger = Array.AsReadOnly(new Calculator?[]
    {
        new IntegerPlusInteger(), new IntegerMinusInteger(), new IntegerTimesInteger(), new IntegerDivInteger(), new IntegerModInteger(), new IntegerIdivInteger(),
    });

    /// <summary>The calculators for two dates, times or dateTimes (only subtraction).</summary>
    public static readonly IReadOnlyList<Calculator?> DateTimeDateTime = Array.AsReadOnly(new Calculator?[]
    {
        null, new DateTimeMinusDateTime(), null, null, null, null,
    });

    /// <summary>The calculators for a date, time or dateTime and a duration.</summary>
    public static readonly IReadOnlyList<Calculator?> DateTimeDuration = Array.AsReadOnly(new Calculator?[]
    {
        new DateTimePlusDuration(), new DateTimeMinusDuration(), null, null, null, null,
    });

    /// <summary>The calculators for a duration and a date, time or dateTime.</summary>
    public static readonly IReadOnlyList<Calculator?> DurationDateTime = Array.AsReadOnly(new Calculator?[]
    {
        new DurationPlusDateTime(), null, null, null, null, null,
    });

    /// <summary>The calculators for two durations.</summary>
    public static readonly IReadOnlyList<Calculator?> DurationDuration = Array.AsReadOnly(new Calculator?[]
    {
        new DurationPlusDuration(), new DurationMinusDuration(), null, new DurationDivDuration(), null, null,
    });

    /// <summary>The calculators for a duration and a number.</summary>
    public static readonly IReadOnlyList<Calculator?> DurationNumeric = Array.AsReadOnly(new Calculator?[]
    {
        null, null, new DurationTimesNumeric(), new DurationDivNumeric(), null, null,
    });

    /// <summary>The calculators for a number and a duration.</summary>
    public static readonly IReadOnlyList<Calculator?> NumericDuration = Array.AsReadOnly(new Calculator?[]
    {
        null, null, new NumericTimesDuration(), null, null, null,
    });

    private static readonly Dictionary<int, IReadOnlyList<Calculator?>> Table = new(100);
    private static readonly Dictionary<int, string> NameTable = new(100);

    private static int Key(int typeA, int typeB) => (typeA & 0xffff) << 16 | (typeB & 0xffff);

    private static void Def(int typeA, int typeB, IReadOnlyList<Calculator?> calculatorSet, string setName)
    {
        var key = Key(typeA, typeB);
        Table[key] = calculatorSet;
        NameTable[key] = setName;
        if (typeA == StandardNames.XsDuration)
        {
            Def(StandardNames.XsDayTimeDuration, typeB, calculatorSet, setName);
            Def(StandardNames.XsYearMonthDuration, typeB, calculatorSet, setName);
        }
        if (typeB == StandardNames.XsDuration)
        {
            Def(typeA, StandardNames.XsDayTimeDuration, calculatorSet, setName);
            Def(typeA, StandardNames.XsYearMonthDuration, calculatorSet, setName);
        }
        if (typeA == StandardNames.XsDateTime)
        {
            Def(StandardNames.XsDate, typeB, calculatorSet, setName);
            Def(StandardNames.XsTime, typeB, calculatorSet, setName);
        }
        if (typeB == StandardNames.XsDateTime)
        {
            Def(typeA, StandardNames.XsDate, calculatorSet, setName);
            Def(typeA, StandardNames.XsTime, calculatorSet, setName);
        }
        if (typeA == StandardNames.XsDouble)
        {
            Def(StandardNames.XsUntypedAtomic, typeB, calculatorSet, setName);
        }
        if (typeB == StandardNames.XsDouble)
        {
            Def(typeA, StandardNames.XsUntypedAtomic, calculatorSet, setName);
        }
    }

    /// <summary>
    /// The calculator for an operator and two primitive operand types (fingerprints such as
    /// <see cref="StandardNames.XsInteger"/>).
    /// </summary>
    /// <param name="typeA">The first operand's primitive type.</param>
    /// <param name="typeB">The second operand's primitive type.</param>
    /// <param name="op">The operator, such as <see cref="PlusOp"/>.</param>
    /// <param name="mustResolve">
    /// If true, null when the types have no calculator; if false, the calculator that chooses at
    /// run time.
    /// </param>
    public static Calculator? GetCalculator(int typeA, int typeB, int op, bool mustResolve)
    {
        if (!Table.TryGetValue(Key(typeA, typeB), out var set))
        {
            return mustResolve ? null : AnyAny[op];
        }
        return set[op];
    }

    /// <summary>The calculator for a code such as "i+i" (from an exported package).</summary>
    /// <param name="code">The code.</param>
    public static Calculator? ReconstructCalculator(string code)
    {
        if (code is null)
        {
            throw new ArgumentNullException(nameof(code));
        }
        var typeA = TypeFromCode(code[0]);
        var typeB = TypeFromCode(code[2]);
        var op = OperatorFromCode(code[1]);
        return GetCalculator(typeA, typeB, op, false);
    }

    private static int TypeFromCode(char code) => code switch
    {
        'a' => StandardNames.XsAnyAtomicType,
        'd' => StandardNames.XsDouble,
        'i' => StandardNames.XsInteger,
        'f' => StandardNames.XsFloat,
        'c' => StandardNames.XsDecimal,
        'n' => StandardNames.XsNumeric,
        't' => StandardNames.XsDateTime,
        'u' => StandardNames.XsDuration,
        _ => throw new InvalidOperationException("Unknown type code " + code),
    };

    /// <summary>The operator for a code character such as '+'.</summary>
    /// <param name="code">The code character.</param>
    public static int OperatorFromCode(char code) => code switch
    {
        '+' => PlusOp,
        '-' => MinusOp,
        '*' => TimesOp,
        '/' => DivOp,
        '~' => IdivOp,
        '%' => ModOp,
        _ => throw new InvalidOperationException("Unknown operator code " + code),
    };

    /// <summary>The name of the calculator set for two primitive types, such as "INTEGER_INTEGER", or null.</summary>
    /// <param name="typeA">The first operand's primitive type.</param>
    /// <param name="typeB">The second operand's primitive type.</param>
    public static string? GetCalculatorSetName(int typeA, int typeB) =>
        NameTable.TryGetValue(Key(typeA, typeB), out var name) ? name : null;

    [SuppressMessage("Performance", "CA1810:Initialize reference type static fields inline", Justification = "The table is filled as in the Java's static block.")]
    static Calculator()
    {
        Def(StandardNames.XsDouble, StandardNames.XsDouble, DoubleDouble, "DOUBLE_DOUBLE");
        Def(StandardNames.XsDouble, StandardNames.XsFloat, DoubleDouble, "DOUBLE_FLOAT");
        Def(StandardNames.XsDouble, StandardNames.XsDecimal, DoubleDouble, "DOUBLE_DECIMAL");
        Def(StandardNames.XsDouble, StandardNames.XsInteger, DoubleDouble, "DOUBLE_INTEGER");
        Def(StandardNames.XsFloat, StandardNames.XsDouble, DoubleDouble, "FLOAT_DOUBLE");
        Def(StandardNames.XsFloat, StandardNames.XsFloat, FloatFloat, "FLOAT_FLOAT");
        Def(StandardNames.XsFloat, StandardNames.XsDecimal, FloatFloat, "FLOAT_DECIMAL");
        Def(StandardNames.XsFloat, StandardNames.XsInteger, FloatFloat, "FLOAT_INTEGER");
        Def(StandardNames.XsDecimal, StandardNames.XsDouble, DoubleDouble, "DECIMAL_DOUBLE");
        Def(StandardNames.XsDecimal, StandardNames.XsFloat, FloatFloat, "DECIMAL_FLOAT");
        Def(StandardNames.XsDecimal, StandardNames.XsDecimal, DecimalDecimal, "DECIMAL_DECIMAL");
        Def(StandardNames.XsDecimal, StandardNames.XsInteger, DecimalDecimal, "DECIMAL_INTEGER");
        Def(StandardNames.XsInteger, StandardNames.XsDouble, DoubleDouble, "INTEGER_DOUBLE");
        Def(StandardNames.XsInteger, StandardNames.XsFloat, FloatFloat, "INTEGER_FLOAT");
        Def(StandardNames.XsInteger, StandardNames.XsDecimal, DecimalDecimal, "INTEGER_DECIMAL");
        Def(StandardNames.XsInteger, StandardNames.XsInteger, IntegerInteger, "INTEGER_INTEGER");
        Def(StandardNames.XsDateTime, StandardNames.XsDateTime, DateTimeDateTime, "DATETIME_DATETIME");
        Def(StandardNames.XsDateTime, StandardNames.XsDuration, DateTimeDuration, "DATETIME_DURATION");
        Def(StandardNames.XsDuration, StandardNames.XsDateTime, DurationDateTime, "DURATION_DATETIME");
        Def(StandardNames.XsDuration, StandardNames.XsDuration, DurationDuration, "DURATION_DURATION");
        Def(StandardNames.XsDuration, StandardNames.XsDouble, DurationNumeric, "DURATION_NUMERIC");
        Def(StandardNames.XsDuration, StandardNames.XsFloat, DurationNumeric, "DURATION_NUMERIC");
        Def(StandardNames.XsDuration, StandardNames.XsDecimal, DurationNumeric, "DURATION_NUMERIC");
        Def(StandardNames.XsDuration, StandardNames.XsInteger, DurationNumeric, "DURATION_NUMERIC");
        Def(StandardNames.XsDouble, StandardNames.XsDuration, NumericDuration, "NUMERIC_DURATION");
        Def(StandardNames.XsFloat, StandardNames.XsDuration, NumericDuration, "NUMERIC_DURATION");
        Def(StandardNames.XsDecimal, StandardNames.XsDuration, NumericDuration, "NUMERIC_DURATION");
        Def(StandardNames.XsInteger, StandardNames.XsDuration, NumericDuration, "NUMERIC_DURATION");
    }

    private static AtomicValue Dispatch(AtomicValue a, AtomicValue b, IXPathContext? c, int op, string symbol)
    {
        var calc = GetCalculator(a.ItemType.PrimitiveType, b.ItemType.PrimitiveType, op, true);
        if (calc is null)
        {
            throw new XPathException("Unsuitable types for " + symbol + " operation (" +
                                     SaxonType.DisplayTypeName(a) + ", " + SaxonType.DisplayTypeName(b) + ")", "XPTY0004", c);
        }
        return calc.Compute(a, b, c);
    }

    /// <summary>Chooses the calculator for <c>+</c> from the operands' types at run time.</summary>
    public sealed class AnyPlusAny : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            Dispatch(a, b, c, PlusOp, "+");

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.AnyAtomic;
    }

    /// <summary>Chooses the calculator for <c>-</c> from the operands' types at run time.</summary>
    public sealed class AnyMinusAny : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            Dispatch(a, b, c, MinusOp, "-");

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.AnyAtomic;
    }

    /// <summary>Chooses the calculator for <c>*</c> from the operands' types at run time.</summary>
    public sealed class AnyTimesAny : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            Dispatch(a, b, c, TimesOp, "*");

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.AnyAtomic;
    }

    /// <summary>Chooses the calculator for <c>div</c> from the operands' types at run time.</summary>
    public sealed class AnyDivAny : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            Dispatch(a, b, c, DivOp, "div");

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.AnyAtomic;
    }

    /// <summary>Chooses the calculator for <c>mod</c> from the operands' types at run time.</summary>
    public sealed class AnyModAny : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            Dispatch(a, b, c, ModOp, "mod");

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.AnyAtomic;
    }

    /// <summary>Chooses the calculator for <c>idiv</c> from the operands' types at run time.</summary>
    public sealed class AnyIdivAny : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            Dispatch(a, b, c, IdivOp, "idiv");

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.AnyAtomic;
    }

    /// <summary>Marks the calculators that promote both operands to <c>xs:double</c>.</summary>
#pragma warning disable CA1040 // A marker interface, as in the Java.
    public interface IDoubleOpDouble
    {
    }
#pragma warning restore CA1040

    /// <summary><c>xs:double + xs:double</c> (and the types promoted to double).</summary>
    public sealed class DoublePlusDouble : Calculator, IDoubleOpDouble
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            new DoubleValue(((NumericValue)a).ToDouble() + ((NumericValue)b).ToDouble());

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.Double;
    }

    /// <summary><c>xs:double - xs:double</c> (and the types promoted to double).</summary>
    public sealed class DoubleMinusDouble : Calculator, IDoubleOpDouble
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            new DoubleValue(((NumericValue)a).ToDouble() - ((NumericValue)b).ToDouble());

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.Double;
    }

    /// <summary><c>xs:double * xs:double</c> (and the types promoted to double).</summary>
    public sealed class DoubleTimesDouble : Calculator, IDoubleOpDouble
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            new DoubleValue(((NumericValue)a).ToDouble() * ((NumericValue)b).ToDouble());

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.Double;
    }

    /// <summary><c>xs:double / xs:double</c> (and the types promoted to double).</summary>
    public sealed class DoubleDivDouble : Calculator, IDoubleOpDouble
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            new DoubleValue(((NumericValue)a).ToDouble() / ((NumericValue)b).ToDouble());

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.Double;
    }

    /// <summary><c>xs:double % xs:double</c> (and the types promoted to double).</summary>
    public sealed class DoubleModDouble : Calculator, IDoubleOpDouble
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            new DoubleValue(((NumericValue)a).ToDouble() % ((NumericValue)b).ToDouble());

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.Double;
    }

    /// <summary><c>xs:double idiv xs:double</c>.</summary>
    public sealed class DoubleIdivDouble : Calculator, IDoubleOpDouble
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c)
        {
            var x = ((NumericValue)a).ToDouble();
            var y = ((NumericValue)b).ToDouble();
            if (y == 0.0)
            {
                throw new XPathException("Integer division by zero", "FOAR0001", c);
            }
            if (double.IsNaN(x) || double.IsInfinity(x))
            {
                throw new XPathException("First operand of idiv is NaN or infinity", "FOAR0002", c);
            }
            if (double.IsNaN(y))
            {
                throw new XPathException("Second operand of idiv is NaN", "FOAR0002", c);
            }
            return IntegerValue.FromDouble(x / y).AsAtomic();
        }

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.Integer;
    }

    /// <summary><c>xs:float + xs:float</c> (and the types promoted to float).</summary>
    public sealed class FloatPlusFloat : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            new FloatValue((float)(((NumericValue)a).ToFloat() + ((NumericValue)b).ToFloat()));

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.Float;
    }

    /// <summary><c>xs:float - xs:float</c> (and the types promoted to float).</summary>
    public sealed class FloatMinusFloat : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            new FloatValue((float)(((NumericValue)a).ToFloat() - ((NumericValue)b).ToFloat()));

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.Float;
    }

    /// <summary><c>xs:float * xs:float</c> (and the types promoted to float).</summary>
    public sealed class FloatTimesFloat : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            new FloatValue((float)(((NumericValue)a).ToFloat() * ((NumericValue)b).ToFloat()));

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.Float;
    }

    /// <summary><c>xs:float / xs:float</c> (and the types promoted to float).</summary>
    public sealed class FloatDivFloat : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            new FloatValue((float)(((NumericValue)a).ToFloat() / ((NumericValue)b).ToFloat()));

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.Float;
    }

    /// <summary><c>xs:float % xs:float</c> (and the types promoted to float).</summary>
    public sealed class FloatModFloat : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            new FloatValue((float)(((NumericValue)a).ToFloat() % ((NumericValue)b).ToFloat()));

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.Float;
    }

    /// <summary><c>xs:float idiv xs:float</c>.</summary>
    public sealed class FloatIdivFloat : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c)
        {
            var x = ((NumericValue)a).ToFloat();
            var y = ((NumericValue)b).ToFloat();
            if (y == 0.0)
            {
                throw new XPathException("Integer division by zero", "FOAR0001", c);
            }
            if (float.IsNaN(x) || float.IsInfinity(x))
            {
                throw new XPathException("First operand of idiv is NaN or infinity", "FOAR0002", c);
            }
            if (float.IsNaN(y))
            {
                throw new XPathException("Second operand of idiv is NaN", "FOAR0002", c);
            }
            var quotient = (float)(x / y);
            if (float.IsInfinity(quotient))
            {
                return new DecimalIdivDecimal().Compute(
                    new BigDecimalValue(((NumericValue)a).ToBigDecimal()),
                    new BigDecimalValue(((NumericValue)b).ToBigDecimal()),
                    c);
            }
            return Converter.FloatToInteger.Instance.Convert(new FloatValue(quotient)).AsAtomic();
        }

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.Integer;
    }

    /// <summary><c>xs:decimal + xs:decimal</c>.</summary>
    public sealed class DecimalPlusDecimal : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            a is IntegerValue ia && b is IntegerValue ib
                ? ia.Plus(ib)
                : new BigDecimalValue(((NumericValue)a).ToBigDecimal().Add(((NumericValue)b).ToBigDecimal()));

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.Decimal;
    }

    /// <summary><c>xs:decimal - xs:decimal</c>.</summary>
    public sealed class DecimalMinusDecimal : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            a is IntegerValue ia && b is IntegerValue ib
                ? ia.Minus(ib)
                : new BigDecimalValue(((NumericValue)a).ToBigDecimal().Subtract(((NumericValue)b).ToBigDecimal()));

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.Decimal;
    }

    /// <summary><c>xs:decimal * xs:decimal</c>.</summary>
    public sealed class DecimalTimesDecimal : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            a is IntegerValue ia && b is IntegerValue ib
                ? ia.Times(ib)
                : new BigDecimalValue(((NumericValue)a).ToBigDecimal().Multiply(((NumericValue)b).ToBigDecimal()));

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.Decimal;
    }

    /// <summary><c>xs:decimal div xs:decimal</c>.</summary>
    public sealed class DecimalDivDecimal : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            DecimalDivide((NumericValue)a, (NumericValue)b);

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.Decimal;
    }

    /// <summary>Divides two decimals (or integers), giving a decimal with at least 18 decimal places of precision.</summary>
    /// <param name="a">The dividend.</param>
    /// <param name="b">The divisor.</param>
    /// <exception cref="XPathException">The divisor is zero (FOAR0001).</exception>
    public static BigDecimalValue DecimalDivide(NumericValue a, NumericValue b)
    {
        if (a is null)
        {
            throw new ArgumentNullException(nameof(a));
        }
        if (b is null)
        {
            throw new ArgumentNullException(nameof(b));
        }
        if (b.Signum == 0)
        {
            throw new XPathException("Decimal divide by zero", "FOAR0001");
        }
        var x = a.ToBigDecimal();
        var y = b.ToBigDecimal();
        var scale = Math.Max(BigDecimalValue.DividePrecision, x.Scale - y.Scale + BigDecimalValue.DividePrecision);
        return new BigDecimalValue(x.Divide(y, scale, RoundingMode.HalfDown));
    }

    /// <summary><c>xs:decimal mod xs:decimal</c>.</summary>
    public sealed class DecimalModDecimal : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c)
        {
            if (a is IntegerValue ia && b is IntegerValue ib)
            {
                return ia.Mod(ib);
            }
            if (((NumericValue)b).Signum == 0)
            {
                throw new XPathException("Decimal modulo zero", "FOAR0001", c);
            }
            var x = ((NumericValue)a).ToBigDecimal();
            var y = ((NumericValue)b).ToBigDecimal();
            return new BigDecimalValue(x.Remainder(y));
        }

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.Decimal;
    }

    /// <summary><c>xs:decimal idiv xs:decimal</c>.</summary>
    public sealed class DecimalIdivDecimal : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c)
        {
            if (a is IntegerValue ia && b is IntegerValue ib)
            {
                return ia.Idiv(ib);
            }
            var x = ((NumericValue)a).ToBigDecimal();
            var y = ((NumericValue)b).ToBigDecimal();
            if (y.Signum == 0)
            {
                throw new XPathException("Integer division by zero", "FOAR0001", c);
            }
            var quot = x.DivideToIntegralValue(y).ToBigInteger();
            return IntegerValue.MakeIntegerValue(quot);
        }

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.Integer;
    }

    /// <summary><c>xs:integer + xs:integer</c>.</summary>
    public sealed class IntegerPlusInteger : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            ((IntegerValue)a).Plus((IntegerValue)b);

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.Integer;
    }

    /// <summary><c>xs:integer - xs:integer</c>.</summary>
    public sealed class IntegerMinusInteger : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            ((IntegerValue)a).Minus((IntegerValue)b);

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.Integer;
    }

    /// <summary><c>xs:integer * xs:integer</c>.</summary>
    public sealed class IntegerTimesInteger : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            ((IntegerValue)a).Times((IntegerValue)b);

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.Integer;
    }

    /// <summary><c>xs:integer div xs:integer</c>: a decimal.</summary>
    public sealed class IntegerDivInteger : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            ((IntegerValue)a).Div((IntegerValue)b);

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.Decimal;
    }

    /// <summary><c>xs:integer mod xs:integer</c>.</summary>
    public sealed class IntegerModInteger : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            ((IntegerValue)a).Mod((IntegerValue)b);

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.Integer;
    }

    /// <summary><c>xs:integer idiv xs:integer</c>.</summary>
    public sealed class IntegerIdivInteger : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            ((IntegerValue)a).Idiv((IntegerValue)b);

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.Integer;
    }

    /// <summary><c>dateTime - dateTime</c> (and dates and times): a dayTimeDuration.</summary>
    public sealed class DateTimeMinusDateTime : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c)
        {
            try
            {
                return ((CalendarValue)a).Subtract((CalendarValue)b, ImplicitTimezone(c));
            }
            catch (NoDynamicContextException e)
            {
                throw new XPathException(e);
            }
        }

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.DayTimeDuration;
    }

    // The Java's subtract asks the context for the implicit timezone only when it needs it, so a
    // context that doesn't know it fails only then.
    private static int ImplicitTimezone(IXPathContext? c)
    {
        if (c is null)
        {
            return CalendarValue.MissingTimezone;
        }
        try
        {
            return c.ImplicitTimezone;
        }
        catch (NoDynamicContextException)
        {
            return CalendarValue.MissingTimezone;
        }
    }

    /// <summary><c>dateTime + duration</c> (and dates and times).</summary>
    public sealed class DateTimePlusDuration : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            ((CalendarValue)a).Add((DurationValue)b);

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => typeA;
    }

    /// <summary><c>dateTime - duration</c> (and dates and times).</summary>
    public sealed class DateTimeMinusDuration : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            ((CalendarValue)a).Add(((DurationValue)b).Negate());

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => typeA;
    }

    /// <summary><c>duration + dateTime</c> (and dates and times).</summary>
    public sealed class DurationPlusDateTime : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            ((CalendarValue)b).Add((DurationValue)a);

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => typeB;
    }

    /// <summary><c>duration + duration</c>.</summary>
    public sealed class DurationPlusDuration : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            ((DurationValue)a).Add((DurationValue)b);

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => typeA;
    }

    /// <summary><c>duration - duration</c>.</summary>
    public sealed class DurationMinusDuration : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            ((DurationValue)a).Subtract((DurationValue)b);

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => typeA;
    }

    /// <summary><c>duration div duration</c>: a decimal.</summary>
    public sealed class DurationDivDuration : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            ((DurationValue)a).Divide((DurationValue)b);

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => BuiltInAtomicType.Decimal;
    }

    /// <summary><c>duration * number</c>.</summary>
    public sealed class DurationTimesNumeric : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) => b switch
        {
            Int64Value i => ((DurationValue)a).Multiply(i.ToLong()),
            DecimalValue d => ((DurationValue)a).Multiply(d.ToBigDecimal()),
            _ => ((DurationValue)a).Multiply(((NumericValue)b).ToDouble()),
        };

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => typeA;
    }

    /// <summary><c>number * duration</c> (a decimal is converted to a double, as in the Java).</summary>
    public sealed class NumericTimesDuration : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c) =>
            a is Int64Value i
                ? ((DurationValue)b).Multiply(i.ToLong())
                : ((DurationValue)b).Multiply(((NumericValue)a).ToDouble());

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => typeB;
    }

    /// <summary><c>duration div number</c>.</summary>
    public sealed class DurationDivNumeric : Calculator
    {
        /// <inheritdoc/>
        public override AtomicValue Compute(AtomicValue a, AtomicValue b, IXPathContext? c)
        {
            if (((NumericValue)b).Signum == 0)
            {
                throw new XPathException("Duration cannot be divided by zero", "FOAR0001");
            }
            if (b is DoubleValue or FloatValue)
            {
                var divisor = ((NumericValue)b).ToDouble();
                return ((DurationValue)a).Multiply(1.0 / divisor);
            }
            var decimalDivisor = ((NumericValue)b).ToBigDecimal();
            return ((DurationValue)a).Multiply(BigDecimal.One.Divide(decimalDivisor, 20, RoundingMode.HalfDown));
        }

        /// <inheritdoc/>
        public override IAtomicType GetResultType(IAtomicType typeA, IAtomicType typeB) => typeA;
    }
}
