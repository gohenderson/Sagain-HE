// Ported from net/sf/saxon/expr/sort/SimpleCollation.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Saxon.Lib;
using Saxon.Str;
using Saxon.Trans;

namespace Saxon.Expr.Sort;

/// <summary>
/// A collation made from a .NET <see cref="IComparer{T}"/> of strings, as registered with
/// <c>Processor.DeclareCollation</c>. (Java <c>SimpleCollation</c>.)
/// </summary>
/// <remarks>The Java casts the comparator to <c>java.text.Collator</c> to get a collation key,
/// which throws <c>ClassCastException</c> for any other comparator (SAXON-BUGS.md). A comparer
/// can't produce keys, so the port throws an <see cref="XPathException"/> saying so, unless the
/// comparer is itself an <see cref="IStringCollator"/>.</remarks>
internal sealed class SimpleCollation : IStringCollator
{
    /// <summary>A collation from a comparer.</summary>
    /// <param name="uri">The collation URI.</param>
    /// <param name="comparator">The comparer.</param>
    public SimpleCollation(string uri, IComparer<string> comparator)
    {
        CollationUri = uri ?? throw new ArgumentNullException(nameof(uri));
        Comparator = comparator ?? throw new ArgumentNullException(nameof(comparator));
    }

    /// <inheritdoc/>
    public string CollationUri { get; }

    /// <summary>The comparer.</summary>
    public IComparer<string> Comparator { get; set; }

    /// <inheritdoc/>
    public int CompareStrings(UnicodeString o1, UnicodeString o2) =>
        Comparator.Compare(o1.ToString(), o2.ToString());

    /// <inheritdoc/>
    public bool ComparesEqual(UnicodeString s1, UnicodeString s2) =>
        Comparator.Compare(s1.ToString(), s2.ToString()) == 0;

    /// <inheritdoc/>
    public bool IsEqualToEmpty(UnicodeString s1) => ComparesEqual(s1, EmptyUnicodeString.Instance);

    /// <summary>
    /// Whether the collation can produce collation keys, which only a comparer that is itself an
    /// <see cref="IStringCollator"/> can (Java <c>JavaPlatform.canReturnCollationKeys</c>, which asks
    /// whether the comparator is a <c>java.text.Collator</c>).
    /// </summary>
    public bool CanReturnCollationKeys => Comparator is IStringCollator;

    /// <inheritdoc/>
    public IAtomicMatchKey GetCollationKey(UnicodeString s)
    {
        if (Comparator is IStringCollator collator)
        {
            return collator.GetCollationKey(s);
        }
        throw new XPathException("The collation " + CollationUri +
                                 " is a comparer only, so it cannot produce collation keys");
    }

    /// <summary>The comparer as a substring matcher, if it is one; otherwise null.</summary>
    public ISubstringMatcher? SubstringMatcher => Comparator as ISubstringMatcher;
}
