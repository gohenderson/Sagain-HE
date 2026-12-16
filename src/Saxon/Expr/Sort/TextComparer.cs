// Ported from net/sf/saxon/expr/sort/TextComparer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Str;
using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>
/// A comparer for xsl:sort with data-type="text": each value is compared as its string value,
/// by the base comparer.
/// </summary>
/// <param name="baseComparer">The comparer for the string values.</param>
internal sealed class TextComparer(IAtomicComparer baseComparer) : IAtomicComparer
{
    /// <summary>The comparer for the string values.</summary>
    public IAtomicComparer BaseComparer { get; } = baseComparer ?? throw new ArgumentNullException(nameof(baseComparer));

    /// <inheritdoc/>
    public IStringCollator? Collator => BaseComparer.Collator;

    /// <inheritdoc/>
    public IAtomicComparer ProvideContext(IXPathContext context)
    {
        var newBase = BaseComparer.ProvideContext(context);
        return ReferenceEquals(newBase, BaseComparer) ? this : new TextComparer(newBase);
    }

    /// <inheritdoc/>
    public int CompareAtomicValues(AtomicValue? a, AtomicValue? b) =>
        BaseComparer.CompareAtomicValues(ToStringValue(a), ToStringValue(b));

    private static StringValue ToStringValue(AtomicValue? a) =>
        new(a is null ? EmptyUnicodeString.Instance : a.UnicodeStringValue);

    /// <inheritdoc/>
    public bool ComparesEqual(AtomicValue? a, AtomicValue? b) => CompareAtomicValues(a, b) == 0;

    /// <inheritdoc/>
    public string Save() => "TEXT|" + BaseComparer.Save();
}
