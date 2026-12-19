// Ported from net/sf/saxon/value/StringValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Diagnostics.CodeAnalysis;
using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Str;
using Sagain.Tree.Iter;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>
/// An xs:string value, or a value of a type derived from it, or xs:untypedAtomic (which
/// behaves the same way). The content is a <see cref="UnicodeString"/>, so lengths and
/// positions count code points.
/// </summary>
/// <remarks>
/// Not ported: <c>CharacterIterator</c>, which nothing uses (<see cref="IterateCharacters"/>
/// does its job).
/// </remarks>
internal class StringValue : AtomicValue
{
    /// <summary>The zero-length string.</summary>
    public static readonly StringValue EmptyString = new(EmptyUnicodeString.Instance);

    /// <summary>A single space.</summary>
    public static readonly StringValue SingleSpace = new(StringConstants.SingleSpace);

    /// <summary>The string "true".</summary>
    public static readonly StringValue True = new(StringConstants.True);

    /// <summary>The string "false".</summary>
    public static readonly StringValue False = new(StringConstants.False);

    /// <summary>A carriage return.</summary>
    public static readonly StringValue CR = new("\r");

    /// <summary>A line feed.</summary>
    public static readonly StringValue LF = new("\n");

    /// <summary>The zero-length xs:untypedAtomic value.</summary>
    public static readonly StringValue ZeroLengthUntyped = MakeUntypedAtomic(EmptyUnicodeString.Instance);

    /// <summary>The content (Java <c>content</c>, <c>getContent()</c>).</summary>
    public UnicodeString Content { get; }

    /// <summary>The zero-length xs:string.</summary>
    protected StringValue()
        : this(BuiltInAtomicType.String)
    {
    }

    /// <summary>The zero-length string with a type.</summary>
    protected StringValue(IAtomicMetadata typeLabel)
        : base(typeLabel)
    {
        Content = EmptyUnicodeString.Instance;
    }

    /// <summary>An xs:string.</summary>
    public StringValue(UnicodeString content)
        : this(content, BuiltInAtomicType.String)
    {
    }

    /// <summary>A string with a type, which must be xs:string, a type derived from it, or xs:untypedAtomic.</summary>
    public StringValue(UnicodeString content, IAtomicMetadata type)
        : base(type)
    {
        Content = content ?? throw new ArgumentNullException(nameof(content));
    }

    /// <summary>An xs:string from a .NET string.</summary>
    public StringValue(string value)
        : this(value, BuiltInAtomicType.String)
    {
    }

    /// <summary>A string with a type from a .NET string.</summary>
    public StringValue(string value, IAtomicMetadata typeLabel)
        : base(typeLabel)
    {
        Content = StringTool.FromCharSequence(value);
    }

    /// <summary>An xs:untypedAtomic value.</summary>
    public static StringValue MakeUntypedAtomic(UnicodeString value) => new(value, BuiltInAtomicType.UntypedAtomic);

    /// <inheritdoc/>
    public override AtomicValue WithMetadata(IAtomicMetadata metadata) =>
        ReferenceEquals(metadata, Metadata) ? this : new StringValue(Content, metadata);

    /// <summary>An xs:string from a .NET string with no characters outside the BMP.</summary>
    public static StringValue Bmp(string content) => new(BmpString.Of(content));

    /// <inheritdoc/>
    public override BuiltInAtomicType PrimitiveType =>
        ReferenceEquals(ItemType, BuiltInAtomicType.UntypedAtomic) ? BuiltInAtomicType.UntypedAtomic : BuiltInAtomicType.String;

    /// <summary>An xs:string, or <see cref="EmptyString"/> if the value is null or empty.</summary>
    public static StringValue MakeStringValue(string? value) =>
        string.IsNullOrEmpty(value) ? EmptyString : new StringValue(value!);

    /// <summary>An xs:string, or <see cref="EmptyString"/> if the value is null or empty.</summary>
    public static StringValue MakeUStringValue(UnicodeString? value) =>
        value is null || value.IsEmpty ? EmptyString : new StringValue(value);

    /// <inheritdoc/>
    public override UnicodeString PrimitiveStringValue => Content;

    /// <summary>The length in code points (Java <c>length</c>).</summary>
    public long StringLength => Content.Length;

    /// <summary>The length in code points, as an int (Java <c>length32</c>).</summary>
    public int StringLength32 => Content.Length32;

    /// <summary>Whether the string is empty.</summary>
    public bool IsEmpty => Content.IsEmpty;

    /// <summary>An iterator over the string's code points, as xs:integer values.</summary>
    public IAtomicIterator IterateCharacters() => new CodepointIterator(Content.CodePoints());

    /// <summary>The same value, stored as compactly as possible.</summary>
    public StringValue Economize()
    {
        var c2 = Content.Economize();
        return ReferenceEquals(c2, Content) ? this : new StringValue(c2, Metadata);
    }

