// Ported from net/sf/saxon/expr/compat/ArithmeticExpression10.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Compat;

/// <summary>
/// An arithmetic expression in XPath 1.0 compatibility mode: each operand is its first item,
/// converted to a number (an empty operand gives NaN), except dates, times and durations, which
/// keep their XPath 2.0 arithmetic.
/// </summary>
/// <remarks>Evaluation uses <see cref="ArithmeticExpression"/>'s elaborator, as in the Java.</remarks>
internal class ArithmeticExpression10 : ArithmeticExpression, ICallable
{
    /// <summary>Creates the expression.</summary>
    /// <param name="p0">The first operand.</param>
    /// <param name="op">The operator.</param>
    /// <param name="p1">The second operand.</param>
    public ArithmeticExpression10(Expression p0, OperatorSymbol op, Expression p1)
        : base(p0, op, p1)
    {
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        Lhs.TypeCheck(visitor, contextInfo);
        Rhs.TypeCheck(visitor, contextInfo);
        var config = visitor.Configuration;
        var th = config.TypeHierarchy;
        if (Literal.IsEmptySequence(LhsExpression) || Literal.IsEmptySequence(RhsExpression))
        {
            return Literal.MakeLiteral(DoubleValue.NaN, this);
        }
        var oldOp0 = LhsExpression;
        var oldOp1 = RhsExpression;
        var atomicType = SequenceType.OptionalAtomic;
        var tc = config.GetTypeChecker(true);
        var opName = Operator.ToDisplayString();
        RoleDiagnostic Role0() => new(RoleDiagnostic.BinaryExpr, opName, 0);
        LhsExpression = tc.StaticTypeCheck(LhsExpression, atomicType, Role0, visitor);
        RoleDiagnostic Role1() => new(RoleDiagnostic.BinaryExpr, opName, 1);
        RhsExpression = tc.StaticTypeCheck(RhsExpression, atomicType, Role1, visitor);

        var itemType0 = LhsExpression.ItemType;
        if (itemType0 is ErrorType)
        {
            return Literal.MakeLiteral(DoubleValue.NaN, this);
        }
        var type0 = (IAtomicType)itemType0.PrimitiveItemType;
        var itemType1 = RhsExpression.ItemType;
        if (itemType1 is ErrorType)
        {
            return Literal.MakeLiteral(DoubleValue.NaN, this);
        }
        var type1 = (IAtomicType)itemType1.PrimitiveItemType;

        // Integer +, - and * are done in integers, then converted to a double
        if (th.IsSubType(type0, BuiltInAtomicType.Integer) &&
            th.IsSubType(type1, BuiltInAtomicType.Integer) &&
            Operator is OperatorSymbol.Plus or OperatorSymbol.Minus or OperatorSymbol.Times)
        {
            var arith = new ArithmeticExpression(LhsExpression, Operator, RhsExpression);
            var n = SystemFunction.MakeCall("number", RetainedStaticContext, arith);
            return n.TypeCheck(visitor, contextInfo);
        }

        if (Calculator is null)
        {
            LhsExpression = CreateConversionCode(LhsExpression, config, type0);
        }
        type0 = (IAtomicType)LhsExpression.ItemType.PrimitiveItemType;
        if (Calculator is null)
        {
            RhsExpression = CreateConversionCode(RhsExpression, config, type1);
        }
        type1 = (IAtomicType)RhsExpression.ItemType.PrimitiveItemType;

        if (LhsExpression != oldOp0)
        {
            AdoptChildExpression(LhsExpression);
        }
        if (RhsExpression != oldOp1)
        {
            AdoptChildExpression(RhsExpression);
        }

        if (Operator == OperatorSymbol.Negate)
        {
            if (RhsExpression is Literal { GroundedValue: NumericValue nv })
            {
                return Literal.MakeLiteral(nv.Negate(), this);
            }
            var ne = new NegateExpression(RhsExpression) { IsBackwardsCompatible = true };
            return ne.TypeCheck(visitor, contextInfo);
        }

        // (The Java also tests for xs:numeric, whose primitive type here is xs:anyAtomicType.)
        var mustResolve = !(type0.Equals(BuiltInAtomicType.AnyAtomic) || type1.Equals(BuiltInAtomicType.AnyAtomic));
        Calculator = AssignCalculator(type0, type1, mustResolve);
        try
        {
            if (LhsExpression is Literal && RhsExpression is Literal)
            {
                return Literal.MakeLiteral(
                    EvaluateItem(visitor.StaticContext.MakeEarlyEvaluationContext())!.Materialize(), this);
            }
        }
        catch (XPathException)
        {
            // the error will be reported at run time, if the value is needed
        }
        return this;
    }

    private Calculator AssignCalculator(IAtomicType type0, IAtomicType type1, bool mustResolve) =>
        Calculator.GetCalculator(type0.Fingerprint, type1.Fingerprint, MapOpCode(Operator), mustResolve)
        ?? throw new XPathException("Arithmetic operator is not defined for arguments of types (" +
                                    type0.Description + ", " + type1.Description + ")")
            .WithLocation(Location)
            .WithErrorCode("XPTY0004");

