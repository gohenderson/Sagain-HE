// Ported from net/sf/saxon/functions/SortBy.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>
/// XPath 4.0's <c>fn:sort-by()</c>, and the stable sort that <c>fn:sort()</c> and
/// <c>array:sort()</c> share.
/// </summary>
/// <remarks>
/// <para>
/// Saxon-HE doesn't register <c>sort-by</c> for XPath 3.1; its <c>call</c> is here for
/// XPath 4.0, without the record type of its signature (<c>sortKeyRecord</c>), which waits for
/// XPath 4.0's records.
/// </para>
/// <para>
/// The Java sorts with <c>List.sort</c>, a stable merge sort (TimSort); the port uses a stable
/// sort of its own, so items whose keys are equal keep their order, as in the Java. (.NET's
/// <c>List.Sort</c> isn't stable, and wraps the comparer's exceptions.) For fewer than 32 items
/// it makes the same comparisons as TimSort, in the same order, so a sort of values that can't
/// be compared fails with the same message; longer inputs give the same order whenever the
/// comparisons are consistent.
/// </para>
/// </remarks>
internal class SortBy : SystemFunction
{
    /// <summary>An item with its sort keys. (Java <c>SortBy.ItemToBeSorted</c>.)</summary>
    /// <typeparam name="T">What is sorted.</typeparam>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:Nested types should not be visible", Justification = "Keeps the Java's structure: SortBy.ItemToBeSorted.")]
    public sealed class ItemToBeSorted<T>
    {
        /// <summary>A member of the sequence to sort, with its keys.</summary>
        /// <param name="value">The member.</param>
        /// <param name="sortKeys">Its sort keys, one for each key function.</param>
        public ItemToBeSorted(T value, IGroundedValue[] sortKeys)
        {
            Value = value;
            SortKeys = sortKeys;
        }

        /// <summary>The member.</summary>
        public T Value { get; }

