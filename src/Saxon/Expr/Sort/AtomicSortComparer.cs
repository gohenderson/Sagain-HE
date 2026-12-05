// Ported from net/sf/saxon/expr/sort/AtomicSortComparer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;
using Saxon.Value;

namespace Saxon.Expr.Sort;

/// <summary>
/// Compares atomic values for sorting. Only the match key for NaN is ported so far, which the
/// double and float values need.
/// </summary>
/// <remarks>
/// Not yet ported: the comparer itself. With only a static member ported, Java's class is a
/// static class here for now.
/// </remarks>
public static class AtomicSortComparer
{
    /// <summary>The match key for NaN, which is equal only to itself.</summary>
    public static IAtomicMatchKey CollationKeyNaN { get; } = new MatchKeyForNaN();

    private sealed class MatchKeyForNaN : IAtomicMatchKey
    {
        // A value equal to itself and nothing else: the QName saxon:NaN in a namespace of its own.
        public AtomicValue AsAtomic() =>
            new QNameValue("saxon", NamespaceUri.Of("http://saxon.sf.net/collation-key"), "NaN");
    }
}
