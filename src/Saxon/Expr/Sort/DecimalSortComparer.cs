// Ported from net/sf/saxon/expr/sort/DecimalSortComparer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Lib;
using Saxon.Value;

namespace Saxon.Expr.Sort;

/// <summary>Compares integers and decimals for sorting.</summary>
/// <remarks>Export isn't ported, so the Java's <c>save()</c> is left out.</remarks>
public sealed class DecimalSortComparer : IAtomicComparer
{
    /// <summary>The one instance. (Java <c>getDecimalSortComparerInstance()</c>.)</summary>
    public static DecimalSortComparer Instance { get; } = new();

    private DecimalSortComparer()
    {
    }

    /// <summary>Null: no collation is used.</summary>
    public IStringCollator? Collator => null;

    /// <inheritdoc/>
    public IAtomicComparer ProvideContext(IXPathContext context) => this;

    /// <summary>Compares two numbers, an empty value first.</summary>
    /// <param name="a">The first value, or null.</param>
    /// <param name="b">The second value, or null.</param>
    public int CompareAtomicValues(AtomicValue? a, AtomicValue? b)
    {
        if (a is null)
        {
            return b is null ? 0 : -1;
        }
        if (b is null)
        {
            return +1;
        }
        return ((NumericValue)a).CompareTo((NumericValue)b);
    }

    /// <summary>Whether two values are equal.</summary>
    /// <param name="a">The first value.</param>
    /// <param name="b">The second value.</param>
    public bool ComparesEqual(AtomicValue? a, AtomicValue? b) => a!.Equals(b);
}
