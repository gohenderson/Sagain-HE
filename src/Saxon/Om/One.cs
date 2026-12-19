// Ported from net/sf/saxon/om/One.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Str;
using Sagain.Value;

namespace Sagain.Om;

/// <summary>A sequence of exactly one item of a type. (Java <c>One</c>.)</summary>
/// <typeparam name="T">The type of the item.</typeparam>
internal class One<T> : ZeroOrOne<T>
    where T : class, IItem
{
    /// <summary>A sequence of the item.</summary>
    public One(T item)
        : base(item ?? throw new ArgumentNullException(nameof(item)))
    {
    }
}

/// <summary>
/// Makers of one-item sequences. (Java <c>One</c>'s static methods; renamed from
/// <c>bool</c>, <c>string</c>, <c>integer</c> and <c>dbl</c>, which name types in C#.)
/// </summary>
internal static class One
{
    /// <summary>An xs:boolean (Java <c>bool</c>).</summary>
    public static One<BooleanValue> OfBoolean(bool value) => new(BooleanValue.Get(value));

    /// <summary>An xs:string (Java <c>string</c>).</summary>
    public static One<StringValue> OfString(string value) => new(new StringValue(value));

    /// <summary>An xs:string (Java <c>string</c>).</summary>
    public static One<StringValue> OfString(UnicodeString value) => new(new StringValue(value));

    /// <summary>An xs:integer (Java <c>integer</c>).</summary>
    public static One<IntegerValue> OfInteger(long value) => new(new Int64Value(value));

    /// <summary>An xs:double (Java <c>dbl</c>).</summary>
    public static One<DoubleValue> OfDouble(double value) => new(new DoubleValue(value));
}
