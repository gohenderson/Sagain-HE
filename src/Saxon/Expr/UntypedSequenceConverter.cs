// Ported from net/sf/saxon/expr/UntypedSequenceConverter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// Converts the <c>xs:untypedAtomic</c> values in a sequence to a required type, leaving other
/// values as they are.
/// </summary>
/// <remarks>
/// User-defined union types and package loading aren't ported, so a union required type isn't
/// supported yet.
/// </remarks>
internal sealed class UntypedSequenceConverter : AtomicSequenceConverter
{
    /// <summary>Creates the converter (use <see cref="MakeUntypedSequenceConverter"/>).</summary>
    /// <param name="sequence">The expression whose values are converted.</param>
    /// <param name="requiredItemType">The type to convert untyped values to.</param>
    public UntypedSequenceConverter(Expression sequence, IPlainType requiredItemType)
        : base(sequence, requiredItemType)
    {
    }

    /// <summary>Makes a converter of untyped values to a required type.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="operand">The expression whose values are converted.</param>
    /// <param name="requiredItemType">The type to convert untyped values to.</param>
    /// <exception cref="XPathException">The required type is namespace-sensitive (XPTY0117).</exception>
    public static UntypedSequenceConverter MakeUntypedSequenceConverter(Configuration config, Expression operand,
                                                                        IPlainType requiredItemType)
    {
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        if (requiredItemType is null)
        {
            throw new ArgumentNullException(nameof(requiredItemType));
        }
        var atomicSeqConverter = new UntypedSequenceConverter(operand, requiredItemType);
        var rules = config.ConversionRules;
        if (requiredItemType.IsNamespaceSensitive)
        {
            throw new XPathException("Cannot convert untyped atomic values to a namespace-sensitive type", "XPTY0117");
        }
        Converter untypedConverter;
        if (requiredItemType.IsAtomicType)
        {
            untypedConverter = rules.GetConverter(BuiltInAtomicType.UntypedAtomic, (IAtomicType)requiredItemType)!;
        }
        else if (requiredItemType == NumericType.Instance)
        {
            // converting untyped to numeric is common, and is effectively the same as converting to double
            untypedConverter = rules.GetConverter(BuiltInAtomicType.UntypedAtomic, BuiltInAtomicType.Double)!;
            atomicSeqConverter.RequiredItemType = BuiltInAtomicType.Double;
        }
        else
        {
            untypedConverter = new StringConverter.StringToUnionConverter(requiredItemType, rules);
        }
        // source type not known statically; create a converter that decides at run-time
        atomicSeqConverter.Converter = new UntypedConverter(rules, untypedConverter);
        return atomicSeqConverter;
    }

    /// <summary>Makes an expression that rejects untyped values in a sequence (a type error),
    /// leaving other values as they are; SEF files use it for a namespace-sensitive required
    /// type.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="operand">The expression whose values are checked.</param>
    /// <param name="requiredItemType">The required type.</param>
    public static UntypedSequenceConverter MakeUntypedSequenceRejector(Configuration config, Expression operand,
                                                                       IPlainType requiredItemType)
    {
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        if (operand is null)
        {
            throw new ArgumentNullException(nameof(operand));
        }
        var atomicSeqConverter = new UntypedSequenceConverter(operand, requiredItemType);
        var rules = config.ConversionRules;
        // source type not known statically; create a converter that decides at run-time
        atomicSeqConverter.Converter = new UntypedConverter(rules, new UntypedRejector(operand, requiredItemType));
        return atomicSeqConverter;
    }

    // Called for an untyped atomic value, which isn't allowed.
    private sealed class UntypedRejector(Expression operand, IPlainType requiredItemType) : Converter
    {
        public override IConversionResult Convert(AtomicValue input)
        {
            var vf = new ValidationFailure(
                "Implicit conversion of untypedAtomic value to " + requiredItemType + " is not allowed");
            vf.SetErrorCode(requiredItemType.IsNamespaceSensitive ? "XPTY0117" : "XPTY0004");
            vf.SetLocator(operand.Location);
            return vf;
        }
    }

    /// <summary>A converter that converts untyped values and leaves others as they are.</summary>
    public sealed class UntypedConverter : Converter
    {
        private readonly Converter _untypedConverter;

