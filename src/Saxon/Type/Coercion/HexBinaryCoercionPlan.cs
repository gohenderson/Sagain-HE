// Ported from net/sf/saxon/type/coercion/HexBinaryCoercionPlan.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Value;

namespace Sagain.Type.Coercion;

/// <summary>The coercion plan for <c>xs:hexBinary</c> in XPath 4.0: <c>xs:base64Binary</c> values are promoted.</summary>
internal sealed class HexBinaryCoercionPlan : AtomicCoercionPlan
{
    /// <summary>The shared instance.</summary>
    public static new HexBinaryCoercionPlan Instance { get; } = new();

    private HexBinaryCoercionPlan()
    {
    }

    /// <inheritdoc/>
    protected override AtomicValue Promote(AtomicValue atom, IItemType requiredType, CoercionRequest request) =>
        atom is Base64BinaryValue b ? new HexBinaryValue(b.Bytes.ToArray()) : atom;
}
