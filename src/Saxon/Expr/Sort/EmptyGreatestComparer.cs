// Ported from net/sf/saxon/expr/sort/EmptyGreatestComparer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>
/// A comparer that puts the empty sequence (and NaN) after every other value, where the base
/// comparer puts it first: <c>order by ... empty greatest</c>.
/// </summary>
/// <param name="baseComparer">The base comparer.</param>
internal sealed class EmptyGreatestComparer(IAtomicComparer baseComparer) : IAtomicComparer
{
    /// <summary>The base comparer.</summary>
    public IAtomicComparer BaseComparer { get; } = baseComparer ?? throw new ArgumentNullException(nameof(baseComparer));

    /// <inheritdoc/>
    public IStringCollator? Collator => BaseComparer.Collator;

    /// <inheritdoc/>
    public IAtomicComparer ProvideContext(IXPathContext context)
    {
        var newBase = BaseComparer.ProvideContext(context);
        return ReferenceEquals(newBase, BaseComparer) ? this : new EmptyGreatestComparer(newBase);
    }

    /// <inheritdoc/>
    public int CompareAtomicValues(AtomicValue? a, AtomicValue? b)
    {
        if (a is null)
        {
            return b is null ? 0 : +1;
        }
        if (b is null)
        {
            return -1;
        }
        if (a.IsNaN)
        {
            return b.IsNaN ? 0 : +1;
        }
        if (b.IsNaN)
        {
            return -1;
        }
        return BaseComparer.CompareAtomicValues(a, b);
    }

    /// <inheritdoc/>
    public bool ComparesEqual(AtomicValue? a, AtomicValue? b) => (a is null && b is null) || BaseComparer.ComparesEqual(a, b);

    /// <inheritdoc/>
    public string Save() => "EG|" + BaseComparer.Save();
}