        /// <summary>Creates the converter.</summary>
        /// <param name="rules">The conversion rules.</param>
        /// <param name="converter">The converter for untyped values.</param>
        public UntypedConverter(ConversionRules rules, Converter converter)
            : base(rules)
        {
            _untypedConverter = converter;
        }

        /// <inheritdoc/>
        public override IConversionResult Convert(AtomicValue input)
        {
            if (input is null)
            {
                throw new ArgumentNullException(nameof(input));
            }
            return input.IsUntypedAtomic ? _untypedConverter.Convert(input) : input;
        }
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        var e2 = base.TypeCheck(visitor, contextInfo);
        if (e2 != this)
        {
            return e2;
        }
        var th = visitor.Configuration.TypeHierarchy;
        var @base = BaseExpression;
        if (th.Relationship(@base.ItemType, BuiltInAtomicType.UntypedAtomic) == Affinity.Disjoint ||
            @base.HasSpecialProperty(StaticProperty.NotUntypedAtomic))
        {
            // operand cannot return untyped atomic values, so there's nothing to convert
            return BaseExpression;
        }
        return this;
    }

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() =>
        base.ComputeSpecialProperties() | StaticProperty.NoNodesNewlyCreated | StaticProperty.NotUntypedAtomic;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var atomicConverter = new UntypedSequenceConverter(BaseExpression.Copy(rebindings), RequiredItemType);
        ExpressionTool.CopyLocationInfo(this, atomicConverter);
        atomicConverter.Converter = Converter;
        atomicConverter.SetRoleDiagnostic(RoleSupplier);
        return atomicConverter;
    }

    /// <inheritdoc/>
    public override IItemType ItemType =>
        ReferenceEquals(BaseExpression.ItemType, BuiltInAtomicType.UntypedAtomic)
            ? RequiredItemType
            : SaxonType.GetCommonSuperType(RequiredItemType, BaseExpression.ItemType, Configuration.TypeHierarchy);

    /// <inheritdoc/>
    protected override int ComputeCardinality() => BaseExpression.Cardinality;

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is UntypedSequenceConverter usc && BaseExpression.IsEqual(usc.BaseExpression);

    /// <inheritdoc/>
    protected override int ComputeHashCode() => base.ComputeHashCode();

    /// <inheritdoc/>
    public override string ExpressionName => "convertUntyped";

    /// <inheritdoc/>
    public override string ToShortString() => BaseExpression.ToShortString();

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new UntypedSequenceConverterElaborator();

    /// <summary>The elaborator for an <see cref="UntypedSequenceConverter"/>.</summary>
    public sealed class UntypedSequenceConverterElaborator : PullElaborator
    {
        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (UntypedSequenceConverter)Expression;
            var converter = (UntypedConverter)expr.Converter!;
            var mapper = new AtomicSequenceMappingFunction { Converter = converter };
            if (expr.RoleSupplier is not null)
            {
                var errorCode = expr.RoleSupplier().ErrorCode;
                mapper.ErrorCode = errorCode == "XPTY0004" ? "FORG0001" : errorCode;
            }
            var baseEval = expr.BaseExpression.MakeElaborator().ElaborateForPull();
            return context => new ItemMappingIterator(baseEval(context), mapper.MapItem, true);
        }

        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (AtomicSequenceConverter)Expression;
            var baseEval = expr.BaseExpression.MakeElaborator().ElaborateForItem();
            var converter = expr.Converter!;
            var nullable = Value.Cardinality.AllowsZero(expr.BaseExpression.Cardinality);
            return context =>
            {
                var baseValue = (AtomicValue?)baseEval(context);
                if (nullable && baseValue is null)
                {
                    return null;
                }
                var result = converter.Convert(baseValue!);
                if (result is ValidationFailure vf)
                {
                    if (expr.RoleSupplier is not null)
                    {
                        var errorCode = expr.RoleSupplier().ErrorCode;
                        throw new XPathException(vf.Message, errorCode);
                    }
                    throw vf.MakeException().MaybeWithLocation(expr.Location);
                }
                return result.AsAtomic();
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("cvUntyped", this);
        output.EmitAttribute("to", AlphaCode.FromItemType(RequiredItemType));
        if (RoleSupplier is not null)
        {
            output.EmitAttribute("diag", RoleSupplier().Save());
        }
        BaseExpression.Export(output);
        output.EndElement();
    }
}
