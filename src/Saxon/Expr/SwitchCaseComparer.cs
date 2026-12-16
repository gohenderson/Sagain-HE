// Ported from net/sf/saxon/expr/SwitchCaseComparer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// The comparer for the cases of an XQuery <c>switch</c> expression: like
/// <see cref="GenericAtomicComparer"/>, except that two NaN values are equal.
/// </summary>
internal class SwitchCaseComparer : GenericAtomicComparer
{
    /// <summary>Creates the comparer.</summary>
    /// <param name="collator">The collation for strings.</param>
    /// <param name="specVersion">The XPath version, such as 31.</param>
    /// <param name="context">The dynamic context, used for the implicit timezone.</param>
    protected internal SwitchCaseComparer(IStringCollator? collator, int specVersion, IXPathContext? context)
        : base(collator, specVersion, context)
    {
    }

    /// <inheritdoc/>
    public override IAtomicComparer ProvideContext(IXPathContext context) =>
        new SwitchCaseComparer(StringCollator, SpecVersion, context);

    /// <inheritdoc/>
    /// <remarks>As for <c>fn:deep-equal()</c>, NaN equals NaN.</remarks>
    public override bool ComparesEqual(AtomicValue? a, AtomicValue? b)
    {
        if (a is StringValue && b is StringValue)
        {
            return StringCollator.ComparesEqual(a.UnicodeStringValue, b.UnicodeStringValue);
        }
        if (a is CalendarValue ca && b is CalendarValue cb)
        {
            return ca.CompareTo(cb, Context!.ImplicitTimezone) == 0;
        }
        if (a!.IsNaN && b!.IsNaN)
        {
            return true;
        }
        var implicitTimezone = Context!.ImplicitTimezone;
        var ac = a.GetXPathMatchKey(StringCollator, implicitTimezone, SpecVersion);
        var bc = b!.GetXPathMatchKey(StringCollator, implicitTimezone, SpecVersion);
        return ac!.Equals(bc);
    }

    /// <inheritdoc/>
    /// <remarks>SEF loading doesn't recognize this code; it doesn't need to, as this comparer is only
    /// used in XQuery.</remarks>
    public override string Save() => "EQUIV|" + base.Save();
}
