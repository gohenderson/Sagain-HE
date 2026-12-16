// Ported from net/sf/saxon/expr/AtomicSequenceConverter.java (Saxon-HE 13.1).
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
/// Converts each atomic value in a sequence to a required type, by casting rules (such as
/// <c>xs:untypedAtomic</c> to <c>xs:double</c>).
/// </summary>
/// <remarks>
/// User-defined union types aren't ported, so a union required type isn't supported yet. The Java's anonymous run-time converter is the nested
/// <c>DynamicConverter</c> class here.
/// </remarks>
internal class AtomicSequenceConverter : UnaryExpression
{
    private Func<RoleDiagnostic>? _roleSupplier;

    /// <summary>Creates the converter.</summary>
    /// <param name="sequence">The expression whose values are converted.</param>
    /// <param name="requiredItemType">The type to convert to.</param>
    public AtomicSequenceConverter(Expression sequence, IPlainType requiredItemType)
        : base(sequence)
    {
        RequiredItemType = requiredItemType ?? throw new ArgumentNullException(nameof(requiredItemType));
    }

    /// <summary>The type to convert to.</summary>
    public IPlainType RequiredItemType { get; protected set; }

    /// <summary>The converter, or null if it's chosen at run time.</summary>
    public Converter? Converter { get; set; }

    /// <summary>Chooses the converter from the operand's static type, if it can be.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="allowNull">Whether to leave the converter null if the source type isn't known.</param>
    public void AllocateConverterStatically(Configuration config, bool allowNull) =>
        Converter = AllocateConverter(config, allowNull, BaseExpression.ItemType);

    /// <summary>Makes a converter from the operand's static type.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="allowNull">Whether to return null if the source type isn't known.</param>
    public Converter? AllocateConverter(Configuration config, bool allowNull) =>
        AllocateConverter(config, allowNull, BaseExpression.ItemType);

    /// <summary>The converter, made now if it wasn't chosen statically.</summary>
    /// <param name="context">The dynamic context.</param>
    protected Converter GetConverterDynamically(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        return Converter ?? AllocateConverter(context.Configuration, false)!;
    }

    /// <summary>Makes a converter from a source type.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="allowNull">Whether to return null if the source type isn't atomic.</param>
    /// <param name="sourceType">The source type.</param>
    public Converter? AllocateConverter(Configuration config, bool allowNull, IItemType sourceType)
    {
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        var rules = config.ConversionRules;
        Converter? converter = null;
        if (sourceType is ErrorType)
        {
            converter = Converter.IdentityConverter.Instance;
        }
        else if (sourceType is not IAtomicType sourceAtomic)
        {
            converter = null;
        }
        else if (RequiredItemType is IAtomicType required)
        {
            converter = rules.GetConverter(sourceAtomic, required);
        }
        else if (((ISimpleType)RequiredItemType).IsUnionType)
        {
            converter = new StringConverter.StringToUnionConverter(RequiredItemType, rules);
        }
        if (converter is null && !allowNull)
        {
            // source type not known statically; create a converter that decides at run-time
            converter = new DynamicConverter(rules, RequiredItemType);
        }
        return converter;
    }

    private sealed class DynamicConverter : Converter
    {
        private readonly IPlainType _requiredItemType;

        public DynamicConverter(ConversionRules rules, IPlainType requiredItemType)
            : base(rules)
        {
            _requiredItemType = requiredItemType;
        }

        public override IConversionResult Convert(AtomicValue input)
        {
            var converter = ConversionRules!.GetConverter(input.PrimitiveType, (IAtomicType)_requiredItemType);
            return converter is null
                ? new ValidationFailure("Cannot convert value from " + input.PrimitiveType + " to " + _requiredItemType)
                : converter.Convert(input);
        }
    }

    /// <inheritdoc/>
    protected override OperandRole OperandRole => OperandRole.AtomicSequence;

    /// <summary>Sets the description of the expression's role, for error messages (null is ignored).</summary>
    /// <param name="roleSupplier">The supplier of the role description.</param>
    public void SetRoleDiagnostic(Func<RoleDiagnostic>? roleSupplier)
    {
        if (roleSupplier is not null)
        {
            _roleSupplier = roleSupplier;
        }
    }

    /// <summary>The supplier of the role description, if any.</summary>
    public Func<RoleDiagnostic>? RoleSupplier => _roleSupplier;

