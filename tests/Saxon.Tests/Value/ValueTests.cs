// New in the port: tests of the .NET API of Sagain.Value, Sagain.Type, Sagain.Om and
// Sagain.Numerics, and of the deliberate differences from the Java (ARCHITECTURE.md). What the
// values answer is checked against the Java by ValueReferenceTests.

using System.Numerics;
using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Numerics;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Tests.Value;

public class ValueTests
{
    [Fact]
    public void NamespaceUrisAreInterned()
    {
        Assert.Same(NamespaceUri.Of("http://example.com/ns"), NamespaceUri.Of(" http://example.com/ns "));
        Assert.Same(NamespaceUri.Schema, NamespaceUri.Of(NamespaceConstant.Schema));
    }

    [Fact]
    public void StructuredQNamesCompareByUriAndLocalName()
    {
        var a = new StructuredQName("a", "http://example.com/ns", "x");
        var b = new StructuredQName("b", "http://example.com/ns", "x");
        Assert.Equal(a, b);
        Assert.True(a == b);
        Assert.False(a.IsIdentical(b));
        Assert.Equal("{http://example.com/ns}x", a.ClarkName);
        Assert.Equal("Q{http://example.com/ns}x", a.EQName);
        Assert.Equal(a, StructuredQName.FromClarkName("{http://example.com/ns}x"));
        Assert.Equal(a, StructuredQName.FromEQName("Q{http://example.com/ns}x"));
    }

    [Fact]
    public void ErrorCodesAreInTheErrorNamespace()
    {
        var e = new XPathException("Bad", "FORG0001");
        Assert.Equal("FORG0001", e.ErrorCodeQName!.LocalPart);
        Assert.True(e.HasErrorCode("FORG0001"));
        Assert.True(e.HasStandardErrorCode);
    }

    [Fact]
    public void TrimRejectsNullWhereTheJavaReturnsNull() =>
        Assert.Throws<ArgumentNullException>(() => Whitespace.Trim((string)null!));

    [Fact]
    public void BuiltInTypesAreSingletonsFoundByName()
    {
        Assert.Same(BuiltInAtomicType.Integer, BuiltInType.GetSchemaTypeByLocalName("integer"));
        Assert.Equal("integer", ((ISchemaType)BuiltInAtomicType.Integer).Name);
        Assert.True(SaxonType.IsSubType(BuiltInAtomicType.Byte, BuiltInAtomicType.Decimal));
        Assert.False(SaxonType.IsSubType(BuiltInAtomicType.Decimal, BuiltInAtomicType.Integer));
    }

    [Fact]
    public void UTypesHaveValueEquality()
    {
        Assert.Equal(UType.String.Union(UType.Boolean), UType.Boolean.Union(UType.String));
        Assert.Equal([PrimitiveUType.String, PrimitiveUType.Boolean], UType.Boolean.Union(UType.String).Decompose());
    }

    [Fact]
    public void ConvertersFollowTheCastingRules()
    {
        var c = ConversionRules.Default.GetConverter(BuiltInAtomicType.Double, BuiltInAtomicType.Integer)!;
        // An atomic value is a sequence of itself, so compare with Equals, not Assert.Equal.
        Assert.True(new Int64Value(2).Equals(c.Convert(new DoubleValue(2.7)).AsAtomic()));
        var f = Assert.IsType<ValidationFailure>(c.Convert(DoubleValue.NaN));
        Assert.Equal("FOCA0002", f.ErrorCode);
        Assert.Throws<ValidationException>(() => f.AsAtomic());
    }

    [Fact]
    public void ConversionsBetweenDateTypesExist()
    {
        Assert.IsType<StringConverter.StringToDate>(BuiltInAtomicType.Date.GetStringConverter(ConversionRules.Default));
        Assert.Same(Converter.DateToDateTime.Instance,
            ConversionRules.Default.GetConverter(BuiltInAtomicType.Date, BuiltInAtomicType.DateTime));
        Assert.Null(ConversionRules.Default.GetConverter(BuiltInAtomicType.Double, BuiltInAtomicType.DateTime));
    }

    [Fact]
    public void NumbersAreEqualAcrossTypes()
    {
        Assert.True(new Int64Value(3).Equals(new DoubleValue(3.0)));
        Assert.Equal(new Int64Value(3).GetHashCode(), new BigDecimalValue(BigDecimal.Parse("3.0")).GetHashCode());
        Assert.False(DoubleValue.NaN.Equals(DoubleValue.NaN));
        Assert.True(DoubleValue.NaN.IsIdentical(DoubleValue.NaN));
    }

    [Fact]
    public void TheNaNMapKeyIsAQNameEqualOnlyToItself()
    {
        Assert.Same(AtomicSortComparer.CollationKeyNaN, DoubleValue.NaN.AsMapKey(40));
        var key = AtomicSortComparer.CollationKeyNaN.AsAtomic();
        Assert.Equal("saxon:NaN", key.StringValue);
        Assert.True(key.Equals(AtomicSortComparer.CollationKeyNaN.AsAtomic()));
    }

