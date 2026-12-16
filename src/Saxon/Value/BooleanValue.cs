// Ported from net/sf/saxon/value/BooleanValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Diagnostics.CodeAnalysis;
using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>An xs:boolean value.</summary>
[SuppressMessage("Design", "CA1036:Override methods on comparable types", Justification = "Compared by XPath's rules through IXPathComparable, as in the Java; operators would suggest an ordering that NaN and mixed types don't have.")]
internal sealed class BooleanValue : AtomicValue, IXPathComparable, IAtomicMatchKey
{
    private readonly bool _value;

    /// <summary>xs:boolean true.</summary>
    public static readonly BooleanValue True = new(true);

    /// <summary>xs:boolean false.</summary>
    public static readonly BooleanValue False = new(false);

    private BooleanValue(bool value)
        : base(BuiltInAtomicType.Boolean)
    {
        _value = value;
    }

    /// <summary>A boolean with a type derived from xs:boolean.</summary>
    public BooleanValue(bool value, IAtomicMetadata typeLabel)
        : base(typeLabel)
    {
        _value = value;
    }

    /// <summary><see cref="True"/> or <see cref="False"/>.</summary>
    public static BooleanValue Get(bool value) => value ? True : False;

    /// <inheritdoc/>
    public override AtomicValue WithMetadata(IAtomicMetadata metadata) =>
        ReferenceEquals(metadata, BuiltInAtomicType.Boolean) ? Get(_value) : new BooleanValue(_value, metadata);

    /// <summary>
    /// A boolean from its lexical form: "true", "false", "1" or "0", with leading and trailing
    /// whitespace allowed; otherwise a failure (FORG0001).
    /// </summary>
    public static IConversionResult FromString(UnicodeString s)
    {
        if (s is null)
        {
            throw new ArgumentNullException(nameof(s));
        }
        var start = Whitespace.TrimmedStart(s);
        var end = Whitespace.TrimmedEnd(s);
        if (start >= 0)
        {
            var len = end - start;
            if (len == 1)
            {
                var first = s.CodePointAt(start);
                if (first == '0')
                {
                    return False;
                }
                if (first == '1')
                {
                    return True;
                }
            }
            else if (len == 4)
            {
                if (s.CodePointAt(start++) == 't' && s.CodePointAt(start++) == 'r'
                    && s.CodePointAt(start++) == 'u' && s.CodePointAt(start) == 'e')
                {
                    return True;
                }
            }
            else if (len == 5)
            {
                if (s.CodePointAt(start++) == 'f' && s.CodePointAt(start++) == 'a'
                    && s.CodePointAt(start++) == 'l' && s.CodePointAt(start++) == 's'
                    && s.CodePointAt(start) == 'e')
                {
                    return False;
                }
            }
        }
        var err = new ValidationFailure("The string " + Err.Wrap(s, Err.Value) + " cannot be cast to a boolean");
        err.SetErrorCode("FORG0001");
        return err;
    }

    /// <summary>The value as a .NET bool.</summary>
    public bool BoolValue => _value;

    /// <summary>The value itself.</summary>
    public override bool EffectiveBooleanValue() => _value;

    /// <inheritdoc/>
    public override BuiltInAtomicType PrimitiveType => BuiltInAtomicType.Boolean;

    /// <inheritdoc/>
    public override UnicodeString PrimitiveStringValue => _value ? StringConstants.True : StringConstants.False;

    /// <inheritdoc/>
    public override IAtomicMatchKey? GetXPathMatchKey(IStringCollator collator, int implicitTimezone, int specVersion) => this;

    /// <inheritdoc/>
    public override IXPathComparable? GetXPathComparable(IStringCollator collator, int implicitTimezone, int specVersion) => this;

    /// <summary>Compares with another boolean: false before true.</summary>
    /// <exception cref="InvalidCastException">The other isn't a boolean.</exception>
    public int CompareTo(IXPathComparable? other)
    {
        if (other is BooleanValue b)
        {
            if (_value == b._value)
            {
                return 0;
            }
            return _value ? +1 : -1;
        }
        throw new InvalidCastException("Cannot compare xs:boolean to " + other);
    }

    /// <summary>Whether the other is a boolean with the same value.</summary>
    public override bool Equals(object? obj) => obj is BooleanValue b && _value == b._value;

    /// <summary>A hash code for true or false.</summary>
    public override int GetHashCode() => _value ? 0x1f2f3f4f : 0x1e2e3e4e;

    /// <summary>The value as XPath writes it: <c>true()</c> or <c>false()</c>.</summary>
    public override string Show() => UnicodeStringValue + "()";
}
