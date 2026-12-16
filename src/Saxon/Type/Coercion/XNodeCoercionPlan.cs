// Ported from net/sf/saxon/type/coercion/XNodeCoercionPlan.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Type.Coercion;

/// <summary>The coercion plan for a node type: the item must already be a matching node.</summary>
/// <remarks>
/// JNodes and parcels (XPath 4.0 features) aren't ported, so the Java's branches for them are
/// left out.
/// </remarks>
internal sealed class XNodeCoercionPlan : CoercionPlan
{
    /// <summary>The shared instance.</summary>
    public static XNodeCoercionPlan Instance { get; } = new();

    private XNodeCoercionPlan()
    {
    }

    /// <inheritdoc/>
    public override IGroundedValue CoerceItem(IItem item, IItemType requiredType, CoercionRequest request)
    {
        if (requiredType is null)
        {
            throw new ArgumentNullException(nameof(requiredType));
        }
        if (requiredType.Matches(item))
        {
            return item;
        }
        throw CoercionError(item, requiredType, request, null);
    }
}
