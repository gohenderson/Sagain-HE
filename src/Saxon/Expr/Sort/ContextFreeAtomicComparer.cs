// Ported from net/sf/saxon/expr/sort/ContextFreeAtomicComparer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>Compares values whose comparison needs no context, such as numbers and booleans.</summary>
internal sealed class ContextFreeAtomicComparer : IAtomicComparer
{
    /// <summary>The one instance.</summary>
    public static ContextFreeAtomicComparer Instance { get; } = new();

    private ContextFreeAtomicComparer()
    {
    }

    /// <inheritdoc/>
    public IStringCollator? Collator => null;

    /// <inheritdoc/>
    public IAtomicComparer ProvideContext(IXPathContext context) => this;

    /// <inheritdoc/>
    public int CompareAtomicValues(AtomicValue? a, AtomicValue? b) => ((IXPathComparable)a!).CompareTo((IXPathComparable)b!);

    /// <inheritdoc/>
    public bool ComparesEqual(AtomicValue? a, AtomicValue? b) => a!.Equals(b);

    /// <inheritdoc/>
    public string Save() => "CAVC";
}
