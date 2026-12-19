// Ported from net/sf/saxon/type/Untyped.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Type;

/// <summary>
/// The type xs:untyped: the type annotation of every element in a document that hasn't been schema-validated. (Java <c>Untyped</c>.)
/// </summary>
/// <remarks>
/// Not ported: <c>getKnownBaseType</c> (<see cref="BaseType"/> gives the same, as the port has
/// no schema whose references could be unresolved), <c>analyzeContentExpression</c> (schema
/// validation: Saxon-EE; it does nothing for this type), and the content-model questions that take a
/// schema (<c>getElementParticleType</c> and the rest: see <see cref="IComplexType"/>).
/// </remarks>
internal sealed class Untyped : IComplexType
{
    private Untyped()
    {
    }

    /// <summary>The only instance. (Java <c>INSTANCE</c> and <c>getInstance()</c>.)</summary>
    public static Untyped Instance { get; } = new();

    /// <summary>The type's name, <c>xs:untyped</c>. (Java <c>NAME</c>; here <c>QName</c>, as in <see cref="AnyType"/>, because <see cref="ISchemaType.Name"/> is the local name.)</summary>
    public static StructuredQName QName { get; } = new("xs", NamespaceUri.Schema, "untyped");

    /// <summary>"untyped".</summary>
    public string Name => "untyped";

    /// <inheritdoc/>
    public NamespaceUri TargetNamespace => NamespaceUri.Schema;

    /// <inheritdoc/>
    public string EQName => "Q{" + NamespaceConstant.Schema + "}untyped";

    /// <inheritdoc/>
    public SchemaValidationStatus ValidationStatus => SchemaValidationStatus.Validated;

    /// <inheritdoc/>
    public int RedefinitionLevel => 0;

    /// <summary>xs:anyType.</summary>
    public ISchemaType? BaseType => AnyType.Instance;

    /// <summary>0.</summary>
    public int DerivationMethod => 0;

    /// <summary>False: no derivation is allowed.</summary>
    /// <param name="derivation">The kind of derivation.</param>
    public bool AllowsDerivation(int derivation) => false;

    /// <summary>0.</summary>
    public int FinalProhibitions => 0;

    /// <summary>True.</summary>
    public bool IsComplexType => true;

    /// <summary>False.</summary>
    public bool IsAnonymousType => false;

    /// <summary>False.</summary>
    public bool IsSimpleType => false;

    /// <summary><see cref="ComplexVariety.Mixed"/>.</summary>
    public ComplexVariety Variety => ComplexVariety.Mixed;

    /// <summary>False.</summary>
    public bool IsSimpleContent => false;

    /// <summary>False: xs:untyped isn't abstract.</summary>
    public bool IsAbstract => false;

    /// <summary>True: its content is mixed.</summary>
    public bool IsComplexContent => true;

    /// <summary>False.</summary>
    public bool IsAllContent => false;

    /// <summary>Null: it hasn't simple content.</summary>
    public ISimpleType? SimpleContentType => null;

    /// <summary>True: xs:untyped is a restriction of xs:anyType.</summary>
    public bool IsRestricted => true;

    /// <summary>False.</summary>
    public bool IsEmptyContent => false;

    /// <summary>True: the content may be empty.</summary>
    public bool IsEmptiable => true;

    /// <summary>True.</summary>
    public bool IsMixedContent => true;

    /// <summary>False.</summary>
    public bool HasAssertions => false;

    /// <summary><see cref="OpenContentVariety.Absent"/>.</summary>
    public OpenContentVariety OpenContentMode => OpenContentVariety.Absent;

    /// <summary>False.</summary>
    public bool IsAtomicType => false;

    /// <summary>False.</summary>
    public bool IsIdType => false;

    /// <summary>False.</summary>
    public bool IsIdRefType => false;

    /// <summary>The node's string value, as xs:untypedAtomic.</summary>
    /// <param name="node">The node.</param>
    public IAtomicSequence Atomize(INodeInfo node) =>
        StringValue.MakeUntypedAtomic((node ?? throw new ArgumentNullException(nameof(node))).UnicodeStringValue);

    /// <summary>0.</summary>
    public int Block => 0;

    /// <inheritdoc/>
    public int Fingerprint => StandardNames.XsUntyped;

    /// <inheritdoc/>
    public StructuredQName StructuredQName => QName;

    /// <summary>"xs:untyped".</summary>
    public string Description => "xs:untyped";

    /// <summary>"xs:untyped".</summary>
    public string DisplayName => "xs:untyped";

    /// <summary>Null.</summary>
    public string? SystemId => null;

    /// <inheritdoc/>
    public bool IsSameType(ISchemaType other) => ReferenceEquals(other, Instance);

    /// <inheritdoc/>
    public void CheckTypeDerivationIsOk(ISchemaType baseType, int block)
    {
        // As in the Java: nothing to check.
    }
}
