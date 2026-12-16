// Ported from net/sf/saxon/value/BinaryValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Diagnostics.CodeAnalysis;
using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>A binary value: xs:hexBinary or xs:base64Binary.</summary>
[SuppressMessage("Design", "CA1036:Override methods on comparable types", Justification = "Compared by XPath's rules through IXPathComparable, as in the Java; operators would suggest an ordering that NaN and mixed types don't have.")]
internal abstract class BinaryValue : AtomicValue, IAtomicMatchKey, IXPathComparable
{
    private readonly byte[] _binaryValue;

    /// <summary>A binary value of a type. The array is kept, not copied.</summary>
    protected BinaryValue(IAtomicMetadata type, byte[] binaryValue)
        : base(type)
    {
        _binaryValue = binaryValue ?? throw new ArgumentNullException(nameof(binaryValue));
    }

    /// <summary>A hash code from the first 64 bytes, as the Java computes it (bytes are signed there).</summary>
    protected static int ByteArrayHashCode(ReadOnlySpan<byte> value)
    {
        long h = 0;
        for (var i = 0; i < Math.Min(value.Length, 64); i++)
        {
            h = (h << 1) ^ (sbyte)value[i];
        }
        return (int)((h >> 32) ^ h);
    }

    /// <summary>The bytes (Java <c>getBinaryValue()</c>, which hands out the array itself).</summary>
    public ReadOnlySpan<byte> Bytes => _binaryValue;

    /// <summary>The bytes as an array, for subclasses.</summary>
    protected byte[] RawBytes => _binaryValue;

    /// <summary>The number of bytes.</summary>
    public int LengthInOctets => _binaryValue.Length;

    /// <summary>Whether the value starts with these bytes.</summary>
    public bool StartsWith(ReadOnlySpan<byte> bytes) =>
        _binaryValue.Length >= bytes.Length && _binaryValue.AsSpan(0, bytes.Length).SequenceEqual(bytes);

    /// <inheritdoc/>
    public override IAtomicMatchKey? GetXPathMatchKey(IStringCollator collator, int implicitTimezone, int specVersion) =>
        AsMapKey(specVersion);

    /// <inheritdoc/>
    public override IAtomicMatchKey? AsMapKey(int specVersion) =>
        specVersion >= 40 ? new BinaryMatchKey40(this) : new BinaryMatchKey31(this);

    /// <inheritdoc/>
    public override IXPathComparable? GetXPathComparable(IStringCollator collator, int implicitTimezone, int specVersion) =>
        specVersion >= 40 ? this : new XPath31Comparable(this);

    /// <summary>Whether the other is a binary value with the same bytes (hex or base64 alike).</summary>
    public override bool Equals(object? obj) => obj is BinaryValue b && _binaryValue.AsSpan().SequenceEqual(b._binaryValue);

    /// <summary>A hash code from the first 64 bytes.</summary>
    public override int GetHashCode() => ByteArrayHashCode(_binaryValue);

    /// <summary>Compares the bytes as unsigned numbers, then the lengths.</summary>
    /// <exception cref="InvalidCastException">The other isn't a binary value.</exception>
    public virtual int CompareTo(IXPathComparable? other)
    {
        if (other is BinaryValue b)
        {
            return CompareBytes(_binaryValue, b._binaryValue);
        }
        throw new InvalidCastException("Cannot compare " + ItemType + " to " + other);
    }

    /// <summary>Compares two byte arrays as unsigned bytes, then by length.</summary>
    protected static int CompareBytes(byte[] a, byte[] b)
    {
        if (a is null)
        {
            throw new ArgumentNullException(nameof(a));
        }
        if (b is null)
        {
            throw new ArgumentNullException(nameof(b));
        }
        var shorter = Math.Min(a.Length, b.Length);
        for (var i = 0; i < shorter; i++)
        {
            if (a[i] != b[i])
            {
                return a[i] < b[i] ? -1 : +1;
            }
        }
        return Math.Sign(a.Length - b.Length);
    }

    // XPath 3.1 doesn't compare hexBinary with base64Binary.
    private sealed class XPath31Comparable : IXPathComparable
    {
        private readonly BinaryValue _binaryValue;

        public XPath31Comparable(BinaryValue binaryValue)
        {
            _binaryValue = binaryValue;
        }

        public int CompareTo(IXPathComparable? other)
        {
            if (other is XPath31Comparable o)
            {
                if (!ReferenceEquals(_binaryValue.PrimitiveType, o._binaryValue.PrimitiveType))
                {
                    throw new InvalidCastException("Comparison of hexBinary to base64Binary requires 4.0 to be enabled");
                }
                return _binaryValue.CompareTo(o._binaryValue);
            }
            throw new InvalidCastException("Cannot compare " + _binaryValue.PrimitiveType + " to " + other?.GetType().Name);
        }
    }
}