        /// <summary>Its sort keys, one for each key function.</summary>
        [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "The Java's public field.")]
        public IGroundedValue[] SortKeys { get; }
    }

    /// <summary>The type of a key function: <c>function(item()) as xs:anyAtomicType*</c>.</summary>
    public static IFunctionItemType KeyFunctionType { get; } =
        new SpecificFunctionType([SequenceType.SingleItem], SequenceType.AtomicSequence);

    /// <summary>The default key function: the atomized value. (Java <c>DATA_FN</c>.)</summary>
    public static ICallable DataFn { get; } = new DelegateCallable((_, args) => Atomizer.Atomize(args[0]));

    /// <summary>Sorts by the keys and orders that the second argument's records give.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="arguments">The sequence, and the sort key records.</param>
    /// <exception cref="XPathException">A collation is unknown (FOCH0002), keys can't be compared (XPTY0004), or a key function fails.</exception>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var details = arguments[1].Materialize();
        if (details.Length == 0)
        {
            var collation = context.Configuration.GetCollation(RetainedStaticContext.DefaultCollationName);
            var comparer = AtomicSortComparer.MakeSortComparer(collation, StandardNames.XsAnyAtomicType, 40, context);
            return Sort(arguments[0].Iterate(), ListOfOne(DataFn), ListOfOne(comparer), context);
        }
        var sortKeys = new List<ICallable>();
        var comparers = new List<IAtomicComparer>();
        var iter = details.Iterate();
        for (IItem? f; (f = iter.Next()) is not null;)
        {
            var record = (MapItem)f;
            var k = (IFunctionItem?)record.Get(new StringValue("key"))?.Head();
            sortKeys.Add(k is null ? DataFn : k);
            var c = (StringValue?)record.Get(new StringValue("collation"))?.Head();
            var collation = c is null ? RetainedStaticContext.DefaultCollationName : c.StringValue;
            var o = (StringValue?)record.Get(new StringValue("order"))?.Head();
            var descending = o is not null && o.StringValue == "descending";
            var collator = context.Configuration.GetCollation(collation)
                ?? throw new XPathException("Unknown collation " + collation, "FOCH0002");
            var comparer = AtomicSortComparer.MakeSortComparer(collator, StandardNames.XsAnyAtomicType, 40, context);
            if (descending)
            {
                comparer = new DescendingComparer(comparer);
            }
            comparers.Add(comparer);
        }
        return Sort(arguments[0].Iterate(), sortKeys, comparers, context);
    }

    /// <summary>
    /// Sorts a sequence, stably: by the first key function's values under the first comparer,
    /// then by the second's, and so on.
    /// </summary>
    /// <param name="iterator">The items to sort.</param>
    /// <param name="keyFunctions">The key functions, each called with one item.</param>
    /// <param name="comparers">How each key's atomic values compare.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">Keys can't be compared (XPTY0004), or a key function fails.</exception>
    public static IGroundedValue Sort(ISequenceIterator iterator, IList<ICallable> keyFunctions,
                                      IList<IAtomicComparer> comparers, IXPathContext context)
    {
        if (iterator is null)
        {
            throw new ArgumentNullException(nameof(iterator));
        }
        if (keyFunctions is null)
        {
            throw new ArgumentNullException(nameof(keyFunctions));
        }
        var items = new List<IItem>();
        for (IItem? item; (item = iterator.Next()) is not null;)
        {
            items.Add(item);
        }
        var keys = new List<Func<IItem, IGroundedValue>>(keyFunctions.Count);
        foreach (var fn in keyFunctions)
        {
            keys.Add(item => fn.Call(context, [item]).Materialize());
        }
        return new SequenceExtent<IItem>(Sort(items, keys, comparers));
    }

    /// <summary>
    /// Sorts members of any kind, stably, by the values of key functions. (The Java's
    /// <c>sort</c> works on items only; the port's <c>array:sort</c> sorts an array's members
    /// with this, where the Java wraps them in parcels.)
    /// </summary>
    /// <typeparam name="T">What is sorted.</typeparam>
    /// <param name="input">The members to sort.</param>
    /// <param name="keyFunctions">The key functions, each called with one member.</param>
    /// <param name="comparers">How each key's atomic values compare.</param>
    /// <exception cref="XPathException">Keys can't be compared (XPTY0004), or a key function fails.</exception>
    public static List<T> Sort<T>(IEnumerable<T> input, IList<Func<T, IGroundedValue>> keyFunctions, IList<IAtomicComparer> comparers)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        if (keyFunctions is null)
        {
            throw new ArgumentNullException(nameof(keyFunctions));
        }
        if (comparers is null)
        {
            throw new ArgumentNullException(nameof(comparers));
        }
        var inputList = new List<ItemToBeSorted<T>>();
        foreach (var item in input)
        {
            var sortKeys = new IGroundedValue[keyFunctions.Count];
            var k = 0;
            foreach (var fn in keyFunctions)
            {
                sortKeys[k++] = fn(item);
            }
            inputList.Add(new ItemToBeSorted<T>(item, sortKeys));
        }
        ItemToBeSorted<T>[] sorted;
        try
        {
            sorted = StableSort(inputList.ToArray(), (a, b) =>
            {
                for (var k = 0; k < comparers.Count; k++)
                {
                    var result = Ma.Arrays.ArraySort.CompareSortKeys(a.SortKeys[k], b.SortKeys[k], comparers[k]);
                    if (result != 0)
                    {
                        return result;
                    }
                }
                return 0;
            });
        }
        catch (InvalidCastException e)
        {
            throw new XPathException("Non-comparable types found while sorting: " + e.Message, "XPTY0004")
                .AsTypeError();
        }
        var outputList = new List<T>(sorted.Length);
        foreach (var member in sorted)
        {
            outputList.Add(member.Value);
        }
        return outputList;
    }

    // A stable sort. Java's List.sort is TimSort, whose order of comparisons decides which
    // error a sort of values that can't be compared reports. For fewer than 32 items TimSort
    // finds the run at the start (reversing it if it descends) and inserts the rest by binary
    // search; this does the same, so it makes the same comparisons in the same order. Longer
    // inputs use a stable merge sort, which gives the same order whenever the comparisons are
    // consistent. Exceptions from the comparison pass through.
    internal static TItem[] StableSort<TItem>(TItem[] items, Comparison<TItem> compare)
    {
        var n = items.Length;
        if (n < 2)
        {
            return items;
        }
        if (n < 32)
        {
            var runLength = CountRunAndMakeAscending(items, n, compare);
            BinaryInsertionSort(items, n, runLength, compare);
            return items;
        }
        var buffer = new TItem[n];
        MergeSort(items, buffer, 0, n, compare);
        return items;
    }

    // The length of the run at the start: items in order, or strictly descending (which are reversed).
    private static int CountRunAndMakeAscending<TItem>(TItem[] items, int n, Comparison<TItem> compare)
    {
        var runHi = 1;
        if (compare(items[runHi++], items[0]) < 0)
        {
            while (runHi < n && compare(items[runHi], items[runHi - 1]) < 0)
            {
                runHi++;
            }
            Array.Reverse(items, 0, runHi);
        }
        else
        {
            while (runHi < n && compare(items[runHi], items[runHi - 1]) >= 0)
            {
                runHi++;
            }
        }
        return runHi;
    }

    // Inserts each item from start on into the sorted items before it, after any equal ones.
    private static void BinaryInsertionSort<TItem>(TItem[] items, int n, int start, Comparison<TItem> compare)
    {
        for (; start < n; start++)
        {
            var pivot = items[start];
            var left = 0;
            var right = start;
            while (left < right)
            {
                var mid = (left + right) >>> 1;
                if (compare(pivot, items[mid]) < 0)
                {
                    right = mid;
                }
                else
                {
                    left = mid + 1;
                }
            }
            Array.Copy(items, left, items, left + 1, start - left);
            items[left] = pivot;
        }
    }

    // A stable top-down merge sort.
    private static void MergeSort<TItem>(TItem[] items, TItem[] buffer, int from, int to, Comparison<TItem> compare)
    {
        if (to - from < 2)
        {
            return;
        }
        var mid = (from + to) >>> 1;
        MergeSort(items, buffer, from, mid, compare);
        MergeSort(items, buffer, mid, to, compare);
        if (compare(items[mid - 1], items[mid]) <= 0)
        {
            return; // already in order
        }
        Array.Copy(items, from, buffer, from, to - from);
        int i = from, j = mid, k = from;
        while (i < mid && j < to)
        {
            // take from the left run when equal, so the sort is stable
            items[k++] = compare(buffer[j], buffer[i]) < 0 ? buffer[j++] : buffer[i++];
        }
        while (i < mid)
        {
            items[k++] = buffer[i++];
        }
        while (j < to)
        {
            items[k++] = buffer[j++];
        }
    }

    /// <summary>A list of one element.</summary>
    /// <typeparam name="T">The element's type.</typeparam>
    /// <param name="element">The element.</param>
    public static List<T> ListOfOne<T>(T element) => [element];

    private sealed class DelegateCallable : ICallable
    {
        private readonly Func<IXPathContext, ISequence[], ISequence> _fn;

        public DelegateCallable(Func<IXPathContext, ISequence[], ISequence> fn) => _fn = fn;

        public ISequence Call(IXPathContext context, ISequence[] arguments) => _fn(context, arguments);
    }
}
