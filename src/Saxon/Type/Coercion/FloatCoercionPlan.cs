// Ported from net/sf/saxon/type/coercion/FloatCoercionPlan.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Value;

namespace Sagain.Type.Coercion;

/// <summary>
/// The coercion plan for <c>xs:float</c>: decimals are promoted, and in XPath 4.0 doubles are too.
/// </summary>
internal sealed class FloatCoercionPlan : AtomicCoercionPlan
{
    private static readonly FloatCoercionPlan Instance31 = new(31);
    private static readonly FloatCoercionPlan Instance40 = new(40);

    private readonly int _version;

    private FloatCoercionPlan(int version)
    {
        _version = version;
    }

    /// <summary>The plan for a language version.</summary>
    /// <param name="version">The XPath version, such as 31 or 40.</param>
    public static FloatCoercionPlan GetInstance(int version) => version >= 40 ? Instance40 : Instance31;

    /// <inheritdoc/>
    protected override AtomicValue Promote(AtomicValue atom, IItemType requiredType, CoercionRequest request) => atom switch
    {
        DecimalValue d => new FloatValue(d.ToFloat()),
        DoubleValue d when _version >= 40 => new FloatValue(d.ToFloat()),
        _ => atom,
    };
}
