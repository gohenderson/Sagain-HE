// Ported from net/sf/saxon/type/coercion/AtomicCoercionPlan.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Ma.Zeno;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Type.Coercion;

/// <summary>
/// The coercion plan for an atomic required type: atomize, convert untyped values, promote, then
/// check. Subclasses supply the promotions for particular types.
/// </summary>
internal class AtomicCoercionPlan : CoercionPlan
{
    /// <summary>The shared instance.</summary>
    public static AtomicCoercionPlan Instance { get; } = new();

    /// <summary>Creates a plan (for subclasses: use <see cref="Instance"/> otherwise).</summary>
    protected AtomicCoercionPlan()
    {
    }

    /// <inheritdoc/>
    public override IGroundedValue CoerceItem(IItem item, IItemType requiredType, CoercionRequest request)
    {
        if (item is null)
        {
            throw new ArgumentNullException(nameof(item));
        }
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }
        if (item.Genre == Genre.Atomic)
        {
            return CoerceAtomicValue((AtomicValue)item, requiredType, request);
        }
        IAtomicSequence seq;
        try
        {
            seq = item.Atomize();
        }
        catch (XPathException e)
        {
            var role = request.RoleSupplier();
            var vf = new ValidationFailure("Failed to atomize the " + role.Message + ": " + e.Message);
            if (e.ErrorCodeQName is null)
            {
                vf.SetErrorCode("XPTY0004");
            }
            else
            {
                vf.ErrorCodeQName = e.ErrorCodeQName;
            }
            throw vf.MakeException().AsTypeError();
        }
        if (seq is AtomicValue atomic)
        {
            return CoerceAtomicValue(atomic, requiredType, request);
        }
        var result = new ZenoSequence();
        foreach (var atom in seq)
        {
            result = result.Append(CoerceAtomicValue(atom, requiredType, request));
        }
        return result;
    }

    /// <summary>Coerces one atomic value.</summary>
    /// <param name="atom">The value.</param>
    /// <param name="requiredType">The required item type.</param>
    /// <param name="request">The details of the request.</param>
    /// <exception cref="XPathException">The value can't be coerced.</exception>
    protected virtual AtomicValue CoerceAtomicValue(AtomicValue atom, IItemType requiredType, CoercionRequest request)
    {
        if (atom is null)
        {
            throw new ArgumentNullException(nameof(atom));
        }
        if (atom.IsUntypedAtomic)
        {
            atom = ConvertUntyped(atom, requiredType, request);
        }
        atom = Promote(atom, requiredType, request);
        Check(atom, requiredType, request);
        return atom;
    }

    /// <summary>Converts an untyped atomic value to the required type.</summary>
    /// <param name="atom">The untyped value.</param>
    /// <param name="requiredType">The required item type.</param>
    /// <param name="request">The details of the request.</param>
    /// <exception cref="XPathException">The value can't be converted.</exception>
    protected virtual AtomicValue ConvertUntyped(AtomicValue atom, IItemType requiredType, CoercionRequest request)
    {
        if (requiredType is null)
        {
            throw new ArgumentNullException(nameof(requiredType));
        }
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }
        if (requiredType.UType.Subsumes(UType.UntypedAtomic))
        {
            return atom;
        }
        return Converter.Convert(atom, (IAtomicType)requiredType, request.Config.ConversionRules);
    }

    /// <summary>Applies type promotion (by default, none).</summary>
    /// <param name="atom">The value.</param>
    /// <param name="requiredType">The required item type.</param>
    /// <param name="request">The details of the request.</param>
    /// <exception cref="XPathException">The value can't be promoted.</exception>
    protected virtual AtomicValue Promote(AtomicValue atom, IItemType requiredType, CoercionRequest request) => atom;
}
