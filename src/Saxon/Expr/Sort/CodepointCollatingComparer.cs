// Ported from net/sf/saxon/expr/sort/CodepointCollatingComparer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>Compares strings by Unicode code point.</summary>
internal sealed class CodepointCollatingComparer : IAtomicComparer
{
    private static readonly CodepointCollator CodepointCollator = CodepointCollator.Instance;

    /// <summary>The one instance.</summary>
    public static CodepointCollatingComparer Instance { get; } = new();

    private CodepointCollatingComparer()
    {
    }

    /// <inheritdoc/>
    public IStringCollator? Collator => CodepointCollator;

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
        var @as = (StringValue)a;
        var bs = (StringValue)b;
        return CodepointCollator.CompareStrings(@as.UnicodeStringValue, bs.UnicodeStringValue);
    }

    /// <inheritdoc/>
    public bool ComparesEqual(AtomicValue? a, AtomicValue? b) => a!.Equals(b);

    /// <inheritdoc/>
    public string Save() => "CCC";
}
