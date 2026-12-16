// Ported from net/sf/saxon/expr/CastExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>A cast: <c>expr cast as type</c>, or a constructor function such as <c>xs:date(...)</c>.</summary>
/// <remarks>
/// The Java's <c>Callable.call</c> (for calling a constructor function as a function item)
/// comes with function items.
/// </remarks>
internal class CastExpression : CastingExpression
{
    /// <summary>Creates the expression.</summary>
    /// <param name="source">The operand.</param>
    /// <param name="target">The target type.</param>
    /// <param name="allowEmpty">Whether an empty operand is allowed.</param>
    public CastExpression(Expression source, IAtomicType target, bool allowEmpty)
        : base(source, target, allowEmpty)
    {
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        Operand.TypeCheck(visitor, contextInfo);
        var atomicType = SequenceType.MakeSequenceType(BuiltInAtomicType.AnyAtomic, Cardinality);
        var config = visitor.Configuration;
        var th = config.TypeHierarchy;
        static RoleDiagnostic Role() => new(RoleDiagnostic.TypeOp, "cast as", 0);
        var tc = config.GetTypeChecker(false);
        var operand = tc.StaticTypeCheck(BaseExpression, atomicType, Role, visitor);
        BaseExpression = operand;
        var sourceItemType = operand.ItemType;
        if (sourceItemType is ErrorType)
        {
            return BaseExpression;
        }
        var r = th.Relationship(sourceItemType, TargetType);
        if (r == Affinity.SameType)
        {
            return operand;
        }
        if (r == Affinity.SubsumedBy)
        {
            // Any expression defined to return an X may return a subtype of X, but people seem to
            // get upset if the cast is treated as a no-op.
            Converter = new Converter.UpCastingConverter(TargetType);
        }
        else
        {
            var rules = RetainedStaticContext.PackageData.HostLanguageVersion >= 40
                ? ConversionRules.Default
                : visitor.Configuration.ConversionRules;
            if (sourceItemType.IsAtomicType && !ReferenceEquals(sourceItemType, BuiltInAtomicType.AnyAtomic))
            {
                var converter = rules.GetConverter((IAtomicType)sourceItemType, TargetType);
                if (converter is null)
                {
                    throw new XPathException("Casting from " + sourceItemType + " to " + TargetType + " can never succeed")
                        .WithErrorCode("XPTY0004")
                        .WithLocation(Location)
                        .AsTypeError();
                }
                if (TargetType.IsNamespaceSensitive)
                {
                    converter = converter.SetNamespaceResolver(RetainedStaticContext);
                }
                Converter = converter;
            }
        }
        if (operand is Literal)
        {
            return PreEvaluate();
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var th = visitor.Configuration.TypeHierarchy;
        var e2 = base.Optimize(visitor, contextInfo);
        if (e2 != this)
        {
            return e2;
        }
        // Eliminate pointless casting between untypedAtomic and string
        var operand = BaseExpression;
        if (ReferenceEquals(TargetType, BuiltInAtomicType.UntypedAtomic))
        {
            if (operand.IsCallOn<String_1>())
            {
                var e = ((SystemFunctionCall)operand).GetArg(0);
                if (e.ItemType is IAtomicType && e.Cardinality == StaticProperty.ExactlyOne)
                {
                    return new CastExpression(e, BuiltInAtomicType.UntypedAtomic, AllowsEmpty);
                }
            }
            else if (operand is CastExpression ce)
            {
                if (ReferenceEquals(ce.TargetType, BuiltInAtomicType.UntypedAtomic))
                {
                    return operand;
                }
                if (ReferenceEquals(ce.TargetType, BuiltInAtomicType.String))
                {
                    ce.TargetType = BuiltInAtomicType.UntypedAtomic;
                    return operand;
                }
            }
            else if (operand is AtomicSequenceConverter old)
            {
                if (ReferenceEquals(operand.ItemType, BuiltInAtomicType.UntypedAtomic))
                {
                    return operand;
                }
                if (ReferenceEquals(operand.ItemType, BuiltInAtomicType.String))
                {
                    var asc = new AtomicSequenceConverter(old.BaseExpression, BuiltInAtomicType.UntypedAtomic);
                    return asc.TypeCheck(visitor, contextInfo).Optimize(visitor, contextInfo);
                }
            }
        }
        // avoid converting anything to a string and then back again
        if (operand.IsCallOn<String_1>())
        {
            var e = ((SystemFunctionCall)operand).GetArg(0);
            var et = e.ItemType;
            if (et is IAtomicType && e.Cardinality == StaticProperty.ExactlyOne && th.IsSubType(et, TargetType))
            {
                return e;
            }
        }
        // avoid converting anything to untypedAtomic and then back again
        if (operand is CastExpression inner)
        {
            var it = inner.TargetType;
            if (th.IsSubType(it, BuiltInAtomicType.String) || th.IsSubType(it, BuiltInAtomicType.UntypedAtomic))
            {
                var e = inner.BaseExpression;
                var et = e.ItemType;
                if (et is IAtomicType && e.Cardinality == StaticProperty.ExactlyOne && th.IsSubType(et, TargetType))
                {
                    return e;
                }
            }
        }
        if (operand is AtomicSequenceConverter converter)
        {
            var it = operand.ItemType;
            if (th.IsSubType(it, BuiltInAtomicType.String) || th.IsSubType(it, BuiltInAtomicType.UntypedAtomic))
            {
                var e = converter.BaseExpression;
                var et = e.ItemType;
                if (et is IAtomicType && e.Cardinality == StaticProperty.ExactlyOne && th.IsSubType(et, TargetType))
                {
                    return e;
                }
            }
        }
        // if the operand can't be empty, set allowEmpty to false to provide more information for analysis
        if (!Value.Cardinality.AllowsZero(operand.Cardinality))
        {
            AllowsEmpty = false;
            ResetLocalStaticProperties();
        }
        if (operand is Literal)
        {
            return PreEvaluate();
        }
        return this;
    }

    /// <summary>Evaluates the cast of a literal now.</summary>
    /// <exception cref="XPathException">The cast fails.</exception>
    protected Expression PreEvaluate()
    {
        var literalOperand = ((Literal)BaseExpression).GroundedValue;
        if (literalOperand is AtomicValue atomic && Converter is not null)
        {
            var result = Converter.Convert(atomic);
            if (result is ValidationFailure err)
            {
                var code = err.ErrorCode ?? "FORG0001";
                throw new XPathException(err.Message, code, Location);
            }
            return Literal.MakeLiteral((AtomicValue)result, this);
        }
        if (literalOperand.Length == 0)
        {
            if (AllowsEmpty)
            {
                return BaseExpression;
            }
            throw new XPathException("Cast can never succeed: the operand must not be an empty sequence", "XPTY0004", Location)
            {
                IsTypeError = true,
            };
        }
        return this;
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality() =>
        AllowsEmpty && Value.Cardinality.AllowsZero(BaseExpression.Cardinality)
            ? StaticProperty.AllowsZeroOrOne
            : StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override IItemType ItemType => TargetType;

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) => TargetType.UType;

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties()
    {
        var p = base.ComputeSpecialProperties();
        if (ReferenceEquals(TargetType, BuiltInAtomicType.UntypedAtomic))
        {
            p &= ~StaticProperty.NotUntypedAtomic;
        }
        return p;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var c2 = new CastExpression(BaseExpression.Copy(rebindings), TargetType, AllowsEmpty)
        {
            Converter = Converter,
            IsOperandIsStringLiteral = IsOperandIsStringLiteral,
        };
        ExpressionTool.CopyLocationInfo(this, c2);
        c2.SetRetainedStaticContext(RetainedStaticContext);
        return c2;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => EvaluateMethod;

    /// <summary>Casts a value.</summary>
    /// <param name="value">The value, or null for an empty operand.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">The cast fails.</exception>
    public AtomicValue? DoCast(AtomicValue? value, IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (value is null)
        {
            if (AllowsEmpty)
            {
                return null;
            }
            throw new XPathException("Cast does not allow an empty sequence")
                .WithXPathContext(context)
                .WithLocation(Location)
                .WithErrorCode("XPTY0004");
        }
        var converter = Converter;
        if (converter is null)
        {
            var rules = context.Configuration.ConversionRules;
            converter = rules.GetConverter(value.PrimitiveType, TargetType);
            if (converter is null)
            {
                throw new XPathException("Casting from " + value.PrimitiveType + " to " + TargetType + " is not permitted")
                    .WithXPathContext(context)
                    .WithLocation(Location)
                    .WithErrorCode("XPTY0004");
            }
            if (TargetType.IsNamespaceSensitive)
            {
                converter = converter.SetNamespaceResolver(RetainedStaticContext);
            }
        }
        var result = converter.Convert(value);
        if (result is ValidationFailure err)
        {
            throw err.MakeException().MaybeWithErrorCode("FORG0001").MaybeWithLocation(Location);
        }
        return (AtomicValue)result;
    }

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => MakeElaborator().ElaborateForItem()(context);

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is CastExpression c &&
        BaseExpression.IsEqual(c.BaseExpression) &&
        ReferenceEquals(TargetType, c.TargetType) &&
        AllowsEmpty == c.AllowsEmpty;

    /// <inheritdoc/>
    protected override int ComputeHashCode() => base.ComputeHashCode() ^ TargetType.GetHashCode();

    /// <inheritdoc/>
    public override string ToString() => TargetType.EQName + "(" + BaseExpression + ")";

    /// <inheritdoc/>
    public override string ToShortString() => TargetType.DisplayName + "(" + BaseExpression.ToShortString() + ")";

    /// <inheritdoc/>
    public override string ExpressionName => "cast";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new CastExprElaborator();

    /// <summary>The elaborator for a <see cref="CastExpression"/>.</summary>
    public class CastExprElaborator : ItemElaborator
    {
        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var exp = (CastExpression)Expression;
            var argEval = exp.BaseExpression.MakeElaborator().ElaborateForItem();
            return context => exp.DoCast((AtomicValue?)argEval(context), context);
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output) => Export(output, "cast");
}
