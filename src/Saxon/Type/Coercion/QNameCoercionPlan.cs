// Ported from net/sf/saxon/type/coercion/QNameCoercionPlan.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Value;

namespace Sagain.Type.Coercion;

/// <summary>
/// The coercion plan for <c>xs:QName</c> and <c>xs:NOTATION</c>: untyped values can't be
/// converted implicitly (XPTY0117).
/// </summary>
internal sealed class QNameCoercionPlan : AtomicCoercionPlan
{
    /// <summary>The shared instance.</summary>
    public static new QNameCoercionPlan Instance { get; } = new();

    private QNameCoercionPlan()
    {
    }

    /// <inheritdoc/>
    protected override AtomicValue ConvertUntyped(AtomicValue atom, IItemType requiredType, CoercionRequest request)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }
        var role = request.RoleSupplier();
        var vf = new ValidationFailure(
            "Failed to convert the " + role.Message + ": " +
            "Implicit conversion of untypedAtomic value to " + requiredType + " is not allowed");
        vf.SetErrorCode("XPTY0117");
        throw vf.MakeException();
    }
}
