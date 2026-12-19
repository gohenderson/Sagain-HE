// Ported from net/sf/saxon/type/ErrorType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Str;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Type;

/// <summary>
/// The type <c>xs:error</c>, which matches nothing: the item type of an empty sequence, and the
/// type of expressions such as <c>error()</c> that never return. (Java <c>ErrorType</c>.)
/// </summary>
/// <remarks>
/// As in the Java, it is also an atomic, union and plain type with no members (so
/// <see cref="GNodeType.IsAtomicType"/> and <see cref="GNodeType.IsPlainType"/> are false, from
/// <see cref="GNodeType"/>, though it implements those interfaces). Not ported:
/// <c>analyzeContentExpression</c> (schema validation: Saxon-EE).
/// </remarks>
internal sealed class ErrorType : GNodeType, IAtomicType, IUnionType
{
    private ErrorType()
    {
    }

    /// <summary>The only instance.</summary>
    public static ErrorType Instance { get; } = new();

    /// <inheritdoc/>
    public override Genre Genre => Genre.Any;

    /// <summary>A node test that matches no node.</summary>
    /// <param name="config">The configuration (unused).</param>
    public override INodeTest AsXNodeTest(Configuration config) => this;

    /// <inheritdoc/>
    public override UType UType => UType.Void;

    /// <summary>Always false.</summary>
    public override bool Matches(IItem item) => false;

    /// <inheritdoc/>
    public override string BasicAlphaCode => "X";

    /// <inheritdoc/>
    public override int PrimitiveType => SaxonType.Item;

    /// <inheritdoc/>
    public override double DefaultPriority => -1000;

    /// <summary><c>xs:untypedAtomic</c>, as in the Java.</summary>
    public override IPlainType AtomizedItemType => BuiltInAtomicType.UntypedAtomic;

    /// <summary>False.</summary>
    public override bool IsAtomizable => false;

    /// <summary>False.</summary>
    public override bool IsNillable => false;

    /// <summary><c>xs:error</c>.</summary>
    public override string ToString() => "xs:error";

    private static readonly StructuredQName QName = new("xs", NamespaceUri.Schema, "error");

    /// <inheritdoc/>
    public string Name => "error";

    /// <inheritdoc/>
    public NamespaceUri TargetNamespace => NamespaceUri.Schema;

    /// <inheritdoc/>
    public string EQName => "Q{" + NamespaceConstant.Schema + "}error";

    /// <summary>False.</summary>
    public bool ContainsListType => false;

    /// <summary>None.</summary>
    public IReadOnlyList<IPlainType> PlainMemberTypes => [];

    /// <summary>None.</summary>
    public IEnumerable<IItemType> Alternatives => [];

    /// <inheritdoc/>
    public bool IsBuiltInType => true;

    /// <inheritdoc/>
    public int RedefinitionLevel => 0;

    /// <inheritdoc/>
    public string? SystemId => null;

    /// <inheritdoc/>
    public SchemaValidationStatus ValidationStatus => SchemaValidationStatus.Validated;

    /// <summary>xs:anySimpleType.</summary>
    public ISchemaType BaseType => AnySimpleType.Instance;

    /// <inheritdoc/>
    public bool IsComplexType => false;

    /// <inheritdoc/>
    public bool IsSimpleType => true;

    /// <inheritdoc/>
    public int Fingerprint => StandardNames.XsError;

    /// <summary>xs:error.</summary>
    public StructuredQName TypeName => QName;

    /// <inheritdoc/>
    public StructuredQName StructuredQName => QName;

    /// <inheritdoc/>
    public string Description => "xs:error";

    /// <inheritdoc/>
    public string DisplayName => "xs:error";

    /// <inheritdoc/>
    public bool IsSameType(ISchemaType other) => other is ErrorType;

    /// <summary>The node's string value, as xs:untypedAtomic.</summary>
    /// <param name="node">The node.</param>
    public IAtomicSequence Atomize(INodeInfo node) =>
        StringValue.MakeUntypedAtomic((node ?? throw new ArgumentNullException(nameof(node))).UnicodeStringValue);

    /// <summary>Checks xs:error may be derived from a type: only from itself or xs:anySimpleType.</summary>
    /// <param name="baseType">The base type.</param>
    /// <param name="block">The blocked derivations.</param>
    /// <exception cref="SchemaException">Any other type.</exception>
    public void CheckTypeDerivationIsOk(ISchemaType baseType, int block)
    {
        if (ReferenceEquals(baseType, this) || ReferenceEquals(baseType, AnySimpleType.Instance))
        {
            return;
        }
        throw new SchemaException("Type xs:error is not validly derived from " + baseType?.Description);
    }

