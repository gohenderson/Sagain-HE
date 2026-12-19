// Ported from net/sf/saxon/expr/sort/SimpleCollation.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.JavaText;
using Sagain.Lib;
using Sagain.Str;
using Sagain.Trans;

namespace Sagain.Expr.Sort;

/// <summary>
/// A collation made from a .NET <see cref="IComparer{T}"/> of strings: one registered with
/// <c>Processor.DeclareCollation</c>, or the port's <see cref="RuleBasedCollator"/>, which stands
/// for Java's <c>java.text.RuleBasedCollator</c>. (Java <c>SimpleCollation</c>.)
/// </summary>
/// <remarks>The Java casts the comparator to <c>java.text.Collator</c> to get a collation key,
/// which throws <c>ClassCastException</c> for any other comparator (SAXON-BUGS.md). A comparer
/// can't produce keys, so the port throws an <see cref="XPathException"/> saying so, unless the
/// comparer is a <see cref="RuleBasedCollator"/> or is itself an <see cref="IStringCollator"/>.</remarks>
internal class SimpleCollation : IStringCollator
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
    /// Whether the collation can produce collation keys, which only a <see cref="RuleBasedCollator"/>
    /// or a comparer that is itself an <see cref="IStringCollator"/> can (Java
    /// <c>JavaPlatform.canReturnCollationKeys</c>, which asks whether the comparator is a
    /// <c>java.text.Collator</c>).
    /// </summary>
    public bool CanReturnCollationKeys => Comparator is RuleBasedCollator or IStringCollator;

    /// <inheritdoc/>
    public virtual IAtomicMatchKey GetCollationKey(UnicodeString s)
    {
        if (Comparator is RuleBasedCollator ruleBased)
        {
            return new CollationMatchKey(ruleBased.GetCollationKey(s.ToString()));
        }
        if (Comparator is IStringCollator collator)
        {
            return collator.GetCollationKey(s);
        }
        throw new XPathException("The collation " + CollationUri +
                                 " is a comparer only, so it cannot produce collation keys");
    }

    /// <summary>
    /// A substring matcher for the collation: the comparer if it is one, or one that walks a
    /// <see cref="RuleBasedCollator"/>'s collation elements; otherwise null.
    /// </summary>
    public ISubstringMatcher? SubstringMatcher => Comparator switch
    {
        ISubstringMatcher matcher => matcher,
        RuleBasedCollator ruleBased => new RuleBasedSubstringMatcher(CollationUri, ruleBased),
        _ => null,
    };
}
