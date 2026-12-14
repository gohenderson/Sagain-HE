// Ported from net/sf/saxon/s9api/streams/Step.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api;

/// <summary>
/// A step: a function from an item to a sequence of items, which can be composed with others
/// and filtered.
/// </summary>
/// <typeparam name="TInput">The kind of item the step starts from.</typeparam>
/// <typeparam name="TResult">The kind of item the step gives.</typeparam>
/// <remarks>
/// The Java's <c>s9api.streams.Step</c>, shaped as in SaxonCS's published API: a step over
/// <see cref="IEnumerable{T}"/> with an input type, filtered by <see cref="Predicate{T}"/>. The
/// Java's own shape is <see cref="Streams.Step{T}"/>. <see cref="Steps"/> makes the usual ones.
/// </remarks>
public class Step<TInput, TResult>
{
    /// <summary>A step that applies a function.</summary>
    /// <param name="steppingFunction">The function from an item to the items it gives.</param>
    public Step(Func<TInput, IEnumerable<TResult>> steppingFunction)
    {
        Func = steppingFunction ?? throw new ArgumentNullException(nameof(steppingFunction));
    }

    /// <summary>The function the step applies.</summary>
    public Func<TInput, IEnumerable<TResult>> Func { get; }

    /// <summary>The items the step gives from an item.</summary>
    /// <param name="item">The item.</param>
    public IEnumerable<TResult> Invoke(TInput item) => Func(item);

    /// <summary>A step that gives only the items of this step that satisfy a condition.</summary>
    /// <param name="predicate">The condition.</param>
    public Step<TInput, TResult> Where(Predicate<TResult> predicate)
    {
        if (predicate is null)
        {
            throw new ArgumentNullException(nameof(predicate));
        }
        return new Step<TInput, TResult>(item => Filter(Func(item), predicate));
    }

    private static IEnumerable<TResult> Filter(IEnumerable<TResult> items, Predicate<TResult> predicate)
    {
        foreach (var r in items)
        {
            if (predicate(r))
            {
                yield return r;
            }
        }
    }

    /// <summary>A step that gives the items of this step followed by those of another.</summary>
    /// <param name="other">The other step.</param>
    public Step<TInput, TResult> Cat(Step<TInput, TResult> other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        return new Step<TInput, TResult>(item => Concatenate(Func(item), other.Func(item)));
    }

    private static IEnumerable<TResult> Concatenate(IEnumerable<TResult> first, IEnumerable<TResult> second)
    {
        foreach (var r in first)
        {
            yield return r;
        }
        foreach (var r in second)
        {
            yield return r;
        }
    }

    /// <summary>A step that gives the item of this step at a position, counted from 0, if there is one.</summary>
    /// <param name="index">The position.</param>
    public Step<TInput, TResult> At(int index) => new(item => ItemAt(Func(item), index));

    // The item at a position, as a sequence of none or one (none for a negative position), read lazily.
    private static IEnumerable<TResult> ItemAt(IEnumerable<TResult> items, int index)
    {
        if (index < 0)
        {
            yield break;
        }
        foreach (var r in items)
        {
            if (index-- == 0)
            {
                yield return r;
                yield break;
            }
        }
    }

    /// <summary>A step that applies another step to each item this one gives.</summary>
    /// <param name="next">The next step.</param>
    public Step<TInput, TResult> Then(Step<TResult, TResult> next) => Then<TResult>(next);

    /// <summary>A step that applies another step, of any result type, to each item this one gives.</summary>
    /// <param name="next">The next step.</param>
    /// <typeparam name="TNext">The kind of item the next step gives.</typeparam>
    public Step<TInput, TNext> Then<TNext>(Step<TResult, TNext> next)
    {
        if (next is null)
        {
            throw new ArgumentNullException(nameof(next));
        }
        return new Step<TInput, TNext>(item => FlatMap(Func(item), next));
    }

    private static IEnumerable<TNext> FlatMap<TNext>(IEnumerable<TResult> items, Step<TResult, TNext> next)
    {
        foreach (var r in items)
        {
            foreach (var n in next.Func(r))
            {
                yield return n;
            }
        }
    }
}