    // Converts an operand to a number, unless it's a double, date, time or duration; where its
    // type isn't known, the conversion is decided at run time.
    private Expression CreateConversionCode(Expression operand, Configuration config, IAtomicType type)
    {
        var th = config.TypeHierarchy;
        if (Value.Cardinality.AllowsMany(operand.Cardinality))
        {
            var fie = FirstItemExpression.MakeFirstItemExpression(operand);
            ExpressionTool.CopyLocationInfo(this, fie);
            operand = fie;
        }
        if (th.IsSubType(type, BuiltInAtomicType.Double) ||
            th.IsSubType(type, BuiltInAtomicType.Date) ||
            th.IsSubType(type, BuiltInAtomicType.Time) ||
            th.IsSubType(type, BuiltInAtomicType.DateTime) ||
            th.IsSubType(type, BuiltInAtomicType.Duration))
        {
            return operand;
        }
        if (th.IsSubType(type, BuiltInAtomicType.Boolean) ||
            th.IsSubType(type, BuiltInAtomicType.String) ||
            th.IsSubType(type, BuiltInAtomicType.UntypedAtomic) ||
            th.IsSubType(type, BuiltInAtomicType.Float) ||
            th.IsSubType(type, BuiltInAtomicType.Decimal))
        {
            if (operand is Literal literal)
            {
                return Literal.MakeLiteral(Number_1.Convert((AtomicValue)literal.GroundedValue, config), this);
            }
            return SystemFunction.MakeCall("number", RetainedStaticContext, operand);
        }
        // The type isn't known: let $nn := operand return
        //   if ($nn instance of xs:double? or ... xs:boolean?) then number($nn) else $nn
        var let = new LetExpression
        {
            RequiredType = SequenceType.OptionalAtomic,
            VariableQName = new StructuredQName("nn", NamespaceUri.Saxon, "nn" + NextVariableNumber()),
        };
        let.Sequence = operand;
        Expression Is(BuiltInAtomicType t) => new InstanceOfExpression(new LocalVariableReference(let), t.ZeroOrOne());
        Expression condition = new OrExpression(Is(BuiltInAtomicType.Double), Is(BuiltInAtomicType.Decimal));
        condition = new OrExpression(condition, Is(BuiltInAtomicType.Float));
        condition = new OrExpression(condition, Is(BuiltInAtomicType.String));
        condition = new OrExpression(condition, Is(BuiltInAtomicType.UntypedAtomic));
        condition = new OrExpression(condition, Is(BuiltInAtomicType.Boolean));
        var fn = SystemFunction.MakeCall("number", RetainedStaticContext, new LocalVariableReference(let));
        var var2 = new LocalVariableReference(let);
        var2.SetStaticType(SequenceType.SingleAtomic, null, 0);
        let.Action = Choose.MakeConditional(condition, fn, var2);
        return let;
    }

    private static int NextVariableNumber() => System.Threading.Interlocked.Increment(ref _nextVariableNumber);

    // The Java names the variable by the let expression's hash code; any unique number will do.
    private static int _nextVariableNumber;

    /// <inheritdoc/>
    public override IItemType ItemType
    {
        get
        {
            if (Calculator is null)
            {
                return BuiltInAtomicType.AnyAtomic; // the type isn't known statically
            }
            var t1 = LhsExpression.ItemType;
            if (t1 is not IAtomicType)
            {
                t1 = t1.AtomizedItemType;
            }
            var t2 = RhsExpression.ItemType;
            if (t2 is not IAtomicType)
            {
                t2 = t2.AtomizedItemType;
            }
            return Calculator.GetResultType((IAtomicType)t1.PrimitiveItemType, (IAtomicType)t2.PrimitiveItemType);
        }
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var a2 = new ArithmeticExpression10(LhsExpression.Copy(rebindings), Operator, RhsExpression.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, a2);
        a2.Calculator = Calculator;
        return a2;
    }

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context)
    {
        var v1 = (AtomicValue?)LhsExpression.EvaluateItem(context);
        if (v1 is null)
        {
            return DoubleValue.NaN;
        }
        var v2 = (AtomicValue?)RhsExpression.EvaluateItem(context);
        if (v2 is null)
        {
            return DoubleValue.NaN;
        }
        var calc = Calculator ?? AssignCalculator(v1.PrimitiveType, v2.PrimitiveType, true);
        return calc.Compute(v1, v2, context);
    }

    /// <inheritdoc/>
    public ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var v1 = (AtomicValue?)arguments[0].Head();
        if (v1 is null)
        {
            return DoubleValue.NaN;
        }
        var v2 = (AtomicValue?)arguments[1].Head();
        if (v2 is null)
        {
            return DoubleValue.NaN;
        }
        var calc = Calculator ?? AssignCalculator(v1.PrimitiveType, v2.PrimitiveType, true);
        return calc.Compute(v1, v2, context);
    }

    /// <inheritdoc/>
    protected override string Tag => "arith10";

    /// <inheritdoc/>
    protected override void ExplainExtraAttributes(ExpressionPresenter output) => output.EmitAttribute("calc", Calculator!.Code);
}
