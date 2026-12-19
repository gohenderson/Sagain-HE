// Ported from net/sf/saxon/type/coercion/CoercionRequest.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr.Parser;
using Sagain.Value;

namespace Sagain.Type.Coercion;

/// <summary>The details of a request to coerce a value to a required type.</summary>
/// <remarks>The Java has public fields; the port has read-only properties.</remarks>
internal sealed class CoercionRequest
{
    /// <summary>Creates the request.</summary>
    /// <param name="knownType">What's known statically about the supplied value.</param>
    /// <param name="config">The configuration.</param>
    /// <param name="roleSupplier">Describes the value's role, for error messages.</param>
    /// <param name="locator">Where the coercion is, for error messages.</param>
    public CoercionRequest(SequenceType knownType, Configuration config, Func<RoleDiagnostic> roleSupplier,
                           ILocation? locator)
    {
        KnownType = knownType;
        Config = config;
        RoleSupplier = roleSupplier;
        Locator = locator;
    }

    /// <summary>What's known statically about the supplied value.</summary>
    public SequenceType KnownType { get; }

    /// <summary>The configuration.</summary>
    public Configuration Config { get; }

    /// <summary>Describes the value's role, for error messages.</summary>
    public Func<RoleDiagnostic> RoleSupplier { get; }

    /// <summary>Where the coercion is, for error messages.</summary>
    public ILocation? Locator { get; }
}
