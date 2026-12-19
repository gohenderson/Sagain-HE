// Ported from net/sf/saxon/type/coercion/ChoiceCoercionPlan.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Type.Coercion;

/// <summary>
/// The coercion plan for a choice type: an item that matches is kept, otherwise each alternative's
/// plan is tried in turn, and the first one's error is reported if none succeeds.
/// </summary>
/// <remarks>
/// Not ported: the Java's function coercion (<c>CoercedFunction</c>) of a function item that
/// matches a function-type alternative. Only XPath 4.0's choice types can have one, and XPath
/// 4.0 needs Saxon-PE (ARCHITECTURE.md).
/// </remarks>
internal sealed class ChoiceCoercionPlan : AtomicCoercionPlan
{
    private readonly int _version;

    /// <summary>The plan for XPath 3.1.</summary>
    public static ChoiceCoercionPlan Instance31 { get; } = new(31);

    /// <summary>The plan for XPath 4.0.</summary>
    public static ChoiceCoercionPlan Instance40 { get; } = new(40);

    private ChoiceCoercionPlan(int version)
    {
        _version = version;
    }

    /// <inheritdoc/>
    public override IGroundedValue CoerceItem(IItem item, IItemType requiredType, CoercionRequest request)
    {
        var reqType = (ChoiceItemType)requiredType;
        if (requiredType.Matches(item))
        {
            return item;
        }
        XPathException? firstError = null;
        foreach (var it in reqType.Alternatives)
        {
            var plan = it.GetCoercionPlan(_version) ?? IdentityCoercionPlan.Instance;
            try
            {
                return plan.CoerceItem(item, it, request);
            }
            catch (XPathException error)
            {
                firstError ??= error;
            }
        }
        throw firstError!;
    }
}
