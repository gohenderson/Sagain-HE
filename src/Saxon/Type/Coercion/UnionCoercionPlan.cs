// Ported from net/sf/saxon/type/coercion/UnionCoercionPlan.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Functions.Hof;
using Saxon.Ma.Zeno;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Value;

namespace Saxon.Type.Coercion;

/// <summary>The coercion plan for a union type: try each alternative (in 3.1, only for an untyped atomic value).</summary>
/// <remarks>
/// Union types aren't ported yet; the plan works on the <see cref="ChoiceItemType"/> that stands
/// in for <c>xs:numeric</c> (<see cref="NumericType.Instance"/>), whose alternatives are the
/// union's member types in the same order.
/// </remarks>
public class UnionCoercionPlan : AtomicCoercionPlan
{
    private readonly int _version;

    /// <summary>The plan for XPath 3.1.</summary>
    public static readonly UnionCoercionPlan Instance31 = new(31);

    /// <summary>The plan for XPath 4.0.</summary>
    public static readonly UnionCoercionPlan Instance40 = new(40);

    /// <summary>Creates the plan.</summary>
    /// <param name="version">The XPath version.</param>
    protected UnionCoercionPlan(int version) => _version = version;

    /// <summary>The plan for an XPath version.</summary>
    /// <param name="version">The version, such as 31.</param>
    public static UnionCoercionPlan GetInstance(int version) => version >= 40 ? Instance40 : Instance31;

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
        var reqType = (ChoiceItemType)requiredType;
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
            // Generally we can return the item as is if it matches the required type. But
            // function coercion is needed even if the supplied item matches the required type
            foreach (var it in reqType.Alternatives)
            {
                if (it.Matches(item))
                {
                    if (it is SpecificFunctionType sft)
                    {
                        var is40 = _version >= 40;
                        return new CoercedFunction((IFunctionItem)item, sft, is40, is40);
                    }
                    return item;
                }
            }
            throw new InvalidOperationException("Item matches the choice type but doesn't match any of the alternatives");
        }
        if (_version >= 40 || BuiltInAtomicType.UntypedAtomic.Matches(item))
        {
            XPathException? firstError = null;
            foreach (var it in reqType.Alternatives)
            {
                var plan = it.GetCoercionPlan(_version)!;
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
        var role = request.RoleSupplier();
        var vf = new ValidationFailure(
            "The " + role.Message + " does not match any alternative of the union type " + reqType.Description, "XPTY0004");
        throw vf.MakeException().AsTypeError();
    }
}
