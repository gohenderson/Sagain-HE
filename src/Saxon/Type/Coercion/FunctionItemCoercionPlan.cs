// Ported from net/sf/saxon/type/coercion/FunctionItemCoercionPlan.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Functions.Hof;
using Sagain.Om;

namespace Sagain.Type.Coercion;

/// <summary>Coerces a function item to a specific function type, by wrapping it in a <see cref="CoercedFunction"/>.</summary>
/// <remarks>
/// Not ported: the check of annotations (XPath has none) and unwrapping a JNode's content
/// (JNodes are XPath 4.0).
/// </remarks>
internal sealed class FunctionItemCoercionPlan : CoercionPlan
{
    private static readonly FunctionItemCoercionPlan Instance31 = new(31);
    private static readonly FunctionItemCoercionPlan Instance40 = new(40);
    private readonly int _version;

    private FunctionItemCoercionPlan(int version)
    {
        _version = version;
    }

    /// <summary>The plan for an XPath version.</summary>
    /// <param name="version">The version (31 or 40).</param>
    public static FunctionItemCoercionPlan GetInstance(int version) => version >= 40 ? Instance40 : Instance31;

    /// <inheritdoc/>
    public override IGroundedValue CoerceItem(IItem item, IItemType requiredType, CoercionRequest request)
    {
        var is40 = _version >= 40;
        if (item is IFunctionItem f)
        {
            return new CoercedFunction(f, (SpecificFunctionType)requiredType, is40, is40);
        }
        throw CoercionError(item, requiredType, request, null);
    }
}