    /// <summary>Null: there is no coercion to xs:error.</summary>
    /// <param name="version">The XPath version.</param>
    public override Coercion.CoercionPlan? GetCoercionPlan(int version) => null;

    /// <inheritdoc/>
    public bool IsIdType => false;

    /// <inheritdoc/>
    public bool IsIdRefType => false;

    /// <inheritdoc/>
    public bool IsAnonymousType => false;

    /// <inheritdoc/>
    public bool IsListType => false;

    /// <inheritdoc/>
    public bool IsUnionType => true;

    /// <summary>The type itself.</summary>
    public ISchemaType BuiltInBaseType => this;

    /// <summary>Always fails.</summary>
    /// <param name="value">The string.</param>
    /// <param name="resolver">Unused.</param>
    /// <param name="rules">Unused.</param>
    /// <exception cref="ValidationException">Always.</exception>
    public IAtomicSequence GetTypedValue(UnicodeString value, INamespaceResolver? resolver, ConversionRules rules) =>
        throw new ValidationFailure("Cast to xs:error always fails").MakeException();

    /// <summary>Null, as in the Java: no string converts to xs:error.</summary>
    /// <param name="rules">Unused.</param>
    public StringConverter GetStringConverter(ConversionRules rules) => null!;

    /// <summary>Always a failure: no content is valid.</summary>
    /// <param name="value">The string.</param>
    /// <param name="nsResolver">Unused.</param>
    /// <param name="rules">Unused.</param>
    public ValidationFailure? ValidateContent(UnicodeString value, INamespaceResolver? nsResolver, ConversionRules rules) =>
        new("No content is ever valid against the type xs:error");

    /// <inheritdoc/>
    public bool IsNamespaceSensitive => false;

    /// <inheritdoc/>
    public int Block => 0;

    /// <inheritdoc/>
    public int DerivationMethod => Derivation.DerivationRestriction;

    /// <summary>False: nothing derives from xs:error.</summary>
    /// <param name="derivation">The derivation.</param>
    public bool AllowsDerivation(int derivation) => false;

    /// <inheritdoc/>
    public int FinalProhibitions =>
        Derivation.DerivationExtension | Derivation.DerivationRestriction | Derivation.DerivationList | Derivation.DerivationUnion;

    /// <inheritdoc/>
    public int WhitespaceAction => Whitespace.Collapse;

    /// <inheritdoc/>
    public UnicodeString Preprocess(UnicodeString input) => input;

    /// <inheritdoc/>
    public UnicodeString Postprocess(UnicodeString input) => input;

    /// <inheritdoc/>
    public bool IsZeroLength => false;

    IAtomicType IPlainType.PrimitiveItemType => this;

    /// <summary>
    /// xs:anyAtomicType: no value is labelled xs:error, so this is never asked for a value's
    /// primitive type. (The Java has no such method.)
    /// </summary>
    public BuiltInAtomicType PrimitiveAtomicType => BuiltInAtomicType.AnyAtomic;

    /// <summary><c>item()?</c>, so that calling <c>error()</c> is never a static type error.</summary>
    public SequenceType ResultTypeOfCast => SequenceType.OptionalItem;

    /// <summary>Always a failure: no value is valid.</summary>
    /// <param name="primValue">The value.</param>
    /// <param name="lexicalValue">Its lexical form.</param>
    /// <param name="rules">The conversion rules.</param>
    public ValidationFailure? Validate(AtomicValue primValue, UnicodeString? lexicalValue, ConversionRules rules) =>
        new("No value is valid against type xs:error");

    /// <summary>False.</summary>
    /// <param name="optimistic">Unused.</param>
    public bool IsOrdered(bool optimistic) => false;

    /// <summary>True.</summary>
    public bool IsAbstract => true;

    /// <summary>False.</summary>
    public bool IsPrimitiveType => false;

    /// <summary>Null: no value can be valid.</summary>
    /// <param name="value">The value.</param>
    /// <param name="rules">The conversion rules.</param>
    public ValidationFailure? CheckAgainstFacets(AtomicValue value, ConversionRules rules) => null;

    /// <summary>The type itself.</summary>
    public IAtomicType Type => this;

    /// <summary>Null: no label. (Java <c>getLabel()</c>.)</summary>
    public Ma.Map.MapItem? Label => null;

    /// <summary>Evaluating the expression will always fail.</summary>
    /// <param name="item">The item.</param>
    public override string? ExplainMismatch(IItem item) => "Evaluation of the supplied expression will always fail";
}
