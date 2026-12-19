// Ported from net/sf/saxon/type/UnionType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Value;

namespace Sagain.Type;

/// <summary>
/// A union type: one of the built-in union types (<c>xs:numeric</c>, <see cref="NumericType"/>,
/// and <c>xs:error</c>, <see cref="ErrorType"/>), or a <see cref="LocalUnionType"/>.
/// </summary>
/// <remarks>The Java's <c>ChoiceType</c> super-interface isn't ported: <see cref="Alternatives"/> is here instead.</remarks>
internal interface IUnionType : IItemType, ICastingTarget
{
    /// <summary>The type's name; for an unnamed type, an invented name in the anonymous namespace.</summary>
    StructuredQName TypeName { get; }

    /// <summary>Whether a member type is a list type.</summary>
    bool ContainsListType { get; }

    /// <summary>
    /// The plain types in the transitive membership: atomic types, and unions defined directly in
    /// terms of other plain types.
    /// </summary>
    IReadOnlyList<IPlainType> PlainMemberTypes { get; }

    /// <summary>The member types.</summary>
    IEnumerable<IItemType> Alternatives { get; }

    /// <summary>The type of the result of casting to this type, as precisely as possible.</summary>
    SequenceType ResultTypeOfCast { get; }

    /// <summary>The typed value of a string, assuming it's valid for the type.</summary>
    /// <param name="value">The string.</param>
    /// <param name="resolver">Resolves namespace prefixes in the string; null rejects namespace-sensitive content.</param>
    /// <param name="rules">The conversion rules.</param>
    /// <exception cref="ValidationException">The string isn't in the type's lexical space.</exception>
    IAtomicSequence GetTypedValue(UnicodeString value, INamespaceResolver? resolver, ConversionRules rules);

    /// <summary>
    /// Checks a value, an instance of a member type, against facets defined on the union itself.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="rules">The conversion rules.</param>
    /// <returns>Null if the value is valid, otherwise the failure.</returns>
    ValidationFailure? CheckAgainstFacets(AtomicValue value, ConversionRules rules);

    /// <summary>A description of the type, for messages.</summary>
    string Description { get; }
}
