// Ported from net/sf/saxon/type/coercion/EnumUnionCoercionPlan.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Ma.Zeno;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Type.Coercion;

/// <summary>The coercion of a value to an enumeration type: a string (or untyped atomic value or URI) that is one of its values.</summary>
/// <remarks>The Java's base class, <c>UnionCoercionPlan</c>, comes with union types; only <c>coerceItem</c> is overridden here.</remarks>
internal sealed class EnumUnionCoercionPlan : AtomicCoercionPlan
{
    private EnumUnionCoercionPlan()
    {
    }

    /// <summary>The one instance.</summary>
    public static new EnumUnionCoercionPlan Instance { get; } = new();

    /// <inheritdoc/>
    public override IGroundedValue CoerceItem(IItem item, IItemType requiredType, CoercionRequest request)
    {
        if (item is null)
        {
            throw new ArgumentNullException(nameof(item));
        }
        if (requiredType is null)
        {
            throw new ArgumentNullException(nameof(requiredType));
        }
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }
        var reqType = (EnumerationUnionType)requiredType;
        if (item is not AtomicValue)
        {
            var result = new ZenoSequence();
            foreach (var atom in item.Atomize())
            {
                result = result.AppendSequence(CoerceItem(atom, requiredType, request));
            }
            return result;
        }
        if (requiredType.Matches(item))
        {
            return item;
        }
        if (item is StringValue)
        {
            // Convert xs:untypedAtomic and xs:anyURI to xs:string
            var s = new StringValue(item.UnicodeStringValue);
            if (requiredType.Matches(s))
            {
                return s;
            }
        }
        var role = request.RoleSupplier();
        var vf = new ValidationFailure("Cannot convert the " + role.Message + " to " + reqType.Description, "XPTY0004");
        throw vf.MakeException().AsTypeError();
    }
}
