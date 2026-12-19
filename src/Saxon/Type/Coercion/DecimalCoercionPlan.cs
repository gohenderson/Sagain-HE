// Ported from net/sf/saxon/type/coercion/DecimalCoercionPlan.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Value;

namespace Sagain.Type.Coercion;

/// <summary>
/// The coercion plan for <c>xs:decimal</c>: doubles and floats are converted (an XPath 4.0 rule).
/// </summary>
internal sealed class DecimalCoercionPlan : AtomicCoercionPlan
{
    /// <summary>The shared instance.</summary>
    public static new DecimalCoercionPlan Instance { get; } = new();

    private DecimalCoercionPlan()
    {
    }

    /// <inheritdoc/>
    protected override AtomicValue Promote(AtomicValue atom, IItemType requiredType, CoercionRequest request)
    {
        try
        {
            return atom switch
            {
                DoubleValue d => new BigDecimalValue(d.ToBigDecimal()),
                FloatValue f => new BigDecimalValue(f.ToBigDecimal()),
                _ => atom,
            };
        }
        catch (ValidationException)
        {
            throw CoercionError(atom, requiredType, request, null);
        }
    }
}
