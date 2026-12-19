// Ported from net/sf/saxon/expr/sort/ObjectToBeSorted.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>Something to be sorted, with its sort key values and original position.</summary>
/// <param name="numberOfSortKeys">How many sort keys there are.</param>
internal class ObjectToBeSorted(int numberOfSortKeys)
{
    /// <summary>What is sorted (in the Java an item; here also a FLWOR tuple, which isn't an item in the port).</summary>
    public object? Value { get; set; }

    /// <summary>The sort key values, one for each sort key; null for an empty key.</summary>
#pragma warning disable CA1819 // The Java's own array.
    public AtomicValue?[] SortKeyValues { get; } = new AtomicValue?[numberOfSortKeys];
#pragma warning restore CA1819

    /// <summary>The position in the input, from 1, which keeps the sort stable.</summary>
    public int OriginalPosition { get; set; }
}