    /// <inheritdoc/>
    public override IAtomicMatchKey? GetXPathMatchKey(IStringCollator collator, int implicitTimezone, int specVersion)
    {
        if (collator is null)
        {
            throw new ArgumentNullException(nameof(collator));
        }
        return collator.GetCollationKey(UnicodeStringValue);
    }

    /// <inheritdoc/>
    public override IAtomicMatchKey? AsMapKey(int specVersion) => UnicodeStringValue;

    /// <summary>
    /// The value's codepoint collation key: three bytes for each code point, as an
    /// xs:base64Binary value.
    /// </summary>
    public Base64BinaryValue CodepointCollationKey
    {
        get
        {
            var len = Content.Length32;
            var result = new byte[len * 3];
            for (int i = 0, j = 0; i < len; i++)
            {
                var c = Content.CodePointAt(i);
                result[j++] = (byte)(c >> 16);
                result[j++] = (byte)(c >> 8);
                result[j++] = (byte)c;
            }
            return new Base64BinaryValue(result);
        }
    }

    /// <summary>The code points of the string.</summary>
    public IEnumerable<int> CodePoints() => Content.CodePoints();

    /// <summary>A hash code from the first 100 code points.</summary>
    public override int GetHashCode()
    {
        var h = 0;
        var count = 0;
        foreach (var c in CodePoints())
        {
            h = unchecked((31 * h) + c);
            if (++count >= 100)
            {
                break;
            }
        }
        return h;
    }

    /// <summary>Whether the other is a string value with the same code points (whatever its type).</summary>
    public override bool Equals(object? obj) => obj is StringValue sv && Content.Equals(sv.Content);

    /// <summary>True unless the string is empty.</summary>
    public override bool EffectiveBooleanValue() => !IsEmpty;

    /// <summary>The string.</summary>
    public override string ToString() => Content.ToString();

    /// <inheritdoc/>
    public override UnicodeString UnicodeStringValue => Content;

    /// <summary>The string in quotes, shortened to 40 characters, with "u" in front for xs:untypedAtomic.</summary>
    public override string ToShortString()
    {
        var s = Content.ToString();
        if (s.Length > 40)
        {
            s = s.Substring(0, 20) + " ... " + s.Substring(s.Length - 20);
        }
        s = "\"" + s + "\"";
        if (ReferenceEquals(ItemType, BuiltInAtomicType.UntypedAtomic))
        {
            s = "u" + s;
        }
        return s;
    }

    /// <summary>A string compared under a collation.</summary>
    [SuppressMessage("Design", "CA1036:Override methods on comparable types", Justification = "Compared by XPath's rules through IXPathComparable, as in the Java.")]
    public class StringXPathComparable : IXPathComparable
    {
        private readonly IStringCollator _collator;
        private readonly UnicodeString _value;

        /// <summary>A string to compare under a collation.</summary>
        public StringXPathComparable(UnicodeString value, IStringCollator collator)
        {
            _collator = collator ?? throw new ArgumentNullException(nameof(collator));
            _value = value ?? throw new ArgumentNullException(nameof(value));
        }

        /// <summary>Compares with a string value or another string comparable.</summary>
        /// <exception cref="InvalidCastException">The other isn't a string.</exception>
        public int CompareTo(IXPathComparable? other)
        {
            if (other is StringValue sv)
            {
                return _collator.CompareStrings(_value, sv.Content);
            }
            if (other is StringXPathComparable sc)
            {
                return _collator.CompareStrings(_value, sc._value);
            }
            var o = other?.ToString();
            if (other is AtomicValue av)
            {
                o = av.ItemType + " value " + o;
            }
            throw new InvalidCastException("Cannot compare xs:string value '" + _value + "' to " + o);
        }
    }

    /// <inheritdoc/>
    public override IXPathComparable? GetXPathComparable(IStringCollator collator, int implicitTimezone, int specVersion) =>
        new StringXPathComparable(Content, collator);

    /// <summary>Whether the other is a string of the same kind (string, anyURI or untypedAtomic) with the same code points.</summary>
    public override bool IsIdentical(AtomicValue v) =>
        v is StringValue
        && (this is AnyUriValue) == (v is AnyUriValue)
        && IsUntypedAtomic == v.IsUntypedAtomic
        && Equals(v);

    /// <summary>A string consumer that collects a string value.</summary>
    public sealed class Builder : AbstractUniStringConsumer
    {
        private readonly UnicodeBuilder _buffer = new();

        /// <inheritdoc/>
        public override IUniStringConsumer Accept(UnicodeString chars)
        {
            _buffer.Accept(chars);
            return this;
        }

        /// <summary>The string collected so far.</summary>
        public UnicodeString StringValue => _buffer.ToUnicodeString();
    }
}
