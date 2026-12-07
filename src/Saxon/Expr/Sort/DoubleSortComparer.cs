// Ported from net/sf/saxon/expr/sort/DoubleSortComparer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Lib;
using Saxon.Value;

namespace Saxon.Expr.Sort;

/// <summary>Compares numbers for sorting, with NaN equal to NaN and before every other number.</summary>
/// <remarks>Export isn't ported, so the Java's <c>save()</c> is left out.</remarks>
public sealed class DoubleSortComparer : IAtomicComparer
{
    /// <summary>The one instance.</summary>
    public static DoubleSortComparer Instance { get; } = new();

    private DoubleSortComparer()
    {
    }

    /// <summary>Null: no collation is used.</summary>
    public IStringCollator? Collator => null;

    /// <inheritdoc/>
    public IAtomicComparer ProvideContext(IXPathContext context) => this;

    /// <summary>Compares two numbers: an empty value first, then NaN, then the rest.</summary>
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
        var an = (NumericValue)a;
        var bn = (NumericValue)b;
        if (an.IsNaN)
        {
            return bn.IsNaN ? 0 : -1;
        }
        if (bn.IsNaN)
        {
            return +1;
        }
        return an.CompareTo(bn);
    }

    /// <summary>Whether two values compare equal.</summary>
    /// <param name="a">The first value.</param>
    /// <param name="b">The second value.</param>
    public bool ComparesEqual(AtomicValue? a, AtomicValue? b) => CompareAtomicValues(a, b) == 0;
}
