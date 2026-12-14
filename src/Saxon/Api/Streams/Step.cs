// Ported from net/sf/saxon/s9api/streams/Step.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api.Streams;

/// <summary>
/// A step: a function from an item to a sequence of items, like a step in an XPath path
/// expression. <see cref="Steps"/> has the steps for the XPath axes; steps combine with
/// <see cref="Where"/>, <see cref="Then{U}"/> and the others here.
/// </summary>
/// <remarks>
/// The Java's <c>Function&lt;XdmItem, Stream&lt;? extends T&gt;&gt;</c> is a function to an
/// <see cref="IEnumerable{T}"/>. A step can be made from a delegate with <see cref="Of"/>.
/// </remarks>
/// <typeparam name="T">The kind of item the step gives.</typeparam>
public abstract class Step<T>
    where T : XdmItem
{
    /// <summary>The items the step gives from an item.</summary>
    /// <param name="item">The item the step starts from.</param>
    public abstract IEnumerable<T> Apply(XdmItem item);

    /// <summary>A step from a function.</summary>
    /// <param name="function">The function.</param>
    public static Step<T> Of(Func<XdmItem, IEnumerable<T>> function) =>
        new FunctionStep(function ?? throw new ArgumentNullException(nameof(function)));

    /// <summary>The items this step gives that satisfy a condition.</summary>
    /// <param name="predicate">The condition.</param>
    public Step<T> Where(Func<T, bool> predicate)
    {
        if (predicate is null)
        {
            throw new ArgumentNullException(nameof(predicate));
        }
        return Of(item => Filter(Apply(item), predicate));
    }

    private static IEnumerable<T> Filter(IEnumerable<T> items, Func<T, bool> predicate)
    {
        foreach (var t in items)
        {
            if (predicate(t))
            {
                yield return t;
            }
        }
    }

    /// <summary>The items this step gives followed by those another gives.</summary>
    /// <param name="other">The other step.</param>
    public Step<T> Cat(Step<T> other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        return Of(item => Concatenate(Apply(item), other.Apply(item)));
    }

    private static IEnumerable<T> Concatenate(IEnumerable<T> first, IEnumerable<T> second)
    {
        foreach (var t in first)
        {
            yield return t;
        }
        foreach (var t in second)
        {
            yield return t;
        }
    }

    /// <summary>The first item this step gives, if any.</summary>
    public Step<T> First() => Of(item => ItemAt(Apply(item), 0));

    /// <summary>The last item this step gives, if any.</summary>
    public Step<T> Last() => Of(item =>
    {
        T? last = null;
        foreach (var t in Apply(item))
        {
            last = t;
        }
        return last is null ? [] : [last];
    });

    /// <summary>The item at a position (counted from 0) of those this step gives, if any.</summary>
    /// <param name="index">The position.</param>
    public Step<T> At(long index) => Of(item => ItemAt(Apply(item), (int)Math.Min(index, int.MaxValue)));

    // The item at a position, as a sequence of none or one, read lazily.
    private static IEnumerable<T> ItemAt(IEnumerable<T> items, int index)
    {
        foreach (var t in items)
        {
            if (index-- <= 0)
            {
                yield return t;
                yield break;
            }
        }
    }

    /// <summary>Applies another step to each item this step gives.</summary>
    /// <param name="next">The other step.</param>
    /// <typeparam name="TU">The kind of item the other step gives.</typeparam>
    public Step<TU> Then<TU>(Step<TU> next)
        where TU : XdmItem
    {
        if (next is null)
        {
            throw new ArgumentNullException(nameof(next));
        }
        return Step<TU>.Of(item => FlatMap(Apply(item), next));
    }

    private static IEnumerable<TU> FlatMap<TU>(IEnumerable<T> items, Step<TU> next)
        where TU : XdmItem
    {
        foreach (var t in items)
        {
            foreach (var u in next.Apply(t))
            {
                yield return u;
            }
        }
    }

    private sealed class FunctionStep(Func<XdmItem, IEnumerable<T>> function) : Step<T>
    {
        public override IEnumerable<T> Apply(XdmItem item) => function(item);
    }
}
