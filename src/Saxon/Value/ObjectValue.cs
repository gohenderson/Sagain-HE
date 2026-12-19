// Ported from net/sf/saxon/value/ObjectValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>An external object wrapping a .NET object: an item of an external object type.</summary>
/// <remarks>
/// The Java's generic <c>ObjectValue&lt;T&gt;</c> is this class and <see cref="ObjectValue{T}"/>,
/// which adds the typed <see cref="ObjectValue{T}.Value"/>: .NET's generic classes of different
/// type arguments are different classes, and the Java compares any two <c>ObjectValue</c>s.
/// </remarks>
internal abstract class ObjectValue : IAnyExternalObject
{
    private readonly object _value;

    /// <summary>Wraps an object.</summary>
    /// <param name="value">The object; not null.</param>
    /// <param name="theInterface">The interface (or class) of the object that matters, or null.</param>
    protected ObjectValue(object value, System.Type? theInterface)
    {
        _value = value ?? throw new ArgumentNullException(nameof(value), "External object cannot wrap a null");
        Interface = theInterface;
    }

    /// <summary>The interface given when the object was wrapped, or null.</summary>
    public System.Type? Interface { get; }

    /// <inheritdoc/>
    public object WrappedObject => _value;

    /// <inheritdoc/>
    public Genre Genre => Genre.External;

    /// <summary>Null: the item has no label. (Java <c>Item.getLabel()</c>'s default.)</summary>
    public Ma.Map.MapItem? Label => null;

    /// <summary>The string value: the object's <c>ToString()</c>.</summary>
    public UnicodeString UnicodeStringValue => StringView.Tidy(_value.ToString() ?? "");

    /// <inheritdoc/>
    public string StringValue => UnicodeStringValue.ToString();

    /// <summary>Atomizes the object to its string value, as an <c>xs:string</c>.</summary>
    public IAtomicSequence Atomize() => new StringValue(UnicodeStringValue.Tidy());

    /// <summary>The object's type: a <see cref="DotNetExternalObjectType"/> for its class.</summary>
    /// <param name="th">The type hierarchy.</param>
    public IItemType GetItemType(TypeHierarchy th)
    {
        if (th is null)
        {
            throw new ArgumentNullException(nameof(th));
        }
        lock (th.Configuration)
        {
            return DotNetExternalObjectType.Of(_value.GetType());
        }
    }

    /// <summary>The name of an object's type, for messages: <c>clitype:</c> and the .NET type's full name.</summary>
    /// <param name="value">The object.</param>
    public static string DisplayTypeName(object value) =>
        "clitype:" + (value ?? throw new ArgumentNullException(nameof(value))).GetType().FullName;

    /// <summary>An external object is true.</summary>
    public bool EffectiveBooleanValue() => true;

    /// <inheritdoc/>
    public IItem Head() => this;

    /// <inheritdoc/>
    public ISequenceIterator Iterate() => SingletonIterator.MakeIterator(this);

    /// <inheritdoc/>
    public IItem? ItemAt(int n) => ItemDefaults.ItemAt(this, n);

    /// <inheritdoc/>
    public IGroundedValue Subsequence(int start, int length) => ItemDefaults.Subsequence(this, start, length);

    /// <inheritdoc/>
    public int Length => 1;

    /// <inheritdoc/>
    public IGroundedValue Reduce() => this;

    /// <inheritdoc/>
    public IGroundedValue Materialize() => this;

    /// <inheritdoc/>
    public ISequence MakeRepeatable() => this;

    /// <inheritdoc/>
    public IGroundedValue Concatenate(params IGroundedValue[] others) => GroundedValueDefaults.Concatenate(this, others);

    /// <summary>Two external objects are equal if their objects are (<see cref="object.Equals(object)"/>).</summary>
    /// <param name="obj">The other.</param>
    public override bool Equals(object? obj) => obj is ObjectValue other && _value.Equals(other._value);

    /// <inheritdoc/>
    public override int GetHashCode() => _value.GetHashCode();

    /// <summary>A short description: the object's string, after its class name in parentheses
    /// unless the string starts with the class's full name.</summary>
    public string ToShortString()
    {
        var v = _value.ToString() ?? "";
        var type = _value.GetType();
        if (v.StartsWith(type.FullName ?? type.Name, StringComparison.Ordinal))
        {
            return v;
        }
        return "(" + type.Name + ")" + Err.Truncate30(StringView.Tidy(v));
    }
}

/// <summary>An external object wrapping a .NET object of a known type.</summary>
/// <typeparam name="T">The type of the wrapped object.</typeparam>
internal class ObjectValue<T> : ObjectValue
    where T : notnull
{
    /// <summary>Wraps an object.</summary>
    /// <param name="value">The object; not null.</param>
    public ObjectValue(T value)
        : base(value, null)
    {
    }

    /// <summary>Wraps an object, recording the interface it is used through.</summary>
    /// <param name="value">The object; not null.</param>
    /// <param name="theInterface">The interface (or class) of the object that matters.</param>
    public ObjectValue(T value, System.Type theInterface)
        : base(value, theInterface ?? throw new ArgumentNullException(nameof(theInterface)))
    {
    }

    /// <summary>The wrapped object.</summary>
    public T Value => (T)WrappedObject;
}
