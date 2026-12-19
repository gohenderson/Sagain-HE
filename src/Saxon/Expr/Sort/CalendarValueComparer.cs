// Ported from net/sf/saxon/expr/sort/CalendarValueComparer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Expr.Sort;

/// <summary>Compares dates and times, which can need the implicit timezone from the dynamic context.</summary>
internal sealed class CalendarValueComparer : IAtomicComparer
{
    private readonly IXPathContext? _context;

    /// <summary>Creates the comparer.</summary>
    /// <param name="context">The dynamic context, if available.</param>
    public CalendarValueComparer(IXPathContext? context)
    {
        _context = context;
    }

    /// <inheritdoc/>
    public IStringCollator? Collator => null;

    /// <inheritdoc/>
    public IAtomicComparer ProvideContext(IXPathContext context) => new CalendarValueComparer(context);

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
        return ((CalendarValue)a).CompareTo((CalendarValue)b, _context!.ImplicitTimezone);
    }

    /// <inheritdoc/>
    public bool ComparesEqual(AtomicValue? a, AtomicValue? b) => CompareAtomicValues(a, b) == 0;

    /// <inheritdoc/>
    public string Save() => "CalVC";
}
