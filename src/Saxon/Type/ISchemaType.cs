// Ported from net/sf/saxon/type/SchemaType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Type;

/// <summary>A schema type: a simple type or a complex type.</summary>
/// <remarks>
/// Not ported: <c>analyzeContentExpression</c> (schema validation: Saxon-EE). Only validation
/// against a schema type calls it, and it works through <c>checkPermittedContents</c>, which is
/// Saxon-EE's too.
/// </remarks>
internal interface ISchemaType : ISchemaComponent
{
    /// <summary>The local name of the type, or null if it's anonymous.</summary>
    string? Name { get; }

    /// <summary>The target namespace of the type, or null if it's anonymous.</summary>
    NamespaceUri? TargetNamespace { get; }

    /// <summary>The fingerprint of the type's name (for built-in types, a <see cref="StandardNames"/> constant).</summary>
    int Fingerprint { get; }

    /// <summary>The type's name as a lexical QName, for display.</summary>
    string DisplayName { get; }

    /// <summary>The type's name (Java <c>getStructuredQName()</c>), or null if it's anonymous.</summary>
    StructuredQName? StructuredQName { get; }

    /// <summary>The type's name as an EQName, <c>Q{uri}local</c>.</summary>
    string EQName { get; }

    /// <summary>Whether this is a complex type.</summary>
    bool IsComplexType { get; }

    /// <summary>Whether this is a simple type.</summary>
    bool IsSimpleType { get; }

    /// <summary>Whether this is an atomic type.</summary>
    bool IsAtomicType { get; }

    /// <summary>Whether this is an anonymous type.</summary>
    bool IsAnonymousType { get; }

    /// <summary>The derivations blocked by the type's <c>block</c> attribute, as <see cref="Derivation"/> flags.</summary>
    int Block { get; }

    /// <summary>The base type, or null for xs:anyType.</summary>
    ISchemaType? BaseType { get; }

    /// <summary>How the type was derived from its base type, a <see cref="Derivation"/> value.</summary>
    int DerivationMethod { get; }

    /// <summary>The derivations the type's <c>final</c> attribute prohibits, as <see cref="Derivation"/> flags.</summary>
    int FinalProhibitions { get; }

    /// <summary>Whether types may be derived from this one by a <see cref="Derivation"/> method.</summary>
    bool AllowsDerivation(int derivation);

    /// <summary>Whether two types are the same type.</summary>
    bool IsSameType(ISchemaType other);

    /// <summary>A description of the type for diagnostics.</summary>
    string Description { get; }

    /// <summary>Checks the type is validly derived from <paramref name="baseType"/>, given the blocked derivations.</summary>
    /// <exception cref="SchemaException">It isn't.</exception>
    void CheckTypeDerivationIsOk(ISchemaType baseType, int block);

    /// <summary>The URI of the schema document the type was defined in, or null.</summary>
    string? SystemId { get; }

    /// <summary>Whether this is xs:ID or derived from it.</summary>
    bool IsIdType { get; }

    /// <summary>Whether this is xs:IDREF or xs:IDREFS or derived from them.</summary>
    bool IsIdRefType { get; }

    /// <summary>
    /// The typed value of a node annotated with this type (Java <c>atomize</c>).
    /// </summary>
    /// <param name="node">The node.</param>
    /// <exception cref="Trans.XPathException">The node can't be atomized (for example, its type has element-only content).</exception>
    IAtomicSequence Atomize(INodeInfo node);
}
