// Ported from net/sf/saxon/s9api/streams/Step.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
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
        return new Step<TInput, TResult>(item => System.Linq.Enumerable.Where(Func(item), r => predicate(r)));
    }

    /// <summary>A step that gives the items of this step followed by those of another.</summary>
    /// <param name="other">The other step.</param>
    public Step<TInput, TResult> Cat(Step<TInput, TResult> other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        return new Step<TInput, TResult>(item => System.Linq.Enumerable.Concat(Func(item), other.Func(item)));
    }

    /// <summary>A step that gives the item of this step at a position, counted from 0, if there is one.</summary>
    /// <param name="index">The position.</param>
    public Step<TInput, TResult> At(int index) =>
        new(item => System.Linq.Enumerable.Take(System.Linq.Enumerable.Skip(Func(item), index), index < 0 ? 0 : 1));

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
        return new Step<TInput, TNext>(item => System.Linq.Enumerable.SelectMany(Func(item), next.Func));
    }
}
