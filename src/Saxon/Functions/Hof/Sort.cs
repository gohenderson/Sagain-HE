// Ported from net/sf/saxon/functions/hof/Sort.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Sort;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Functions.Hof;

/// <summary>The function <c>fn:sort()</c>, with one, two or three arguments.</summary>
internal class Sort : SystemFunction
{
    /// <summary>Sorts the sequence by the key function's values (atomized items by default) under the collation.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="arguments">The sequence, the collation (or empty for the default) and the key function.</param>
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
        var collationName = RetainedStaticContext.DefaultCollationName;
        if (arguments.Length > 1 && arguments[1].Head() is StringValue collationNameItem)
        {
            collationName = collationNameItem.StringValue;
        }
        var collation = context.Configuration.GetCollation(collationName);
        var version = RetainedStaticContext.PackageData.HostLanguageVersion;
        var comparer = AtomicSortComparer.MakeSortComparer(collation, StandardNames.XsAnyAtomicType, version, context);
        ICallable? key = null;
        if (arguments.Length > 2)
        {
            key = (IFunctionItem?)arguments[2].Head();
        }
        key ??= SortBy.DataFn;
        return SortBy.Sort(arguments[0].Iterate(), SortBy.ListOfOne(key), SortBy.ListOfOne(comparer), context);
    }
}
