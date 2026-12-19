// Ported from net/sf/saxon/expr/sort/DescendingComparer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>A comparer that reverses another's order.</summary>
internal class DescendingComparer : IAtomicComparer
{
    /// <summary>Creates the comparer.</summary>
    /// <param name="base">The comparer to reverse.</param>
    public DescendingComparer(IAtomicComparer @base)
    {
        BaseComparer = @base ?? throw new ArgumentNullException(nameof(@base));
    }

    /// <summary>The comparer it reverses.</summary>
    public IAtomicComparer BaseComparer { get; }

    /// <inheritdoc/>
    public IStringCollator? Collator => BaseComparer.Collator;

    /// <inheritdoc/>
    public IAtomicComparer ProvideContext(IXPathContext context)
    {
        var newBase = BaseComparer.ProvideContext(context);
        return ReferenceEquals(newBase, BaseComparer) ? this : new DescendingComparer(newBase);
    }

    /// <inheritdoc/>
    public int CompareAtomicValues(AtomicValue? a, AtomicValue? b) => 0 - BaseComparer.CompareAtomicValues(a, b);

    /// <inheritdoc/>
    public bool ComparesEqual(AtomicValue? a, AtomicValue? b) => BaseComparer.ComparesEqual(a, b);

    /// <inheritdoc/>
    public string Save() => "DESC|" + BaseComparer.Save();
}
