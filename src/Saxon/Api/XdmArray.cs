// Ported from net/sf/saxon/s9api/XdmArray.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Ma.Arrays;
using Sagain.Om;

namespace Sagain.Api;

/// <summary>An array, whose members are values. Arrays are immutable: the "updating" methods return a new array.</summary>
/// <remarks>Positions are counted from 0, as in the Java.</remarks>
public class XdmArray : XdmFunctionItem
{
    /// <summary>An empty array.</summary>
    public XdmArray()
        : this(SimpleArrayItem.EmptyArray)
    {
    }

    /// <summary>Wraps an array.</summary>
    /// <param name="array">The array.</param>
    internal XdmArray(ArrayItem array)
        : base(array)
    {
    }

    /// <summary>An array of members.</summary>
    /// <param name="members">The members.</param>
    public XdmArray(IEnumerable<XdmValue> members)
        : this(FromMembers(members))
    {
    }

    /// <summary>An array of members.</summary>
    /// <param name="members">The members.</param>
    public XdmArray(List<XdmValue> members)
        : this(FromMembers(members))
    {
    }

    /// <summary>An array whose members are the items of a sequence, one each.</summary>
    /// <param name="value">The sequence.</param>
    public XdmArray(XdmValue value)
        : this(FromMembers(value ?? throw new ArgumentNullException(nameof(value))))
    {
    }

    /// <summary>An array of members.</summary>
    /// <param name="members">The members.</param>
    public XdmArray(XdmValue[] members)
        : this(FromMembers(members))
    {
    }

    private static SimpleArrayItem FromMembers(IEnumerable<XdmValue> members)
    {
        if (members is null)
        {
            throw new ArgumentNullException(nameof(members));
        }
        var values = new List<IGroundedValue>();
        foreach (var member in members)
        {
            values.Add(member.UnderlyingValue);
        }
        return new SimpleArrayItem(values);
    }

    /// <summary>The number of members.</summary>
    public int ArrayLength() => UnderlyingValue.ArrayLength;

    /// <summary>The member at a position (counted from 0).</summary>
    /// <param name="n">The position.</param>
    /// <exception cref="ArgumentOutOfRangeException">There's no member there.</exception>
    public XdmValue Get(int n)
    {
        if (n < 0 || n >= ArrayLength())
        {
            throw new ArgumentOutOfRangeException(nameof(n));
        }
        return Wrap(UnderlyingValue.Get(n));
    }

    /// <summary>An array with the member at a position (counted from 0) replaced.</summary>
    /// <param name="n">The position.</param>
    /// <param name="value">The new member.</param>
    /// <exception cref="ArgumentOutOfRangeException">There's no member there.</exception>
    public XdmArray Put(int n, XdmValue value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        if (n < 0 || n >= ArrayLength())
        {
            throw new ArgumentOutOfRangeException(nameof(n));
        }
        return (XdmArray)Wrap(UnderlyingValue.Put(n, value.UnderlyingValue));
    }

    /// <summary>An array with a member added at the end.</summary>
    /// <param name="value">The member.</param>
    public XdmArray AppendMember(XdmValue value) =>
        (XdmArray)Wrap(UnderlyingValue.Append((value ?? throw new ArgumentNullException(nameof(value))).UnderlyingValue));

    /// <summary>An array of this array's members followed by another's.</summary>
    /// <param name="value">The other array.</param>
    public XdmArray Concat(XdmArray value) =>
        (XdmArray)Wrap(UnderlyingValue.Concat((value ?? throw new ArgumentNullException(nameof(value))).UnderlyingValue));

    /// <summary>The members as a list.</summary>
    public List<XdmValue> AsList()
    {
        var result = new List<XdmValue>();
        foreach (var member in UnderlyingValue.Members())
        {
            result.Add(Wrap(member));
        }
        return result;
    }

    /// <summary>The underlying array.</summary>
    internal new ArrayItem UnderlyingValue => (ArrayItem)base.UnderlyingValue;

    /// <summary>An array whose members are .NET objects converted by <see cref="XdmValue.MakeValue"/>.</summary>
    /// <param name="input">The objects.</param>
    /// <exception cref="ArgumentException">An object can't be converted.</exception>
    public static XdmArray MakeArray(object[] input)
    {
        var result = new List<XdmValue>((input ?? throw new ArgumentNullException(nameof(input))).Length);
        foreach (var o in input)
        {
            result.Add(MakeValue(o));
        }
        return new XdmArray(result);
    }

    /// <summary>An array of <c>xs:boolean</c> values.</summary>
    /// <param name="input">The values.</param>
    public static XdmArray MakeArray(bool[] input)
    {
        var result = new List<XdmValue>((input ?? throw new ArgumentNullException(nameof(input))).Length);
        foreach (var o in input)
        {
            result.Add(new XdmAtomicValue(o));
        }
        return new XdmArray(result);
    }

    /// <summary>An array of <c>xs:long</c> values.</summary>
    /// <param name="input">The values.</param>
    public static XdmArray MakeArray(long[] input)
    {
        var result = new List<XdmValue>((input ?? throw new ArgumentNullException(nameof(input))).Length);
        foreach (var o in input)
        {
            result.Add(new XdmAtomicValue(o));
        }
        return new XdmArray(result);
    }

    /// <summary>An array of <c>xs:int</c> values.</summary>
    /// <param name="input">The values.</param>
    public static XdmArray MakeArray(int[] input)
    {
        var result = new List<XdmValue>((input ?? throw new ArgumentNullException(nameof(input))).Length);
        foreach (var o in input)
        {
            result.Add(new XdmAtomicValue(o));
        }
        return new XdmArray(result);
    }

    /// <summary>An array of <c>xs:short</c> values.</summary>
    /// <param name="input">The values.</param>
    public static XdmArray MakeArray(short[] input)
    {
        var result = new List<XdmValue>((input ?? throw new ArgumentNullException(nameof(input))).Length);
        foreach (var o in input)
        {
            result.Add(new XdmAtomicValue(o));
        }
        return new XdmArray(result);
    }

    /// <summary>An array of <c>xs:unsignedByte</c> values.</summary>
    /// <param name="input">The values.</param>
    public static XdmArray MakeArray(byte[] input)
    {
        var result = new List<XdmValue>((input ?? throw new ArgumentNullException(nameof(input))).Length);
        foreach (var o in input)
        {
            result.Add(new XdmAtomicValue(o));
        }
        return new XdmArray(result);
    }

    /// <summary>An array of <c>xs:byte</c> values.</summary>
    /// <param name="input">The values.</param>
    public static XdmArray MakeArray(sbyte[] input)
    {
        var result = new List<XdmValue>((input ?? throw new ArgumentNullException(nameof(input))).Length);
        foreach (var o in input)
        {
            result.Add(new XdmAtomicValue(o));
        }
        return new XdmArray(result);
    }

    /// <summary>An array of <c>xs:double</c> values.</summary>
    /// <param name="input">The values.</param>
    public static XdmArray MakeArray(double[] input)
    {
        var result = new List<XdmValue>((input ?? throw new ArgumentNullException(nameof(input))).Length);
        foreach (var o in input)
        {
            result.Add(new XdmAtomicValue(o));
        }
        return new XdmArray(result);
    }
}
