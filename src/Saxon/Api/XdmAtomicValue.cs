// Ported from net/sf/saxon/s9api/XdmAtomicValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Numerics;
using Sagain.Numerics;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Api;

/// <summary>An atomic value.</summary>
/// <remarks>
/// The Java's constructors and getters for <c>java.time</c> types are, in .NET terms,
/// <see cref="DateTimeOffset"/> (for <c>Instant</c>, <c>ZonedDateTime</c> and
/// <c>OffsetDateTime</c>) and <see cref="DateTime"/> (for <c>LocalDateTime</c>); those for
/// <c>LocalDate</c> take and give a <see cref="DateTime"/> with no time. A
/// <c>java.net.URI</c> is a <see cref="System.Uri"/>, a Java <c>byte</c> an
/// <see cref="sbyte"/>, and <c>java.math.BigDecimal</c> the port's <see cref="BigDecimal"/>
/// (with a <see cref="decimal"/> constructor too). <see cref="Value"/> gives a string where the
/// Java gives a <c>UnicodeString</c>.
/// </remarks>
public class XdmAtomicValue : XdmItem
{
    /// <summary>Wraps an atomic value.</summary>
    /// <param name="value">The value.</param>
    internal XdmAtomicValue(AtomicValue value)
        : base(value)
    {
    }

    /// <summary>An <c>xs:boolean</c>.</summary>
    public XdmAtomicValue(bool value)
        : this(BooleanValue.Get(value))
    {
    }

    /// <summary>An <c>xs:long</c>.</summary>
    public XdmAtomicValue(long value)
        : this(Int64Value.MakeDerived(value, BuiltInAtomicType.Long))
    {
    }

    /// <summary>An <c>xs:int</c>.</summary>
    public XdmAtomicValue(int value)
        : this(Int64Value.MakeDerived(value, BuiltInAtomicType.Int))
    {
    }

    /// <summary>An <c>xs:short</c>.</summary>
    public XdmAtomicValue(short value)
        : this(Int64Value.MakeDerived(value, BuiltInAtomicType.Short))
    {
    }

    /// <summary>An <c>xs:unsignedByte</c>.</summary>
    public XdmAtomicValue(byte value)
        : this(Int64Value.MakeDerived(value, BuiltInAtomicType.UnsignedByte))
    {
    }

    /// <summary>An <c>xs:byte</c>.</summary>
    public XdmAtomicValue(sbyte value)
        : this(Int64Value.MakeDerived(value, BuiltInAtomicType.Byte))
    {
    }

    /// <summary>An <c>xs:decimal</c>.</summary>
    public XdmAtomicValue(BigDecimal value)
        : this(new BigDecimalValue(value))
    {
    }

    /// <summary>An <c>xs:decimal</c>.</summary>
    public XdmAtomicValue(decimal value)
        : this(new BigDecimalValue(BigDecimal.Parse(value.ToString(System.Globalization.CultureInfo.InvariantCulture))))
    {
    }

    /// <summary>An <c>xs:integer</c>.</summary>
    public XdmAtomicValue(BigInteger value)
        : this(IntegerValue.MakeIntegerValue(value))
    {
    }

    /// <summary>An <c>xs:double</c>.</summary>
    public XdmAtomicValue(double value)
        : this(new DoubleValue(value))
    {
    }

    /// <summary>An <c>xs:float</c>.</summary>
    public XdmAtomicValue(float value)
        : this(new FloatValue(value))
    {
    }

    /// <summary>An <c>xs:string</c>.</summary>
    public XdmAtomicValue(string value)
        : this(new StringValue(value))
    {
    }

    /// <summary>An <c>xs:anyURI</c>.</summary>
    public XdmAtomicValue(Uri value)
        : this(new AnyUriValue((value ?? throw new ArgumentNullException(nameof(value))).OriginalString))
    {
    }

    /// <summary>An <c>xs:QName</c>.</summary>
    public XdmAtomicValue(QName value)
        : this(new QNameValue((value ?? throw new ArgumentNullException(nameof(value))).StructuredQName, BuiltInAtomicType.QName))
    {
    }