    [Fact]
    public void ValuesFormatAsXPathDoes()
    {
        Assert.Equal("1.0E7", new DoubleValue(1e7).StringValue);
        Assert.Equal("0.1", new DoubleValue(0.1).StringValue);
        Assert.Equal("-0", new DoubleValue(-0.0).StringValue);
        Assert.Equal("1.0E-7", new FloatValue(1e-7f).StringValue);
        Assert.Equal("1.5", new BigDecimalValue(BigDecimal.Parse("1.500")).StringValue);
        Assert.Equal("1.0", new BigDecimalValue(1).CanonicalLexicalRepresentation.ToString());
    }

    [Fact]
    public void BigDecimalKeepsJavasScaleSemantics()
    {
        var a = BigDecimal.Parse("1.0");
        var b = BigDecimal.Parse("1.00");
        Assert.NotEqual(a, b);
        Assert.Equal(0, a.CompareTo(b));
        Assert.Equal("1E+3", BigDecimal.Parse("1000").StripTrailingZeros().ToString());
        Assert.Equal("1000", BigDecimal.Parse("1E+3").ToPlainString());
        Assert.Equal(BigDecimal.Parse("0.3333"), BigDecimal.One.Divide(BigDecimal.ValueOf(3), 4, RoundingMode.HalfUp));
    }

    [Fact]
    public void BigDecimalHandlesScalesAnIntDifferenceCannotHold()
    {
        // The answers are java.math.BigDecimal's (JDK 21).
        var huge = BigDecimal.Parse("1E+2147483647");
        var tiny = BigDecimal.Parse("1E-2147483647");
        var zeroHuge = BigDecimal.Parse("0E+2147483647");
        var zeroTiny = BigDecimal.Parse("0E-2147483647");
        Assert.Equal(1, huge.CompareTo(tiny));
        Assert.Equal(-1, tiny.CompareTo(huge));
        Assert.Equal(-1, huge.Negate().CompareTo(tiny));
        Assert.Equal(1, tiny.CompareTo(huge.Negate()));
        Assert.Equal(1, BigDecimal.Parse("1E+1000000000").CompareTo(BigDecimal.One));
        Assert.Equal(0, zeroHuge.CompareTo(zeroTiny));
        Assert.Equal(-1, zeroHuge.CompareTo(tiny));
        Assert.True(huge > tiny);
        Assert.False(huge.Equals(tiny));
        Assert.Equal("1E-2147483647", zeroHuge.Add(tiny).ToString());
        Assert.Equal("Underflow", Assert.Throws<ArithmeticException>(() => huge.Add(tiny)).Message);
        Assert.Equal("Underflow", Assert.Throws<ArithmeticException>(() => huge.Subtract(tiny)).Message);
        Assert.Equal("Underflow", Assert.Throws<ArithmeticException>(() => huge.Add(zeroTiny)).Message);
        Assert.Throws<ArithmeticException>(() => huge.DivideToIntegralValue(tiny));
        Assert.Throws<ArithmeticException>(() => huge.Remainder(tiny));

        // Equal leading exponents still compare digit by digit.
        Assert.Equal(-1, BigDecimal.Parse("1.23").CompareTo(BigDecimal.Parse("1.2300001")));
        Assert.Equal(0, BigDecimal.Parse("-1.5").CompareTo(BigDecimal.Parse("-1.500")));
        Assert.Equal(1, BigDecimal.Parse("-0.001").CompareTo(BigDecimal.Parse("-0.01")));
    }

    [Fact]
    public void JavaNumbersMatchJavasRules()
    {
        Assert.Equal("1.0E10", JavaNumbers.DoubleToString(1e10));
        Assert.Equal("0.001", JavaNumbers.DoubleToString(0.001));
        Assert.Equal("1.0E-4", JavaNumbers.DoubleToString(0.0001));
        Assert.Equal(0.1, JavaNumbers.ParseDouble("0.1"));
        Assert.Throws<FormatException>(() => JavaNumbers.ParseDouble("1e"));
        Assert.Equal(long.MaxValue, JavaNumbers.DoubleToLong(1e30));
        Assert.Equal(0, JavaNumbers.DoubleToLong(double.NaN));
        Assert.Equal(1, JavaNumbers.Compare(double.NaN, double.PositiveInfinity));
        Assert.Equal(-1, JavaNumbers.Compare(-0.0, 0.0));
        Assert.Equal(-1, JavaNumbers.LowBits(BigInteger.Pow(2, 64) - 1));
    }

    [Fact]
    public void StringValuesCountCodePoints()
    {
        var s = new StringValue("a\U0001F600b");
        Assert.Equal(3, s.StringLength);
        Assert.Equal(StringValue.MakeUntypedAtomic(StringView.Of("x")).ItemType, BuiltInAtomicType.UntypedAtomic);
    }
}
