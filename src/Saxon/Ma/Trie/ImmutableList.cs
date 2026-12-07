// Ported from net/sf/saxon/ma/trie/ImmutableList.java (Saxon-HE 13.1).
// Copyright (c) 2012 Michael Froh; released under MPL 2.0 by Saxonica Limited with permission
// from the author; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;
using System.Text;

namespace Saxon.Ma.Trie;

/// <summary>An immutable singly linked list.</summary>
/// <typeparam name="T">The element type.</typeparam>
public abstract class ImmutableList<T> : IEnumerable<T>, IEquatable<ImmutableList<T>>
{
    private protected ImmutableList()
    {
    }

    /// <summary>The empty list.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1000:Do not declare static members on generic types", Justification = "Keeps the Java's ImmutableList.empty().")]
    public static ImmutableList<T> Empty { get; } = new EmptyList();

    /// <summary>The first element.</summary>
    /// <exception cref="InvalidOperationException">The list is empty.</exception>
    public abstract T Head { get; }

    /// <summary>The list without its first element.</summary>
    /// <exception cref="InvalidOperationException">The list is empty.</exception>
    public abstract ImmutableList<T> Tail { get; }

    /// <summary>Whether the list is empty.</summary>
    public abstract bool IsEmpty { get; }

    /// <summary>The number of elements.</summary>
    public int Size
    {
        get
        {
            var input = this;
            var size = 0;
            while (!input.IsEmpty)
            {
                size++;
                input = input.Tail;
            }
            return size;
        }
    }

    /// <summary>A list with an element added at the front.</summary>
    /// <param name="element">The element.</param>
    public ImmutableList<T> Prepend(T element) => new NonEmptyList(element, this);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as ImmutableList<T>);

    /// <summary>Whether two lists have equal elements in the same order.</summary>
    /// <param name="other">The other list.</param>
    public bool Equals(ImmutableList<T>? other)
    {
        if (other is null)
        {
            return false;
        }
        if (ReferenceEquals(other, this))
        {
            return true;
        }
        using var thisIter = GetEnumerator();
        using var otherIter = other.GetEnumerator();
        bool thisHas, otherHas;
        while ((thisHas = thisIter.MoveNext()) & (otherHas = otherIter.MoveNext()))
        {
            if (!EqualityComparer<T>.Default.Equals(thisIter.Current, otherIter.Current))
            {
                return false;
            }
        }
        return thisHas == otherHas;
    }

    /// <summary>A hash code (the Java doesn't override <c>hashCode</c>; .NET needs one with <c>Equals</c>).</summary>
    public override int GetHashCode()
    {
        var h = 17;
        foreach (var element in this)
        {
            h = (h * 31) + (element is null ? 0 : EqualityComparer<T>.Default.GetHashCode(element));
        }
        return h;
    }

    /// <inheritdoc/>
    public IEnumerator<T> GetEnumerator()
    {
        for (var list = this; !list.IsEmpty; list = list.Tail)
        {
            yield return list.Head;
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <inheritdoc/>
    public override string ToString()
    {
        var builder = new StringBuilder("[");
        var first = true;
        foreach (var elem in this)
        {
            if (!first)
            {
                builder.Append(", ");
            }
            builder.Append(elem);
            first = false;
        }
        builder.Append(']');
        return builder.ToString();
    }

    /// <summary>The list in reverse order.</summary>
    public ImmutableList<T> Reverse()
    {
        var result = Empty;
        foreach (var element in this)
        {
            result = result.Prepend(element);
        }
        return result;
    }

    private sealed class EmptyList : ImmutableList<T>
    {
        public override T Head => throw new InvalidOperationException("head() called on empty list");

        public override ImmutableList<T> Tail => throw new InvalidOperationException("head() called on empty list");

        public override bool IsEmpty => true;
    }

    private sealed class NonEmptyList : ImmutableList<T>
    {
        private readonly T _element;
        private readonly ImmutableList<T> _tail;

        internal NonEmptyList(T element, ImmutableList<T> tail)
        {
            _element = element;
            _tail = tail;
        }

        public override T Head => _element;

        public override ImmutableList<T> Tail => _tail;

        public override bool IsEmpty => false;
    }
}
