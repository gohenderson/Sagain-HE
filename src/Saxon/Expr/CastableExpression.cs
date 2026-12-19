// Ported from net/sf/saxon/expr/CastableExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Ma.Arrays;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>A <c>castable as</c> expression: whether a cast would succeed.</summary>
/// <remarks>
/// An array that reaches the evaluator unatomized gives false, as in the Java.
/// As in the Java, nothing sets <see cref="CastingExpression.Converter"/> before
/// <c>PreEvaluate</c>, so <c>'12' castable as xs:integer</c> is left until run time; only an empty
/// or longer literal operand is answered when the expression is compiled.
/// </remarks>
internal sealed class CastableExpression : CastingExpression
{
    /// <summary>Creates the expression.</summary>
    /// <param name="source">The operand.</param>
    /// <param name="target">The target type.</param>
    /// <param name="allowEmpty">Whether an empty operand is allowed.</param>
    public CastableExpression(Expression source, IAtomicType target, bool allowEmpty)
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
        var atomicType = SequenceType.AtomicSequence;
        var config = visitor.Configuration;
        static RoleDiagnostic Role() => new(RoleDiagnostic.TypeOp, "castable as", 0);
        var tc = config.GetTypeChecker(false);
        var operand = tc.StaticTypeCheck(BaseExpression, atomicType, Role, visitor);
        BaseExpression = operand;
        if (operand is Literal)
        {
            return PreEvaluate();
        }
        return this;
    }

    private Expression PreEvaluate()
    {
        var literalOperand = ((Literal)BaseExpression).GroundedValue;
        if (literalOperand is AtomicValue atomic && Converter is not null)
        {
            var result = Converter.Convert(atomic);
            return Literal.MakeLiteral(BooleanValue.Get(result is not ValidationFailure), this);
        }
        var length = literalOperand.Length;
        if (length == 0)
        {
            return Literal.MakeLiteral(BooleanValue.Get(AllowsEmpty), this);
        }
        if (length > 1)
        {
            return Literal.MakeLiteral(BooleanValue.False, this);
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        OptimizeChildren(visitor, contextInfo);
        if (BaseExpression is Literal)
        {
            return PreEvaluate();
        }
        return this;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => EvaluateMethod;

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is CastableExpression c &&
        BaseExpression.IsEqual(c.BaseExpression) &&
        ReferenceEquals(TargetType, c.TargetType) &&
        AllowsEmpty == c.AllowsEmpty;

    /// <inheritdoc/>
    protected override int ComputeHashCode() => base.ComputeHashCode() ^ 0x5555;

    /// <inheritdoc/>
    public override IItemType ItemType => BuiltInAtomicType.Boolean;

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) => UType.Boolean;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var ce = new CastableExpression(BaseExpression.Copy(rebindings), TargetType, AllowsEmpty)
        {
            Converter = Converter,
        };
        ExpressionTool.CopyLocationInfo(this, ce);
        ce.SetRetainedStaticContext(RetainedStaticContext);
        return ce;
    }

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => BooleanValue.Get(EffectiveBooleanValue(context));

    /// <inheritdoc/>
    public override bool EffectiveBooleanValue(IXPathContext context) => MakeElaborator().ElaborateForBoolean()(context);

    private bool IsCastable(AtomicValue value, IAtomicType targetType, IXPathContext context)
    {
        var converter = Converter;
        if (converter is null)
        {
            converter = context.Configuration.ConversionRules.GetConverter(value.PrimitiveType, targetType);
            if (converter is null)
            {
                return false;
            }
            if (converter.IsAlwaysSuccessful)
            {
                return true;
            }
            if (TargetType.IsNamespaceSensitive)
            {
                converter = converter.SetNamespaceResolver(RetainedStaticContext);
            }
        }
        return converter.Convert(value) is not ValidationFailure;
    }

    /// <inheritdoc/>
    public override string ExpressionName => "castable";

    /// <inheritdoc/>
    public override string ToString() => BaseExpression + " castable as " + TargetType.EQName;

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new CastableExpressionElaborator();

    private sealed class CastableExpressionElaborator : BooleanElaborator
    {
        public override BooleanEvaluator ElaborateForBoolean()
        {
            var expr = (CastableExpression)Expression;
            var argPull = expr.BaseExpression.MakeElaborator().ElaborateForPull();
            return context =>
            {
                // This method does its own atomization so that it can distinguish between atomization
                // failures and casting failures
                var count = 0;
                var iter = argPull(context);
                for (IItem? item; (item = iter.Next()) is not null;)
                {
                    if (item is INodeInfo)
                    {
                        var atomizedValue = item.Atomize();
                        var length = SequenceTool.GetLength(atomizedValue);
                        count += length;
                        if (count > 1)
                        {
                            return false;
                        }
                        if (length != 0)
                        {
                            var av = atomizedValue.Head()!;
                            if (!expr.IsCastable(av, expr.TargetType, context))
                            {
                                return false;
                            }
                        }
                    }
                    else if (item is AtomicValue av)
                    {
                        count++;
                        if (count > 1)
                        {
                            return false;
                        }
                        if (!expr.IsCastable(av, expr.TargetType, context))
                        {
                            return false;
                        }
                    }
                    else if (item is ArrayItem)
                    {
                        return false;
                    }
                    else
                    {
                        throw new XPathException("Input to cast cannot be atomized", "XPTY0004");
                    }
                }
                return count != 0 || expr.AllowsEmpty;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output) => Export(output, "castable");
}
