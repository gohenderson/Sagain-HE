// Ported from net/sf/saxon/ma/arrays/ArraySort.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Sort;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Ma.Arrays;

/// <summary>The function <c>array:sort()</c>, with one, two or three arguments.</summary>
/// <remarks>
/// The Java sorts the array's parcels (XPath 4.0's wrapped sequences, which aren't ported) and
/// unwraps them; the port sorts the members themselves, calling the key function on each
/// member as the Java does after unwrapping its parcel.
/// </remarks>
internal class ArraySort : ArrayFunctionSet.ArrayGeneratingFunction
{
    /// <summary>The array, with its members sorted by the key function's values (atomized members by default) under the collation.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="arguments">The array, the collation (or empty for the default) and the key function.</param>
    /// <exception cref="Trans.XPathException">Keys can't be compared (XPTY0004), or the key function fails.</exception>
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
        var array = (ArrayItem)arguments[0].Head()!;
        var collationName = RetainedStaticContext.DefaultCollationName;
        if (arguments.Length > 1 && arguments[1].Head() is StringValue collationNameItem)
        {
            collationName = collationNameItem.StringValue;
        }
        var collation = context.Configuration.GetCollation(collationName);
        var version = RetainedStaticContext.PackageData.HostLanguageVersion;
        var comparer = AtomicSortComparer.MakeSortComparer(collation, StandardNames.XsAnyAtomicType, version, context);
        Func<IGroundedValue, IGroundedValue> key;
        if (arguments.Length > 2)
        {
            var suppliedKeyFn = (IFunctionItem)arguments[2].Head()!;
            key = member => suppliedKeyFn.Call(context, [member]).Materialize();
        }
        else
        {
            key = member => Atomizer.Atomize(member).Materialize();
        }
        var sorted = SortBy.Sort(array.Members(), SortBy.ListOfOne(key), SortBy.ListOfOne(comparer));
        var members = new List<IGroundedValue>(ExpectedSize());
        members.AddRange(sorted);
        return MakeArray(members);
    }

    /// <summary>
    /// Compares two sort keys, value by value: a shorter key that matches the start of a longer
    /// one comes first.
    /// </summary>
    /// <param name="a">The first key.</param>
    /// <param name="b">The second key.</param>
    /// <param name="comparer">How the atomic values compare.</param>
    public static int CompareSortKeys(IGroundedValue a, IGroundedValue b, IAtomicComparer comparer)
    {
        if (a is null)
        {
            throw new ArgumentNullException(nameof(a));
        }
        if (b is null)
        {
            throw new ArgumentNullException(nameof(b));
        }
        if (comparer is null)
        {
            throw new ArgumentNullException(nameof(comparer));
        }
        var iteratora = a.Iterate();
        var iteratorb = b.Iterate();
        while (true)
        {
            var a0 = (AtomicValue?)iteratora.Next();
            var b0 = (AtomicValue?)iteratorb.Next();
            if (a0 is null)
            {
                return b0 is null ? 0 : -1;
            }
            if (b0 is null)
            {
                return +1;
            }
            var first = comparer.CompareAtomicValues(a0, b0);
            if (first != 0)
            {
                return first;
            }
        }
    }
}
