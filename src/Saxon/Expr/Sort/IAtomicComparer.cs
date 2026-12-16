// Ported from net/sf/saxon/expr/sort/AtomicComparer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>
/// Compares atomic values, for sorting, grouping or value comparisons (Java
/// <c>AtomicComparer</c>).
/// </summary>
internal interface IAtomicComparer
{
    /// <summary>The comparer as a short code, as exported expression trees write it.</summary>
    string Save();

    /// <summary>The collator used for strings, or null if the comparer doesn't use one.</summary>
    IStringCollator? Collator { get; }

    /// <summary>A comparer that uses the given dynamic context (such as for the implicit timezone).</summary>
    /// <param name="context">The dynamic context.</param>
    IAtomicComparer ProvideContext(IXPathContext context);

    /// <summary>Compares two values: negative, zero or positive.</summary>
    /// <param name="a">The first value.</param>
    /// <param name="b">The second value.</param>
    /// <exception cref="NoDynamicContextException">The comparison needs a dynamic context that isn't available.</exception>
    int CompareAtomicValues(AtomicValue? a, AtomicValue? b);

    /// <summary>Whether two values are equal.</summary>
    /// <param name="a">The first value.</param>
    /// <param name="b">The second value.</param>
    /// <exception cref="NoDynamicContextException">The comparison needs a dynamic context that isn't available.</exception>
    bool ComparesEqual(AtomicValue? a, AtomicValue? b);
}
