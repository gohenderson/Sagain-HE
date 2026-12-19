// Ported from net/sf/saxon/expr/ArithmeticExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// An arithmetic expression: <c>+</c>, <c>-</c>, <c>*</c>, <c>div</c>, <c>idiv</c> or
/// <c>mod</c>. XPath 1.0 compatibility mode isn't handled here.
/// </summary>
/// <remarks>
/// <see cref="ItemType"/> is an <see cref="IItemType"/>, not the Java's <c>PlainType</c>, because
/// the stand-in for <c>xs:numeric</c> (<see cref="NumericType"/>) is a choice type. Export isn't
/// ported.
/// </remarks>
internal class ArithmeticExpression : BinaryExpression
{
    private IItemType? _itemType;

    /// <summary>Creates the expression.</summary>
    /// <param name="p0">The first operand.</param>
    /// <param name="op">The operator, such as <see cref="OperatorSymbol.Plus"/>.</param>
    /// <param name="p1">The second operand.</param>
    public ArithmeticExpression(Expression p0, OperatorSymbol op, Expression p1)
        : base(p0, op, p1)
    {
    }

    /// <inheritdoc/>
    public override string ExpressionName => "arithmetic";

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() => base.ComputeSpecialProperties() | StaticProperty.NotUntypedAtomic;

    /// <summary>The calculator that does the arithmetic (null until type checking).</summary>
    public Calculator? Calculator { get; set; }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        ResetLocalStaticProperties();
        Lhs.TypeCheck(visitor, contextInfo);
        Rhs.TypeCheck(visitor, contextInfo);

        var config = visitor.Configuration;
        var th = config.TypeHierarchy;
        var tc = config.GetTypeChecker(false);

        var oldOp0 = LhsExpression;
        var oldOp1 = RhsExpression;

        var atomicType = SequenceType.OptionalAtomic;
        var opName = Operator.ToDisplayString();

        RoleDiagnostic Role0() => new(RoleDiagnostic.BinaryExpr, opName, 0);
        LhsExpression = tc.StaticTypeCheck(LhsExpression, atomicType, Role0, visitor);
        var itemType0 = LhsExpression.ItemType;
        if (itemType0 is ErrorType)
        {
            return LhsExpression;
        }
        var type0 = (IAtomicType)itemType0.PrimitiveItemType;
        if (type0.Fingerprint == StandardNames.XsUntypedAtomic)
        {
            LhsExpression = UntypedSequenceConverter.MakeUntypedSequenceConverter(config, LhsExpression, BuiltInAtomicType.Double);
            type0 = BuiltInAtomicType.Double;
        }
        else if ((LhsExpression.SpecialProperties & StaticProperty.NotUntypedAtomic) == 0 &&
                 th.Relationship(type0, BuiltInAtomicType.UntypedAtomic) != Affinity.Disjoint)
        {
            LhsExpression = UntypedSequenceConverter.MakeUntypedSequenceConverter(config, LhsExpression, BuiltInAtomicType.Double);
            type0 = (IAtomicType)LhsExpression.ItemType.PrimitiveItemType;
        }

        RoleDiagnostic Role1() => new(RoleDiagnostic.BinaryExpr, opName, 1);
        RhsExpression = tc.StaticTypeCheck(RhsExpression, atomicType, Role1, visitor);
        var itemType1 = RhsExpression.ItemType;
        if (itemType1 is ErrorType)
        {
            return RhsExpression;
        }
        var type1 = (IAtomicType)itemType1.PrimitiveItemType;
        if (type1.Fingerprint == StandardNames.XsUntypedAtomic)
        {
            RhsExpression = UntypedSequenceConverter.MakeUntypedSequenceConverter(config, RhsExpression, BuiltInAtomicType.Double);
            type1 = BuiltInAtomicType.Double;
        }
        else if ((RhsExpression.SpecialProperties & StaticProperty.NotUntypedAtomic) == 0 &&
                 th.Relationship(type1, BuiltInAtomicType.UntypedAtomic) != Affinity.Disjoint)
        {
            RhsExpression = UntypedSequenceConverter.MakeUntypedSequenceConverter(config, RhsExpression, BuiltInAtomicType.Double);
            type1 = (IAtomicType)RhsExpression.ItemType.PrimitiveItemType;
        }

