// Ported from net/sf/saxon/expr/sort/EqualityComparer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>Compares values that can be compared only for equality, such as QNames in XPath 3.1.</summary>
/// <remarks>The Java throws <c>ClassCastException</c> for ordering; the port throws <see cref="InvalidCastException"/>.</remarks>
internal sealed class EqualityComparer : IAtomicComparer
{
    /// <summary>The one instance.</summary>
    public static EqualityComparer Instance { get; } = new();

    private EqualityComparer()
    {
    }

    /// <inheritdoc/>
    public IStringCollator? Collator => null;

    /// <inheritdoc/>
    public IAtomicComparer ProvideContext(IXPathContext context) => this;

    /// <inheritdoc/>
    public int CompareAtomicValues(AtomicValue? a, AtomicValue? b) =>
        throw new InvalidCastException("Values are not comparable");

    /// <inheritdoc/>
    public bool ComparesEqual(AtomicValue? a, AtomicValue? b) => a!.Equals(b);

    /// <inheritdoc/>
    public string Save() => "EQC";
}
