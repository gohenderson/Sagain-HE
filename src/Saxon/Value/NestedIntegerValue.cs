// Ported from net/sf/saxon/value/NestedIntegerValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;
using Sagain.Trans;

namespace Sagain.Value;

/// <summary>
/// A sequence of integers such as 1.12.5, compared component by component: used for import
/// precedences of stylesheet modules. (Java <c>NestedIntegerValue</c>.)
/// </summary>
/// <remarks>The Java's <c>ONE</c> and <c>TWO</c> are mutable static fields; here they are
/// read-only properties. The Java's constructor from a string drops what it parses, leaving an
/// unusable value (SAXON-BUGS.md); here <see cref="Parse"/> is the only way from a string.</remarks>
internal sealed class NestedIntegerValue : IComparable<NestedIntegerValue>, IEquatable<NestedIntegerValue>
{
    private readonly int[] _value;

    /// <summary>The value 1.</summary>
    public static NestedIntegerValue One { get; } = new([1]);

    /// <summary>The value 2.</summary>
    public static NestedIntegerValue Two { get; } = new([2]);

    /// <summary>A value with these components.</summary>
    public NestedIntegerValue(int[] val)
    {
        _value = val;
    }

    /// <summary>A value parsed from components separated by dots.</summary>
    /// <exception cref="XPathException">A component isn't an integer.</exception>
    public static NestedIntegerValue Parse(string v)
    {
        var tokens = v.Split(['.'], StringSplitOptions.RemoveEmptyEntries);
        var values = new int[tokens.Length];
        for (var i = 0; i < tokens.Length; i++)
        {
            if (!int.TryParse(tokens[i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out values[i]))
            {
                throw new XPathException("Nested integer value has incorrect format: " + v);
            }
        }
        return new NestedIntegerValue(values);
    }

    /// <summary>This value with one more component at the end.</summary>
    public NestedIntegerValue Append(int leaf)
    {
        var v = new int[_value.Length + 1];
        Array.Copy(_value, v, _value.Length);
        v[_value.Length] = leaf;
        return new NestedIntegerValue(v);
    }

    /// <summary>This value without its last component, or null if it has none.</summary>
    public NestedIntegerValue? Stem
    {
        get
        {
            if (_value.Length == 0)
            {
                return null;
            }
            var v = new int[_value.Length - 1];
            Array.Copy(_value, v, v.Length);
            return new NestedIntegerValue(v);
        }
    }

    /// <summary>The number of components.</summary>
    public int Depth => _value.Length;

    /// <summary>The last component, or -1 if there are none.</summary>
    public int Leaf => _value.Length == 0 ? -1 : _value[_value.Length - 1];

    /// <inheritdoc/>
    public bool Equals(NestedIntegerValue? other) =>
        other is not null && _value.AsSpan().SequenceEqual(other._value);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is NestedIntegerValue other && Equals(other);

    /// <summary>The hash code of the components, as Java's <c>Arrays.hashCode</c>.</summary>
    public override int GetHashCode()
    {
        var h = 1;
        foreach (var i in _value)
        {
            h = unchecked((31 * h) + i);
        }
        return h;
    }

    /// <summary>Compares component by component; a value that is a prefix of another comes first.</summary>
    public int CompareTo(NestedIntegerValue? other)
    {
        if (other is null)
        {
            return 1;
        }
        for (var i = 0; i < _value.Length && i < other._value.Length; i++)
        {
            if (_value[i] != other._value[i])
            {
                return _value[i] < other._value[i] ? -1 : 1;
            }
        }
        return Math.Sign(_value.Length - other._value.Length);
    }

    /// <summary>Whether two values are equal (both may be null).</summary>
    public static bool operator ==(NestedIntegerValue? left, NestedIntegerValue? right) =>
        left is null ? right is null : left.Equals(right);

    /// <summary>Whether two values differ.</summary>
    public static bool operator !=(NestedIntegerValue? left, NestedIntegerValue? right) => !(left == right);

    /// <summary>Whether one value comes before another.</summary>
    public static bool operator <(NestedIntegerValue left, NestedIntegerValue right) => left.CompareTo(right) < 0;

    /// <summary>Whether one value comes before or equals another.</summary>
    public static bool operator <=(NestedIntegerValue left, NestedIntegerValue right) => left.CompareTo(right) <= 0;

    /// <summary>Whether one value comes after another.</summary>
    public static bool operator >(NestedIntegerValue left, NestedIntegerValue right) => left.CompareTo(right) > 0;

    /// <summary>Whether one value comes after or equals another.</summary>
    public static bool operator >=(NestedIntegerValue left, NestedIntegerValue right) => left.CompareTo(right) >= 0;

    /// <summary>The components separated by dots.</summary>
    public override string ToString()
    {
        var builder = new StringBuilder().Append(_value[0].ToString(CultureInfo.InvariantCulture));
        for (var i = 1; i < _value.Length; i++)
        {
            builder.Append('.').Append(_value[i].ToString(CultureInfo.InvariantCulture));
        }
        return builder.ToString();
    }
}