        if (itemType0.UType.Union(itemType1.UType).Overlaps(UType.Extension))
        {
            throw new XPathException("Arithmetic operators are not defined for external objects")
                .WithLocation(Location).WithErrorCode("XPTY0004");
        }

        if (LhsExpression != oldOp0)
        {
            AdoptChildExpression(LhsExpression);
        }
        if (RhsExpression != oldOp1)
        {
            AdoptChildExpression(RhsExpression);
        }

        if (Literal.IsEmptySequence(LhsExpression) || Literal.IsEmptySequence(RhsExpression))
        {
            return Literal.MakeEmptySequence();
        }

        if (Operator == OperatorSymbol.Negate)
        {
            if (RhsExpression is Literal { GroundedValue: NumericValue nv })
            {
                return Literal.MakeLiteral(nv.Negate(), this);
            }
            var ne = new NegateExpression(RhsExpression) { IsBackwardsCompatible = false };
            return ne.TypeCheck(visitor, contextInfo);
        }

        // Get a calculator. If the types aren't yet known, an "ANY" calculator defers the decision,
        // but only if one of the operand types is xs:anyAtomicType (or, in the Java, xs:numeric,
        // whose primitive type here is xs:anyAtomicType: see NumericType).
        var mustResolve = !(type0.Equals(BuiltInAtomicType.AnyAtomic) || type1.Equals(BuiltInAtomicType.AnyAtomic));

        Calculator = Calculator.GetCalculator(type0.Fingerprint, type1.Fingerprint, MapOpCode(Operator), mustResolve);

        if (Calculator is null)
        {
            throw new XPathException("Arithmetic operator is not defined for arguments of types (" +
                                     type0.Description + ", " + type1.Description + ")")
                .WithLocation(Location).AsTypeError().WithErrorCode("XPTY0004");
        }

        // If the calculator is going to promote arguments to xs:double, promote any literal arguments now.
        if (Calculator is Calculator.IDoubleOpDouble)
        {
            if (LhsExpression is Literal { GroundedValue: NumericValue v0 } && !type0.Equals(BuiltInAtomicType.Double))
            {
                LhsExpression = Literal.MakeLiteral(new DoubleValue(v0.ToDouble()), this);
            }
            if (RhsExpression is Literal { GroundedValue: NumericValue v1 } && !type1.Equals(BuiltInAtomicType.Double))
            {
                RhsExpression = Literal.MakeLiteral(new DoubleValue(v1.ToDouble()), this);
            }
        }

        try
        {
            if (LhsExpression is Literal && RhsExpression is Literal)
            {
                // As in the Java, an empty result isn't expected here.
                return Literal.MakeLiteral(EvaluateItem(visitor.StaticContext.MakeEarlyEvaluationContext())!.Materialize(), this);
            }
        }
        catch (XPathException)
        {
            // if early evaluation fails, suppress the error: the value might not be needed at
            // run time, or it might depend on context such as the implicit timezone
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var ae = new ArithmeticExpression(LhsExpression.Copy(rebindings), Operator, RhsExpression.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, ae);
        ae.Calculator = Calculator;
        return ae;
    }

    /// <summary>Applies arithmetic to two values.</summary>
    /// <param name="value0">The first value.</param>
    /// <param name="op">The operator, as a <see cref="Expr.Calculator"/> code such as <see cref="Calculator.PlusOp"/>.</param>
    /// <param name="value1">The second value.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">A dynamic error.</exception>
    public static AtomicValue Compute(AtomicValue value0, int op, AtomicValue value1, IXPathContext context)
    {
        if (value0 is null)
        {
            throw new ArgumentNullException(nameof(value0));
        }
        if (value1 is null)
        {
            throw new ArgumentNullException(nameof(value1));
        }
        var p0 = value0.PrimitiveType.Fingerprint;
        var p1 = value1.PrimitiveType.Fingerprint;
        var calculator = Calculator.GetCalculator(p0, p1, op, false)!;
        return calculator.Compute(value0, value1, context);
    }

    /// <summary>Maps an operator symbol to a <see cref="Expr.Calculator"/> operator code.</summary>
    /// <param name="op">The operator symbol, such as <see cref="OperatorSymbol.Plus"/>.</param>
    public static int MapOpCode(OperatorSymbol op) => op switch
    {
        OperatorSymbol.Plus => Calculator.PlusOp,
        OperatorSymbol.Minus or OperatorSymbol.Negate => Calculator.MinusOp,
        OperatorSymbol.Times => Calculator.TimesOp,
        OperatorSymbol.Div => Calculator.DivOp,
        OperatorSymbol.IDiv => Calculator.IdivOp,
        OperatorSymbol.Mod => Calculator.ModOp,
        _ => throw new ArgumentException("Not an arithmetic operator", nameof(op)),
    };

