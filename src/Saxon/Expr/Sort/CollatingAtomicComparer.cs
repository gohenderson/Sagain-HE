// Ported from net/sf/saxon/expr/sort/CollatingAtomicComparer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>Compares strings using a collation.</summary>
internal sealed class CollatingAtomicComparer : IAtomicComparer, IEquatable<CollatingAtomicComparer>
{
    private readonly IStringCollator _collator;

    /// <summary>Creates the comparer.</summary>
    /// <param name="collator">The collation, or null for code points.</param>
    public CollatingAtomicComparer(IStringCollator? collator)
    {
        _collator = collator ?? CodepointCollator.Instance;
    }

    /// <inheritdoc/>
    public IStringCollator? Collator => _collator;

    /// <inheritdoc/>
    public IAtomicComparer ProvideContext(IXPathContext context) => this;

    /// <inheritdoc/>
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
        return _collator.CompareStrings(a.UnicodeStringValue, b.UnicodeStringValue);
    }

    /// <inheritdoc/>
    public bool ComparesEqual(AtomicValue? a, AtomicValue? b) => CompareAtomicValues(a, b) == 0;

    /// <inheritdoc/>
    public bool Equals(CollatingAtomicComparer? other) => other is not null && _collator.Equals(other._collator);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as CollatingAtomicComparer);

    /// <inheritdoc/>
    public override int GetHashCode() => _collator.GetHashCode();

    /// <inheritdoc/>
    public string Save() => "CAC|" + _collator.CollationUri;
}
