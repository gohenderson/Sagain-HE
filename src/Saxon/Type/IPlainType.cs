// Ported from net/sf/saxon/type/PlainType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Type;

/// <summary>A plain type: an atomic type, or a union of atomic types that isn't namespace-sensitive.</summary>
internal interface IPlainType : IItemType, IHyperType
{
    /// <summary>The name of the type.</summary>
    StructuredQName TypeName { get; }

    /// <summary>The atomic types this type is a union of (just itself for an atomic type).</summary>
    /// <exception cref="MissingComponentException">A member type isn't in the schema.</exception>
    IReadOnlyList<IPlainType> PlainMemberTypes { get; }

    /// <summary>The primitive atomic type this type is derived from.</summary>
    new IAtomicType PrimitiveItemType { get; }
}
