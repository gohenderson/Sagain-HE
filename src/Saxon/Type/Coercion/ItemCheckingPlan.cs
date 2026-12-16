// Ported from net/sf/saxon/type/coercion/ItemCheckingPlan.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Type.Coercion;

/// <summary>A coercion plan that only checks that each item matches the required type.</summary>
/// <remarks>JNodes (an XPath 4.0 feature) aren't ported, so the Java's branch for them is left out.</remarks>
internal sealed class ItemCheckingPlan : CoercionPlan
{
    /// <summary>The shared instance.</summary>
    public static ItemCheckingPlan Instance { get; } = new();

    private ItemCheckingPlan()
    {
    }

    /// <inheritdoc/>
    public override IGroundedValue CoerceItem(IItem item, IItemType requiredType, CoercionRequest request)
    {
        Check(item, requiredType, request);
        return item;
    }
}
