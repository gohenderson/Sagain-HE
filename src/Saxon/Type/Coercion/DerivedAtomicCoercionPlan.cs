// Ported from net/sf/saxon/type/coercion/DerivedAtomicCoercionPlan.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Value;

namespace Sagain.Type.Coercion;

/// <summary>
/// The coercion plan for a derived atomic type in XPath 4.0: a value of the primitive type that's
/// valid for the derived type is relabelled.
/// </summary>
internal sealed class DerivedAtomicCoercionPlan : AtomicCoercionPlan
{
    /// <summary>The shared instance.</summary>
    public static new DerivedAtomicCoercionPlan Instance { get; } = new();

    private DerivedAtomicCoercionPlan()
    {
    }

    /// <inheritdoc/>
    protected override AtomicValue Promote(AtomicValue atom, IItemType requiredType, CoercionRequest request)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }
        var req = (IAtomicType)requiredType;
        var prim = (IAtomicType)req.PrimitiveItemType;
        if (ReferenceEquals(prim, BuiltInAtomicType.Integer))
        {
            prim = BuiltInAtomicType.Decimal;
        }
        else if (ReferenceEquals(prim, BuiltInAtomicType.DayTimeDuration) ||
                 ReferenceEquals(prim, BuiltInAtomicType.YearMonthDuration))
        {
            prim = BuiltInAtomicType.Duration;
        }
        var rules = request.Config.ConversionRules;
        if (prim.Matches(atom) && !req.Matches(atom) && req.Validate(atom, null, rules) is null)
        {
            return atom.WithMetadata(req);
        }
        return atom;
    }
}
