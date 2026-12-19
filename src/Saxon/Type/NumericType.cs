// Ported from net/sf/saxon/type/NumericType.java (Saxon-HE 13.1).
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
/// The built-in union type <c>xs:numeric</c>, the union of <c>xs:double</c>, <c>xs:float</c> and
/// <c>xs:decimal</c>. There's one instance.
/// </summary>
/// <remarks>
/// Not ported: <c>analyzeContentExpression</c> (schema validation: Saxon-EE). The Java's
/// <c>getEQName</c> writes <c>Q(</c> for <c>Q{</c>; here it's <c>Q{…}numeric</c>
/// (SAXON-BUGS.md).
/// </remarks>
internal sealed class NumericType : LocalUnionType, ISimpleType
{
    private NumericType()
        : base([BuiltInAtomicType.Double, BuiltInAtomicType.Float, BuiltInAtomicType.Decimal])
    {
    }

    /// <summary>The one instance (Java <c>getInstance()</c>).</summary>
    public static NumericType Instance { get; } = new();

    private static readonly StructuredQName QName = new("xs", NamespaceUri.Schema, "numeric");

    /// <summary>xs:numeric.</summary>
    public override StructuredQName TypeName => QName;

    /// <inheritdoc/>
    public override Genre Genre => Genre.Atomic;

    /// <summary><c>A</c>, as for atomic types.</summary>
    public override string BasicAlphaCode => "A";

    /// <inheritdoc/>
    public override bool ContainsListType => false;

    /// <summary>
    /// Whether a type is numeric: a plain type whose values are all numbers, such as
    /// <c>xs:integer</c> or <c>xs:numeric</c> itself.
    /// </summary>
    /// <param name="type">The type.</param>
    public static bool IsNumericType(IItemType type) =>
        type is null ? throw new ArgumentNullException(nameof(type)) :
        type.IsPlainType && UType.Numeric.Subsumes(type.UType);

    /// <summary><c>xs:anyAtomicType*</c>.</summary>
    public override SequenceType ResultTypeOfCast => SequenceType.AtomicSequence;

    /// <inheritdoc/>
    public override bool IsPlainType => true;

    /// <inheritdoc/>
    public override double DefaultPriority => 0.125;

    /// <summary>Whether an item is a number.</summary>
    /// <param name="item">The item.</param>
    public override bool Matches(IItem item) => item is NumericValue;

    /// <inheritdoc/>
    public override IItemType PrimitiveItemType => BuiltInAtomicType.AnyAtomic;

    /// <inheritdoc/>
    public override int PrimitiveType => BuiltInAtomicType.AnyAtomic.Fingerprint;

    /// <inheritdoc/>
    public override UType UType => UType.Numeric;

    /// <inheritdoc/>
    public override IPlainType AtomizedItemType => this;

    /// <inheritdoc/>
    public override bool IsAtomizable => true;

    /// <inheritdoc/>
    public override bool IsAtomicType => false;

    /// <inheritdoc/>
    public override bool IsListType => false;

    /// <inheritdoc/>
    public override bool IsUnionType => true;

    /// <inheritdoc/>
    public override bool IsBuiltInType => true;

    /// <summary>xs:anySimpleType.</summary>
    public ISchemaType BuiltInBaseType => AnySimpleType.Instance;

    /// <summary>The string as an <c>xs:double</c>.</summary>
    /// <param name="value">The string.</param>
    /// <param name="resolver">Unused.</param>
    /// <param name="rules">Unused.</param>
    /// <exception cref="ValidationException">The string isn't a number.</exception>
    public override IAtomicSequence GetTypedValue(UnicodeString value, INamespaceResolver? resolver, ConversionRules rules)
    {
        try
        {
            return new DoubleValue(StringToDouble.Instance.StringToNumber(value));
        }
        catch (FormatException)
        {
            throw new ValidationFailure("Cannot convert string \"" + value + "\" to xs:numeric").MakeException();
        }
    }

    /// <summary>Checks the string is a number.</summary>
    /// <param name="value">The string.</param>
    /// <param name="nsResolver">Unused.</param>
    /// <param name="rules">Unused.</param>
    public override ValidationFailure? ValidateContent(UnicodeString value, INamespaceResolver? nsResolver, ConversionRules rules)
    {
        try
        {
            StringToDouble.Instance.StringToNumber(value);
            return null;
        }
        catch (FormatException e)
        {
            return new ValidationFailure(e.Message);
        }
    }

    /// <inheritdoc/>
    public override ValidationFailure? CheckAgainstFacets(AtomicValue value, ConversionRules rules) => null;

    /// <inheritdoc/>
    public override bool IsNamespaceSensitive => false;

    /// <inheritdoc/>
    public int WhitespaceAction => Whitespace.Collapse;

    /// <inheritdoc/>
    public UnicodeString Preprocess(UnicodeString input) => input;

    /// <inheritdoc/>
    public UnicodeString Postprocess(UnicodeString input) => input;

    /// <inheritdoc/>
    public bool IsZeroLength => false;

    /// <inheritdoc/>
    public string Name => "numeric";

    /// <inheritdoc/>
    public NamespaceUri TargetNamespace => NamespaceUri.Schema;

    /// <inheritdoc/>
    public int Fingerprint => StandardNames.XsNumeric;

    /// <inheritdoc/>
    public string DisplayName => "xs:numeric";

    /// <summary><c>Q{http://www.w3.org/2001/XMLSchema}numeric</c>.</summary>
    public string EQName => "Q{" + NamespaceConstant.Schema + "}numeric";

    /// <inheritdoc/>
    public StructuredQName StructuredQName => QName;

    /// <inheritdoc/>
    public bool IsComplexType => false;

    /// <inheritdoc/>
    public bool IsSimpleType => true;

    /// <inheritdoc/>
    public bool IsAnonymousType => false;

    /// <inheritdoc/>
    public int Block => 0;

    /// <summary>xs:anySimpleType.</summary>
    public ISchemaType BaseType => AnySimpleType.Instance;

    /// <inheritdoc/>
    public int DerivationMethod => Derivation.DerivationRestriction;

    /// <inheritdoc/>
    public int FinalProhibitions => 0;

    /// <inheritdoc/>
    public bool AllowsDerivation(int derivation) => true;

    /// <summary>Not supported: nodes are never annotated with a union type.</summary>
    /// <param name="node">The node.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
    public IAtomicSequence Atomize(INodeInfo node) => throw new NotSupportedException();

    /// <inheritdoc/>
    public bool IsSameType(ISchemaType other) => other is NumericType;

    /// <inheritdoc/>
    public override string Description => "xs:numeric";

    /// <inheritdoc/>
    public string? SystemId => null;

    /// <inheritdoc/>
    public override bool IsIdType => false;

    /// <inheritdoc/>
    public override bool IsIdRefType => false;

    /// <inheritdoc/>
    public SchemaValidationStatus ValidationStatus => SchemaValidationStatus.Validated;

    /// <inheritdoc/>
    public int RedefinitionLevel => 0;

    /// <inheritdoc/>
    public override string ToExportString() => ToString();

    /// <summary><c>xs:numeric</c>.</summary>
    public override string ToString() => "xs:numeric";

    /// <summary>Does nothing.</summary>
    /// <param name="baseType">The base type.</param>
    /// <param name="block">The blocked derivations.</param>
    public void CheckTypeDerivationIsOk(ISchemaType baseType, int block)
    {
    }
}
