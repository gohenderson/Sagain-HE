// Ported from net/sf/saxon/type/coercion/Base64BinaryCoercionPlan.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Value;

namespace Sagain.Type.Coercion;

/// <summary>The coercion plan for <c>xs:base64Binary</c> in XPath 4.0: <c>xs:hexBinary</c> values are promoted.</summary>
internal sealed class Base64BinaryCoercionPlan : AtomicCoercionPlan
{
    /// <summary>The shared instance.</summary>
    public static new Base64BinaryCoercionPlan Instance { get; } = new();

    private Base64BinaryCoercionPlan()
    {
    }

    /// <inheritdoc/>
    protected override AtomicValue Promote(AtomicValue atom, IItemType requiredType, CoercionRequest request) =>
        atom is HexBinaryValue h ? new Base64BinaryValue(h.Bytes.ToArray()) : atom;
}