    /// <summary>An <c>xs:dateTime</c> with a timezone.</summary>
    public XdmAtomicValue(DateTimeOffset value)
        : this(DateTimeValue.FromDateTimeOffset(value))
    {
    }

    /// <summary>An <c>xs:dateTime</c> without a timezone, whatever the <see cref="DateTime.Kind"/>.</summary>
    public XdmAtomicValue(DateTime value)
        : this(DateTimeValue.FromSystemDateTime(value))
    {
    }

    /// <summary>A value of an atomic type, from its lexical form.</summary>
    /// <param name="lexicalForm">The lexical form.</param>
    /// <param name="type">The type, which must be atomic, not abstract and not namespace-sensitive.</param>
    /// <exception cref="SaxonApiException">The type isn't suitable, or the lexical form isn't valid for it.</exception>
    public XdmAtomicValue(string lexicalForm, XdmItemType type)
        : base(FromLexicalForm(lexicalForm, type))
    {
    }

    private static AtomicValue FromLexicalForm(string lexicalForm, XdmItemType type)
    {
        if (type is null)
        {
            throw new ArgumentNullException(nameof(type));
        }
        var it = type.UnderlyingItemType;
        if (!it.IsPlainType)
        {
            throw new SaxonApiException("Requested type is not atomic");
        }
        var atomic = (IAtomicType)it;
        if (atomic.IsAbstract)
        {
            throw new SaxonApiException("Requested type is an abstract type");
        }
        if (atomic.IsNamespaceSensitive)
        {
            throw new SaxonApiException("Requested type is namespace-sensitive");
        }
        try
        {
            var converter = atomic.GetStringConverter(type.ConversionRules);
            return converter.ConvertString(StringView.Of(lexicalForm).Tidy()).AsAtomic();
        }
        catch (ValidationException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>A date (an <c>xs:date</c> without a timezone) from the date part of a <see cref="DateTime"/>.</summary>
    /// <param name="date">The date.</param>
    public static XdmAtomicValue MakeDate(DateTime date) => new(DateValue.FromSystemDate(date));

    /// <summary>
    /// Converts a .NET object to an atomic value: an <see cref="AtomicValue"/> or
    /// <see cref="XdmAtomicValue"/> as itself, and <see cref="bool"/>, the integer types,
    /// <see cref="char"/> (as an <c>xs:int</c>, its code), <see cref="string"/>,
    /// <see cref="double"/>, <see cref="float"/>, <see cref="decimal"/>, <see cref="BigDecimal"/>,
    /// <see cref="BigInteger"/>, <see cref="Uri"/>, <see cref="QName"/>,
    /// <see cref="DateTimeOffset"/> and <see cref="DateTime"/> as by the constructors.
    /// </summary>
    /// <param name="value">The object.</param>
    /// <exception cref="ArgumentException">The object can't be converted.</exception>
    public static XdmAtomicValue MakeAtomicValue(object value) => value switch
    {
        AtomicValue av => new XdmAtomicValue(av),
        bool b => new XdmAtomicValue(b),
        int i => new XdmAtomicValue(i),
        long l => new XdmAtomicValue(l),
        short s => new XdmAtomicValue(s),
        char c => new XdmAtomicValue((int)c),
        sbyte sb => new XdmAtomicValue(sb),
        string str => new XdmAtomicValue(str),
        double d => new XdmAtomicValue(d),
        float f => new XdmAtomicValue(f),
        decimal m => new XdmAtomicValue(m),
        BigDecimal bd => new XdmAtomicValue(bd),
        BigInteger bi => new XdmAtomicValue(bi),
        Uri u => new XdmAtomicValue(u),
        QName q => new XdmAtomicValue(q),
        DateTimeOffset dto => new XdmAtomicValue(dto),
        DateTime dt => new XdmAtomicValue(dt),
        XdmAtomicValue x => x,
        null => throw new ArgumentNullException(nameof(value)),
        _ => throw new ArgumentException(value.ToString()),
    };

    /// <summary>The underlying atomic value.</summary>
    internal new AtomicValue UnderlyingValue => (AtomicValue)base.UnderlyingValue;

    /// <summary>The value's string value.</summary>
    public override string ToString() => StringValue;

    /// <summary>The name of the value's primitive type.</summary>
    public QName PrimitiveTypeName => new(UnderlyingValue.PrimitiveType.StructuredQName!);

    /// <summary>The name of the value's type.</summary>
    public QName TypeName => new(UnderlyingValue.ItemType.StructuredQName!);

    /// <summary>
    /// The value as a .NET object: a <see cref="string"/> for a string, a
    /// <see cref="BigInteger"/> for an integer, a <see cref="double"/>, <see cref="float"/> or
    /// <see cref="bool"/>, a <see cref="BigDecimal"/> for a decimal, a
    /// <see cref="DateTimeOffset"/> for a dateTime with a timezone and a <see cref="DateTime"/>
    /// for one without (or for a date), a <see cref="QName"/>, and otherwise the string value.
    /// </summary>
    public object Value
    {
        get
        {
            var av = UnderlyingValue;
            return av switch
            {
                Sagain.Value.StringValue => av.StringValue,
                IntegerValue iv => iv.AsBigInteger(),
                DoubleValue dv => dv.ToDouble(),
                FloatValue fv => fv.ToFloat(),
                BooleanValue bv => bv.BoolValue,
                DecimalValue dec => dec.ToBigDecimal(),
                DateTimeValue dtv => dtv.HasTimezone
                    ? dtv.ToDateTimeOffset()
                    : dtv.ToSystemDateTime(DateTimeKind.Unspecified),
                DateValue date => date.ToSystemDate(),
                QNameValue qv => new QName(qv.StructuredQName),
                _ => av.StringValue,
            };
        }
    }

    /// <summary>
    /// The value as a boolean: a boolean itself, a number as its effective boolean value, and a
    /// string "1" or "true" (after trimming) as true.
    /// (Java <c>getBooleanValue()</c>.)</summary>
    /// <exception cref="SaxonApiException">The value isn't a boolean, number or string.</exception>
    public bool AsBoolean()
    {
        var av = UnderlyingValue;
        switch (av)
        {
            case BooleanValue bv:
                return bv.BoolValue;
            case NumericValue nv:
                return !av.IsNaN && nv.Signum != 0;
            case Sagain.Value.StringValue:
                var s = Whitespace.Trim(av.UnicodeStringValue.Tidy()).ToString();
                return s == "1" || s == "true";
            default:
                throw new SaxonApiException("Cannot cast item to a boolean");
        }
    }

    /// <summary>
    /// The value as a long: a boolean as 1 or 0, a number truncated, and a string converted as
    /// <c>xs:double</c>.
    /// (Java <c>getLongValue()</c>.)</summary>
    /// <exception cref="SaxonApiException">The value can't be converted.</exception>
    /// <remarks>The Java gives 0 for true and 1 for false (bug 87, SAXON-BUGS.md).</remarks>
    public long AsLong()
    {
        var av = UnderlyingValue;
        switch (av)
        {
            case BooleanValue bv:
                return bv.BoolValue ? 1L : 0L;
            case NumericValue nv:
                try
                {
                    return nv.ToLong();
                }
                catch (XPathException)
                {
                    throw new SaxonApiException("Cannot cast item to an integer");
                }
            case Sagain.Value.StringValue:
                return JavaNumbers.DoubleToLong(StringToDouble.Instance.StringToNumber(av.UnicodeStringValue.Tidy()));
            default:
                throw new SaxonApiException("Cannot cast item to an integer");
        }
    }

    /// <summary>
    /// The value as a double: a boolean as 1 or 0, a number converted, and a string converted
    /// by XSD 1.1's rules.
    /// (Java <c>getDoubleValue()</c>.)</summary>
    /// <exception cref="SaxonApiException">The value can't be converted.</exception>
    /// <remarks>The Java gives 0 for true and 1 for false (bug 87).</remarks>
    public double AsDouble()
    {
        var av = UnderlyingValue;
        switch (av)
        {
            case BooleanValue bv:
                return bv.BoolValue ? 1.0 : 0.0;
            case NumericValue nv:
                return nv.ToDouble();
            case Sagain.Value.StringValue:
                try
                {
                    return StringToDouble11.Instance.StringToNumber(av.UnicodeStringValue.Tidy());
                }
                catch (FormatException e)
                {
                    throw new SaxonApiException(e.Message);
                }
            default:
                throw new SaxonApiException("Cannot cast item to a double");
        }
    }

    /// <summary>The value as a decimal: a boolean as 1 or 0, a number converted, and a string parsed. (Java <c>getDecimalValue()</c>.)</summary>
    /// <exception cref="SaxonApiException">The value can't be converted.</exception>
    /// <remarks>The Java gives 0 for true and 1 for false (bug 87).</remarks>
    public BigDecimal AsBigDecimal()
    {
        var av = UnderlyingValue;
        switch (av)
        {
            case BooleanValue bv:
                return bv.BoolValue ? BigDecimal.One : BigDecimal.Zero;
            case NumericValue nv:
                try
                {
                    return nv.ToBigDecimal();
                }
                catch (XPathException)
                {
                    throw new SaxonApiException("Cannot cast item to a decimal");
                }
            case Sagain.Value.StringValue:
                try
                {
                    return BigDecimal.Parse(av.StringValue);
                }
                catch (FormatException e)
                {
                    throw new SaxonApiException(e.Message);
                }
            default:
                throw new SaxonApiException("Cannot cast item to a decimal");
        }
    }

    /// <summary>The value as a .NET <see cref="decimal"/>: <see cref="AsBigDecimal"/>, converted.</summary>
    /// <exception cref="SaxonApiException">The value can't be converted to a decimal.</exception>
    /// <exception cref="OverflowException">The value is outside the range of <see cref="decimal"/>.</exception>
    public decimal AsDecimal() =>
        decimal.Parse(AsBigDecimal().ToPlainString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The value as a <see cref="QName"/> if it's an <c>xs:QName</c> or <c>xs:NOTATION</c>, otherwise null. (Java <c>getQNameValue()</c>.)</summary>
    public QName? AsQName() =>
        UnderlyingValue is QualifiedNameValue qv ? new QName(qv.StructuredQName) : null;

    /// <summary>The value as a <see cref="DateTimeOffset"/> if it's an <c>xs:dateTime</c> with a timezone, otherwise null. (Java <c>getOffsetDateTime()</c>; a <see cref="DateTimeOffset"/> also stands for its <c>getInstant()</c> and <c>getZonedDateTime()</c>.)</summary>
    public DateTimeOffset? GetDateTimeOffset() =>
        UnderlyingValue is DateTimeValue { HasTimezone: true } dtv ? dtv.ToDateTimeOffset() : null;

    /// <summary>
    /// The value's date and time, as written, if it's an <c>xs:dateTime</c> (with or without a
    /// timezone), otherwise null.
    /// </summary>
    public DateTime? GetLocalDateTime() =>
        UnderlyingValue is DateTimeValue dtv ? dtv.ToSystemDateTime(DateTimeKind.Unspecified) : null;

    /// <summary>The value's date, at midnight, if it's an <c>xs:date</c>, otherwise null.</summary>
    public DateTime? GetLocalDate() => UnderlyingValue is DateValue dv ? dv.ToSystemDate() : null;

    /// <summary>Whether two atomic values are the same key in a map (XPath 4.0's rules).</summary>
    public override bool Equals(object? obj) =>
        obj is XdmAtomicValue other && UnderlyingValue.AsMapKey(40)!.Equals(other.UnderlyingValue.AsMapKey(40));

    /// <inheritdoc/>
    public override int GetHashCode() => UnderlyingValue.AsMapKey(40)!.GetHashCode();
}
