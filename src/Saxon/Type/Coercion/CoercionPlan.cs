// Ported from net/sf/saxon/type/coercion/CoercionPlan.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Type.Coercion;

/// <summary>
/// A plan for coercing values to a required item type, applying the coercion rules (such as
/// atomization, conversion of untyped values and numeric promotion).
/// </summary>
/// <remarks>Parcels (an XPath 4.0 feature) aren't ported, so the Java's branch for them is left out.</remarks>
internal abstract class CoercionPlan
{
    /// <summary>Coerces a sequence lazily to the required type.</summary>
    /// <param name="value">The supplied sequence.</param>
    /// <param name="requiredType">The required type.</param>
    /// <param name="request">The details of the request.</param>
    /// <exception cref="XPathException">The value can't be coerced.</exception>
    public ISequenceIterator CoerceSequence(ISequenceIterator value, SequenceType requiredType, CoercionRequest request)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        if (requiredType is null)
        {
            throw new ArgumentNullException(nameof(requiredType));
        }
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }
        try
        {
            var cardinality = requiredType.Cardinality;
            var singleton = false;
            if (value is ILastPositionFinder { SupportsGetLength: true } finder)
            {
                var length = finder.GetLength();
                if (length == 0)
                {
                    if (Cardinality.AllowsZero(cardinality))
                    {
                        return value;
                    }
                    // force an error
                    return new CardinalityCheckingIterator(value, cardinality, request.RoleSupplier, request.Locator);
                }
                if (length == 1)
                {
                    singleton = true;
                }
            }
            // If the required type is empty-sequence(), check that the sequence is actually empty
            if (cardinality == StaticProperty.AllowsZero)
            {
                return new CardinalityCheckingIterator(value, StaticProperty.AllowsZero, request.RoleSupplier, request.Locator);
            }
            // Convert the items in the sequence (lazily)
            ISequenceIterator uncheckedResult;
            if (singleton)
            {
                var input = value.Next()!;
                uncheckedResult = CoerceItem(input, requiredType.PrimaryType, request).Iterate();
            }
            else
            {
                var primary = requiredType.PrimaryType;
                uncheckedResult = new MappingIterator(value, item => CoerceItem(item, primary, request).Iterate());
            }
            // If necessary, check the cardinality of the result (lazily)
            return cardinality != StaticProperty.AllowsZeroOrMore
                ? new CardinalityCheckingIterator(uncheckedResult, cardinality, request.RoleSupplier, request.Locator)
                : uncheckedResult;
        }
        catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithErrorCode("XPTY0004").MaybeWithLocation(request.Locator)))
        {
            throw;
        }
    }

    /// <summary>Coerces one item to the required item type.</summary>
    /// <param name="item">The supplied item.</param>
    /// <param name="requiredType">The required item type.</param>
    /// <param name="request">The details of the request.</param>
    /// <returns>The coerced value: atomization can turn one item into several.</returns>
    /// <exception cref="XPathException">The item can't be coerced.</exception>
    public abstract IGroundedValue CoerceItem(IItem item, IItemType requiredType, CoercionRequest request);

    /// <summary>Checks that an item matches the required type.</summary>
    /// <param name="item">The item.</param>
    /// <param name="requiredType">The required item type.</param>
    /// <param name="request">The details of the request.</param>
    /// <exception cref="XPathException">It doesn't.</exception>
    protected static void Check(IItem item, IItemType requiredType, CoercionRequest request)
    {
        if (requiredType is null)
        {
            throw new ArgumentNullException(nameof(requiredType));
        }
        if (!requiredType.Matches(item))
        {
            throw CoercionError(item, requiredType, request, null);
        }
    }

    /// <summary>Makes the error for a value that can't be coerced.</summary>
    /// <param name="value">The value.</param>
    /// <param name="requiredType">The required item type.</param>
    /// <param name="request">The details of the request.</param>
    /// <param name="explanation">More detail, if any.</param>
    protected static XPathException CoercionError(ISequence value, IItemType requiredType, CoercionRequest request,
                                                  string? explanation)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }
        var role = request.RoleSupplier();
        var representation = value is IItem item ? Err.Depict(item) : value?.ToString();
        var message = "Failed to convert the " + role.Message + ": " +
                      "Cannot convert " + representation + " to " + requiredType;
        if (explanation is not null)
        {
            message = message + ". " + explanation;
        }
        return new XPathException(message)
            .WithErrorCode(role.ErrorCode)
            .WithLocation(request.Locator);
    }
}
