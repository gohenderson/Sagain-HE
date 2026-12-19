// Ported from net/sf/saxon/type/coercion/CoercionRules.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Type.Coercion;

/// <summary>Applies the coercion rules of an XPath version to a value (for dynamic function calls).</summary>
/// <remarks>Not ported: Saxon's <c>Parcel</c> (XPath 4.0), which is never coerced item by item.</remarks>
internal sealed class CoercionRules
{
    private readonly int _version;

    /// <summary>Creates the rules.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="version">The XPath version (31 or 40).</param>
    public CoercionRules(Configuration config, int version)
    {
        Config = config;
        _version = version;
    }

    /// <summary>The configuration.</summary>
    public Configuration Config { get; }

    /// <summary>The rules for an XPath version.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="version">The XPath version.</param>
    public static CoercionRules ForVersion(Configuration config, int version) => new(config, version);

    /// <summary>Coerces a value to a required type.</summary>
    /// <param name="value">The value.</param>
    /// <param name="requiredType">The required type.</param>
    /// <param name="knownType">What is known of the value's type.</param>
    /// <param name="config">The configuration.</param>
    /// <param name="roleSupplier">Describes the value's role, for messages.</param>
    /// <param name="locator">Where the coercion happens.</param>
    /// <returns>The coerced value (lazily checked).</returns>
    /// <exception cref="Trans.XPathException">The value can't be coerced.</exception>
    public ISequence Coerce(ISequence value, SequenceType requiredType, SequenceType knownType, Configuration config,
                            Func<RoleDiagnostic> roleSupplier, ILocation? locator)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        if (requiredType is null)
        {
            throw new ArgumentNullException(nameof(requiredType));
        }
        var plan = requiredType.PrimaryType.GetCoercionPlan(_version);
        if (plan is null)
        {
            return value;
        }
        var request = new CoercionRequest(knownType, config, roleSupplier, locator);
        if (value is IItem it && !ReferenceEquals(requiredType, SequenceType.EmptySequence))
        {
            var result = plan.CoerceItem(it, requiredType.PrimaryType, request);
            if (result is IItem || requiredType.Cardinality == StaticProperty.AllowsZeroOrMore)
            {
                return result;
            }
            var checker = new CardinalityCheckingIterator(
                result.Iterate(), requiredType.Cardinality, request.RoleSupplier, request.Locator);
            return SequenceTool.ToLazySequence(checker);
        }
        return SequenceTool.ToLazySequence(plan.CoerceSequence(value.Iterate(), requiredType, request));
    }
}
