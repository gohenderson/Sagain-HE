// Ported from net/sf/saxon/s9api/streams/Step.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Linq;

namespace Sagain.Api.Streams;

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
        return Of(item => Apply(item).Where(predicate));
    }

    /// <summary>The items this step gives followed by those another gives.</summary>
    /// <param name="other">The other step.</param>
    public Step<T> Cat(Step<T> other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        return Of(item => Apply(item).Concat(other.Apply(item)));
    }

    /// <summary>The first item this step gives, if any.</summary>
    public Step<T> First() => Of(item => Apply(item).Take(1));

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
    public Step<T> At(long index) => Of(item => Apply(item).Skip((int)Math.Min(index, int.MaxValue)).Take(1));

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
        return Step<TU>.Of(item => Apply(item).SelectMany(next.Apply));
    }

    private sealed class FunctionStep(Func<XdmItem, IEnumerable<T>> function) : Step<T>
    {
        public override IEnumerable<T> Apply(XdmItem item) => function(item);
    }
}
