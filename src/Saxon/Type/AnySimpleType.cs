// Ported from net/sf/saxon/type/AnySimpleType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Lib;
using Saxon.Om;
using Saxon.Str;
using Saxon.Value;

namespace Saxon.Type;

/// <summary>The type xs:anySimpleType, the base of all simple types. There's one instance.</summary>
/// <remarks>
/// A Java enum with one value; here a sealed class with <see cref="Instance"/>. Not ported:
/// <c>analyzeContentExpression</c> (schema-aware, see <see cref="ISchemaType"/>). Its
/// <see cref="BaseType"/> is xs:anyType (<see cref="AnyType"/>).
/// </remarks>
internal sealed class AnySimpleType : ISimpleType
{
    private AnySimpleType()
    {
    }

    /// <summary>The one instance (Java <c>INSTANCE</c> and <c>getInstance()</c>).</summary>
    public static AnySimpleType Instance { get; } = new();

    /// <summary>The name, xs:anySimpleType.</summary>
    public static StructuredQName QName { get; } = new("xs", NamespaceUri.Schema, "anySimpleType");

    /// <inheritdoc/>
    public string Name => "anySimpleType";

    /// <inheritdoc/>
    public NamespaceUri TargetNamespace => NamespaceUri.Schema;

    /// <inheritdoc/>
    public string EQName => "Q{" + NamespaceConstant.Schema + "}anySimpleType";

    /// <inheritdoc/>
    public bool IsBuiltInType => true;

    /// <inheritdoc/>
    public bool IsIdType => false;

    /// <inheritdoc/>
    public bool IsIdRefType => false;

    /// <summary>The node's string value, as xs:untypedAtomic.</summary>
    /// <param name="node">The node.</param>
    public IAtomicSequence Atomize(INodeInfo node) =>
        StringValue.MakeUntypedAtomic((node ?? throw new ArgumentNullException(nameof(node))).UnicodeStringValue);

    /// <inheritdoc/>
    public int RedefinitionLevel => 0;

    /// <inheritdoc/>
    public string? SystemId => null;

    /// <inheritdoc/>
    public SchemaValidationStatus ValidationStatus => SchemaValidationStatus.Validated;

    /// <inheritdoc/>
    public ISchemaType? BaseType => AnyType.Instance;

    /// <inheritdoc/>
    public bool IsComplexType => false;

    /// <inheritdoc/>
    public bool IsSimpleType => true;

    /// <inheritdoc/>
    public int Fingerprint => StandardNames.XsAnySimpleType;

    /// <inheritdoc/>
    public StructuredQName StructuredQName => QName;

    /// <inheritdoc/>
    public string Description => "xs:anySimpleType";

    /// <inheritdoc/>
    public string DisplayName => "xs:anySimpleType";

    /// <inheritdoc/>
    public bool IsSameType(ISchemaType other) => ReferenceEquals(other, Instance);

    /// <inheritdoc/>
    public void CheckTypeDerivationIsOk(ISchemaType baseType, int block)
    {
        if (ReferenceEquals(baseType, this))
        {
            return;
        }
        throw new SchemaException("Cannot derive xs:anySimpleType from another type");
    }

    /// <inheritdoc/>
    public bool IsAtomicType => false;

    /// <inheritdoc/>
    public bool IsAnonymousType => false;

    /// <inheritdoc/>
    public bool IsListType => false;

    /// <inheritdoc/>
    public bool IsUnionType => false;

    /// <inheritdoc/>
    public ISchemaType BuiltInBaseType => this;

    /// <inheritdoc/>
    public IAtomicSequence GetTypedValue(UnicodeString value, INamespaceResolver? resolver, ConversionRules rules) =>
        StringValue.MakeUntypedAtomic(value);

    /// <inheritdoc/>
    public ValidationFailure? ValidateContent(UnicodeString value, INamespaceResolver? nsResolver, ConversionRules rules) => null;

    /// <inheritdoc/>
    public bool IsNamespaceSensitive => false;

    /// <inheritdoc/>
    public int Block => 0;

    /// <inheritdoc/>
    public int DerivationMethod => Derivation.DerivationRestriction;

    /// <inheritdoc/>
    public bool AllowsDerivation(int derivation) => true;

    /// <inheritdoc/>
    public int FinalProhibitions => 0;

    /// <inheritdoc/>
    public int WhitespaceAction => Whitespace.Preserve;

    /// <inheritdoc/>
    public UnicodeString Preprocess(UnicodeString input) => input;

    /// <inheritdoc/>
    public UnicodeString Postprocess(UnicodeString input) => input;

    /// <inheritdoc/>
    public bool IsZeroLength => false;
}
