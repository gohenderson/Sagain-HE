// Ported from net/sf/saxon/type/ComplexType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Type;

/// <summary>
/// A complex type: xs:anyType or xs:untyped, the only ones Saxon-HE has, or (with a schema) a
/// user-defined one. (Java <c>ComplexType</c>.)
/// </summary>
/// <remarks>
/// Not ported: <c>getElementParticleType</c>, <c>getElementParticleCardinality</c>,
/// <c>getAttributeUseType</c>, <c>getAttributeUseCardinality</c>, <c>allowsAttributes</c>,
/// <c>gatherAllPermittedChildren</c>, <c>gatherAllPermittedDescendants</c>,
/// <c>getDescendantElementType</c>, <c>getDescendantElementCardinality</c> and
/// <c>containsElementWildcard</c>, which ask a schema (Java <c>type.Schema</c>) about the
/// content model: Saxon-HE has no schema, and the port has no <c>Schema</c> type. The Java's
/// callers ask them only when the context item's type is a schema type, which Saxon-HE never
/// has.
/// </remarks>
internal interface IComplexType : ISchemaType
{
    /// <summary>The variety of the type's content.</summary>
    ComplexVariety Variety { get; }

    /// <summary>Whether the type has simple content (or is a simple type's restriction or extension).</summary>
    bool IsSimpleContent { get; }

    /// <summary>Whether the type is abstract (the schema component's {abstract} property).</summary>
    bool IsAbstract { get; }

    /// <summary>Whether the type has complex content: its variety is element-only or mixed.</summary>
    bool IsComplexContent { get; }

    /// <summary>Whether the content model uses an <c>xs:all</c> compositor.</summary>
    bool IsAllContent { get; }

    /// <summary>For a type with simple content, the type of the content; otherwise null.</summary>
    ISimpleType? SimpleContentType { get; }

    /// <summary>Whether the type is derived by restriction.</summary>
    bool IsRestricted { get; }

    /// <summary>Whether the content must be empty.</summary>
    bool IsEmptyContent { get; }

    /// <summary>Whether the content may be empty.</summary>
    bool IsEmptiable { get; }

    /// <summary>Whether the content is mixed: text may appear between the child elements.</summary>
    bool IsMixedContent { get; }

    /// <summary>Whether the type, or a type it derives from, has assertions (XSD 1.1).</summary>
    bool HasAssertions { get; }

    /// <summary>The type's open content mode (XSD 1.1).</summary>
    OpenContentVariety OpenContentMode { get; }
}
