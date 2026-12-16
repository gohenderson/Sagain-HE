// Ported from net/sf/saxon/type/FunctionItemType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Value;

namespace Sagain.Type;

/// <summary>The type of a function item: <c>function(*)</c>, a specific function type, or a map or array type.</summary>
/// <remarks>
/// Not ported: <c>getAnnotationAssertions</c> (XPath has no annotations) and
/// <c>makeFunctionSequenceCoercer</c> (Saxon-HE's XPath coerces function items through
/// <see cref="Coercion.FunctionItemCoercionPlan"/>; the coercer is for SEF files).
/// </remarks>
internal interface IFunctionItemType : IItemType
{
    /// <summary>The argument types, or null for <c>function(*)</c>.</summary>
    SequenceType[]? ArgumentTypes { get; }

    /// <summary>The result type.</summary>
    SequenceType ResultType { get; }

    /// <summary>How this type relates to another function type.</summary>
    /// <param name="other">The other type.</param>
    Affinity Relationship(IFunctionItemType other);

    /// <summary>Whether this is a map type.</summary>
    bool IsMapType { get; }

    /// <summary>Whether this is an array type.</summary>
    bool IsArrayType { get; }
}