    /// <inheritdoc/>
    public override IItemType ItemType
    {
        get
        {
            if (_itemType is not null)
            {
                return _itemType;
            }
            if (Calculator is null)
            {
                return BuiltInAtomicType.AnyAtomic; // type is not known statically
            }
            IItemType t1 = LhsExpression.ItemType;
            if (t1 is not IAtomicType)
            {
                t1 = t1.AtomizedItemType;
            }
            IItemType t2 = RhsExpression.ItemType;
            if (t2 is not IAtomicType)
            {
                t2 = t2.AtomizedItemType;
            }
            IItemType resultType = Calculator.GetResultType((IAtomicType)t1.PrimitiveItemType, (IAtomicType)t2.PrimitiveItemType);
            if (resultType.Equals(BuiltInAtomicType.AnyAtomic) &&
                Operator is OperatorSymbol.Plus or OperatorSymbol.Minus &&
                (NumericType.IsNumericType(t2) || NumericType.IsNumericType(t1)))
            {
                // Given X+1 where X's type is unknown, the result is still numeric (not so for X*2,
                // which could be a duration).
                resultType = NumericType.Instance;
            }
            return _itemType = resultType;
        }
    }

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType)
    {
        // The rationale for this is in the XSLT 3.0 spec
        if (ParentExpression is FilterExpression f && f.Filter == this)
        {
            return UType.Numeric;
        }
        return Operator == OperatorSymbol.Negate ? UType.Numeric : UType.AnyAtomic;
    }

    /// <inheritdoc/>
    public override void ResetLocalStaticProperties()
    {
        base.ResetLocalStaticProperties();
        _itemType = null;
    }

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => MakeElaborator().ElaborateForItem()(context);

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new ArithmeticElaborator();

    /// <summary>The elaborator for an <see cref="ArithmeticExpression"/>.</summary>
    public class ArithmeticElaborator : ItemElaborator
    {
        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var exp = (ArithmeticExpression)Expression;
            var arg0Eval = exp.LhsExpression.MakeElaborator().ElaborateForItem();
            var arg1Eval = exp.RhsExpression.MakeElaborator().ElaborateForItem();
            // Allow the null checks to be skipped if not needed
            var nullable0 = Value.Cardinality.AllowsZero(exp.LhsExpression.Cardinality);
            var nullable1 = Value.Cardinality.AllowsZero(exp.RhsExpression.Cardinality);
            var calc = exp.Calculator!;
            if (nullable0 || nullable1)
            {
                return context =>
                {
                    var v0 = (AtomicValue?)arg0Eval(context);
                    if (v0 is null)
                    {
                        return null;
                    }
                    var v1 = (AtomicValue?)arg1Eval(context);
                    if (v1 is null)
                    {
                        return null;
                    }
                    try
                    {
                        return calc.Compute(v0, v1, context);
                    }
                    catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(exp.Location).MaybeWithContext(context)))
                    {
                        throw;
                    }
                };
            }
            if (calc is Calculator.DoublePlusDouble && exp.RhsExpression is Literal { GroundedValue: NumericValue addendValue })
            {
                // Fast path for common case such as $x + 1
                var addend = addendValue.ToDouble();
                return context => new DoubleValue(((NumericValue)arg0Eval(context)!).ToDouble() + addend);
            }
            return context =>
            {
                var v0 = (AtomicValue)arg0Eval(context)!;
                var v1 = (AtomicValue)arg1Eval(context)!;
                try
                {
                    return calc.Compute(v0, v1, context);
                }
                catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(exp.Location).MaybeWithContext(context)))
                {
                    throw;
                }
            };
        }
    }

    /// <inheritdoc/>
    protected override string Tag => "arith";

    /// <inheritdoc/>
    protected override void ExplainExtraAttributes(ExpressionPresenter output)
    {
        if (Calculator is not null)
        {
            // may be null during optimizer tracing
            output.EmitAttribute("calc", Calculator.Code);
        }
    }
}