    /// <inheritdoc/>
    public override Expression Simplify()
    {
        var operand = BaseExpression.Simplify();
        BaseExpression = operand;
        if (operand is Literal && RequiredItemType is IAtomicType)
        {
            if (Literal.IsEmptySequence(operand))
            {
                return operand;
            }
            var config = Configuration;
            if (Converter is null)
            {
                AllocateConverterStatically(config, true);
            }
            if (Converter is not null)
            {
                var val = SequenceTool.ToGroundedValue(Iterate(new EarlyEvaluationContext(config)));
                return Literal.MakeLiteral(val, operand);
            }
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        TypeCheckChildren(visitor, contextInfo);
        var config = visitor.Configuration;
        var th = config.TypeHierarchy;
        var operand = BaseExpression;
        if (th.IsSubType(operand.ItemType, RequiredItemType))
        {
            return operand;
        }
        if (Converter is null)
        {
            AllocateConverterStatically(config, true);
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        var e = base.Optimize(visitor, contextInfo);
        if (e != this)
        {
            return e;
        }
        if (BaseExpression is AtomicSequenceConverter asc)
        {
            // This covers the Java's two branches, for an UntypedSequenceConverter and an
            // AtomicSequenceConverter, which differ only in the class of the replacement.
            var ascType = asc.ItemType;
            if (ReferenceEquals(ascType, RequiredItemType))
            {
                return BaseExpression;
            }
            if (IsStringOrUntyped(RequiredItemType) && IsStringOrUntyped(ascType))
            {
                AtomicSequenceConverter asc2 = asc is UntypedSequenceConverter
                    ? new UntypedSequenceConverter(asc.BaseExpression, RequiredItemType)
                    : new AtomicSequenceConverter(asc.BaseExpression, RequiredItemType);
                return asc2.TypeCheck(visitor, contextInfo).Optimize(visitor, contextInfo);
            }
        }
        return this;
    }

    private static bool IsStringOrUntyped(IItemType t) =>
        ReferenceEquals(t, BuiltInAtomicType.String) || ReferenceEquals(t, BuiltInAtomicType.UntypedAtomic);

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod;

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties()
    {
        var p = base.ComputeSpecialProperties() | StaticProperty.NoNodesNewlyCreated;
        if (ReferenceEquals(RequiredItemType, BuiltInAtomicType.UntypedAtomic))
        {
            p &= ~StaticProperty.NotUntypedAtomic;
        }
        else
        {
            p |= StaticProperty.NotUntypedAtomic;
        }
        return p;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var atomicConverter = new AtomicSequenceConverter(BaseExpression.Copy(rebindings), RequiredItemType);
        ExpressionTool.CopyLocationInfo(this, atomicConverter);
        atomicConverter.Converter = Converter;
        atomicConverter.SetRoleDiagnostic(RoleSupplier);
        return atomicConverter;
    }

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) =>
        GetConvertingIterator(context, BaseExpression.Iterate(context));

    /// <summary>Converts the values from an iterator, lazily.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="base">The values to convert.</param>
    public ItemMappingIterator GetConvertingIterator(IXPathContext context, ISequenceIterator @base)
    {
        var conv = GetConverterDynamically(context);
        if (ReferenceEquals(conv, Converter.ToStringConverter.Instance))
        {
            return new ItemMappingIterator(@base, ToStringMapper, true);
        }
        var mapper = new AtomicSequenceMappingFunction
        {
            XPathContext = context,
            Converter = conv,
            RoleSupplier = _roleSupplier,
            RequiredItemType = RequiredItemType,
        };
        return new ItemMappingIterator(@base, mapper.MapItem, true);
    }

    /// <summary>Converts each item to a string (Java <c>TO_STRING_MAPPER</c>).</summary>
    public static ItemMappingFunction ToStringMapper { get; } = item => new StringValue(item.UnicodeStringValue);

    /// <summary>Converts each atomic value with a converter, reporting failures.</summary>
    public sealed class AtomicSequenceMappingFunction
    {
        /// <summary>The converter.</summary>
        public Converter? Converter { get; set; }

        /// <summary>The error code to use for a failure, if not the role's.</summary>
        public string? ErrorCode { get; set; }

        /// <summary>Describes the expression's role, for error messages.</summary>
        public Func<RoleDiagnostic>? RoleSupplier { get; set; }

        /// <summary>The dynamic context.</summary>
        public IXPathContext? XPathContext { get; set; }

        /// <summary>The required item type, for error messages.</summary>
        public IItemType? RequiredItemType { get; set; }

        /// <summary>Converts one item.</summary>
        /// <param name="item">The atomic value.</param>
        /// <exception cref="XPathException">It can't be converted.</exception>
        public IItem? MapItem(IItem item)
        {
            var result = Converter!.Convert((AtomicValue)item);
            if (result is ValidationFailure vf)
            {
                if (RoleSupplier is not null && XPathContext is not null)
                {
                    var role = RoleSupplier();
                    var th = XPathContext.Configuration.TypeHierarchy;
                    var message = role.ComposeErrorMessage(RequiredItemType!, item, th);
                    var code = ErrorCode ?? role.ErrorCode;
                    throw new XPathException(message, code);
                }
                if (ErrorCode is not null)
                {
                    vf.SetErrorCode(ErrorCode);
                }
            }
            return result.AsAtomic();
        }
    }

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => MakeElaborator().ElaborateForItem()(context);

    /// <summary>Converts one value (null stays null).</summary>
    /// <param name="item">The value.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">It can't be converted.</exception>
    public AtomicValue? ConvertItem(AtomicValue? item, IXPathContext context)
    {
        if (item is null)
        {
            return null;
        }
        var conv = GetConverterDynamically(context);
        var result = conv.Convert(item);
        if (result is ValidationFailure && _roleSupplier is not null)
        {
            var role = _roleSupplier();
            var th = context.Configuration.TypeHierarchy;
            var message = role.ComposeErrorMessage(RequiredItemType, item, th);
            throw new XPathException(message, role.ErrorCode);
        }
        return result.AsAtomic();
    }

    /// <inheritdoc/>
    public override IItemType ItemType => RequiredItemType;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => BaseExpression.Cardinality;

    /// <inheritdoc/>
    public override string ToString() => "convertTo_" + RequiredItemType + "(" + BaseExpression + ")";

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        base.EqualsExpression(other) && RequiredItemType.Equals(((AtomicSequenceConverter)other).RequiredItemType);

    /// <inheritdoc/>
    protected override int ComputeHashCode() => base.ComputeHashCode() ^ RequiredItemType.GetHashCode();

    /// <inheritdoc/>
    public override string ExpressionName => "convert";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new AtomicSequenceConverterElaborator();

    /// <summary>The elaborator for an <see cref="AtomicSequenceConverter"/>.</summary>
    public class AtomicSequenceConverterElaborator : PullElaborator
    {
        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (AtomicSequenceConverter)Expression;
            var baseEval = expr.BaseExpression.MakeElaborator().ElaborateForPull();
            return context => expr.GetConvertingIterator(context, baseEval(context));
        }

        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (AtomicSequenceConverter)Expression;
            var baseEval = expr.BaseExpression.MakeElaborator().ElaborateForItem();
            return context => expr.ConvertItem((AtomicValue?)baseEval(context), context);
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("convert", this);
        output.EmitAttribute("from", AlphaCode.FromItemType(BaseExpression.ItemType));
        output.EmitAttribute("to", AlphaCode.FromItemType(RequiredItemType));
        var flags = "";
        if (Converter is not null)
        {
            if (Converter.IsPromoter)
            {
                flags = "p";
            }
            if (Converter is Converter.DownCastingConverter)
            {
                flags = "d";
            }
        }
        if (flags.Length != 0)
        {
            output.EmitAttribute("flags", flags);
        }
        if (_roleSupplier is not null)
        {
            output.EmitAttribute("diag", _roleSupplier().Save());
        }
        if (Converter is not null && Converter.IsPromoter && output.Options.Target == "JS" && output.Options.TargetVersion >= 2)
        {
            // Saxon bug 6239: for backwards compatibility, SaxonJS 2 gets a cvUntyped instruction
            output.StartElement("cvUntyped");
            output.EmitAttribute("to", AlphaCode.FromItemType(RequiredItemType));
            if (_roleSupplier is not null)
            {
                output.EmitAttribute("diag", _roleSupplier().Save());
            }
            BaseExpression.Export(output);
            output.EndElement();
        }
        else
        {
            BaseExpression.Export(output);
        }
        output.EndElement();
    }
}
