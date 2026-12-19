// Ported from net/sf/saxon/expr/InstanceOfExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>An <c>instance of</c> expression: <c>expr instance of SequenceType</c>.</summary>
/// <remarks>The streaming hooks aren't ported.</remarks>
internal sealed class InstanceOfExpression : UnaryExpression
{
    private readonly IItemType _targetType;
    private readonly int _targetCardinality;

    /// <summary>Creates the expression.</summary>
    /// <param name="source">The expression whose value is tested.</param>
    /// <param name="target">The type it is tested against.</param>
    public InstanceOfExpression(Expression source, SequenceType target)
        : base(source)
    {
        if (target is null)
        {
            throw new ArgumentNullException(nameof(target));
        }
        _targetType = target.PrimaryType ?? throw new ArgumentException("Primary item type must not be null", nameof(target));
        _targetCardinality = target.Cardinality;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The base constructor asks for the role before the target type is set, so, as in the Java,
    /// the role is always <see cref="OperandRole.Inspect"/> for the operand the constructor makes.
    /// </remarks>
    protected override OperandRole OperandRole =>
        _targetType is DocumentNodeType ? OperandRole.Absorb : OperandRole.Inspect;

    /// <summary>The item type tested for.</summary>
    public IItemType RequiredItemType => _targetType;

    /// <summary>The cardinality tested for.</summary>
    public int RequiredCardinality => _targetCardinality;

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        Operand.TypeCheck(visitor, contextInfo);
        var operand = BaseExpression;
        if (operand is Literal)
        {
            var lit = Literal.MakeLiteral(EvaluateItem(visitor.StaticContext.MakeEarlyEvaluationContext())!, this);
            ExpressionTool.CopyLocationInfo(this, lit);
            return lit;
        }
        // See if we can get the answer by static analysis.
        if (Value.Cardinality.Subsumes(_targetCardinality, operand.Cardinality))
        {
            var th = visitor.Configuration.TypeHierarchy;
            var relation = th.Relationship(operand.ItemType, _targetType);
            if (relation == Affinity.SameType || relation == Affinity.SubsumedBy)
            {
                var lit = Literal.MakeLiteral(BooleanValue.True, this);
                ExpressionTool.CopyLocationInfo(this, lit);
                return lit;
            }
            if (relation == Affinity.Disjoint)
            {
                // if the item types are disjoint, the result might still be true if both sequences are empty
                if (!Value.Cardinality.AllowsZero(_targetCardinality) || !Value.Cardinality.AllowsZero(operand.Cardinality))
                {
                    var lit = Literal.MakeLiteral(BooleanValue.False, this);
                    ExpressionTool.CopyLocationInfo(this, lit);
                    return lit;
                }
            }
        }
        else if ((_targetCardinality & operand.Cardinality) == 0)
        {
            var lit = Literal.MakeLiteral(BooleanValue.False, this);
            ExpressionTool.CopyLocationInfo(this, lit);
            return lit;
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
        var e = base.Optimize(visitor, contextInfo);
        if (e != this)
        {
            return e;
        }
        if (Value.Cardinality.Subsumes(_targetCardinality, BaseExpression.Cardinality))
        {
            var th = visitor.Configuration.TypeHierarchy;
            var relation = th.Relationship(BaseExpression.ItemType, _targetType);
            if (relation == Affinity.SameType || relation == Affinity.SubsumedBy)
            {
                return Literal.MakeLiteral(BooleanValue.True, this);
            }
            if (relation == Affinity.Disjoint)
            {
                // if the item types are disjoint, the result might still be true if both sequences are empty
                if (!Value.Cardinality.AllowsZero(_targetCardinality) || !Value.Cardinality.AllowsZero(BaseExpression.Cardinality))
                {
                    return Literal.MakeLiteral(BooleanValue.False, this);
                }
            }
        }
        return this;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => EvaluateMethod;

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        base.EqualsExpression(other) &&
        ReferenceEquals(_targetType, ((InstanceOfExpression)other)._targetType) &&
        _targetCardinality == ((InstanceOfExpression)other)._targetCardinality;

    /// <inheritdoc/>
    protected override int ComputeHashCode() => base.ComputeHashCode() ^ _targetType.GetHashCode() ^ _targetCardinality;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new InstanceOfExpression(BaseExpression.Copy(rebindings),
            SequenceType.MakeSequenceType(_targetType, _targetCardinality));
        ExpressionTool.CopyLocationInfo(this, exp);
        return exp;
    }

    /// <inheritdoc/>
    public override IItemType ItemType => BuiltInAtomicType.Boolean;

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) => UType.Boolean;

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => BooleanValue.Get(EffectiveBooleanValue(context));

    /// <inheritdoc/>
    public override bool EffectiveBooleanValue(IXPathContext context) => MakeElaborator().ElaborateForBoolean()(context);

    /// <inheritdoc/>
    public override string ExpressionName => "instance";

    /// <inheritdoc/>
    public override string ToString() =>
        "(" + BaseExpression + " instance of " + _targetType + Value.Cardinality.GetOccurrenceIndicator(_targetCardinality) + ")";

    /// <inheritdoc/>
    public override string ToShortString() =>
        BaseExpression.ToShortString() + " instance of " + _targetType + Value.Cardinality.GetOccurrenceIndicator(_targetCardinality);

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new InstanceOfElaborator();

    /// <summary>The elaborator for an <c>instance of</c> expression.</summary>
    public class InstanceOfElaborator : BooleanElaborator
    {
        /// <inheritdoc/>
        public override BooleanEvaluator ElaborateForBoolean()
        {
            var exp = (InstanceOfExpression)Expression;
            var th = Configuration.TypeHierarchy;
            var arg = exp.BaseExpression;
            var requiredCardinality = exp.RequiredCardinality;
            var allowsMany = Value.Cardinality.AllowsMany(requiredCardinality);
            var allowsZero = Value.Cardinality.AllowsZero(requiredCardinality);
            var requiredType = exp.RequiredItemType;
            if (requiredCardinality == StaticProperty.ExactlyOne && !Value.Cardinality.AllowsMany(arg.Cardinality))
            {
                var itemEval = arg.MakeElaborator().ElaborateForItem();
                return context =>
                {
                    var item = itemEval(context);
                    return item is not null && requiredType.Matches(item);
                };
            }
            var argPull = arg.MakeElaborator().ElaborateForPull();
            var itemTypeOk = th.IsSubType(arg.ItemType, requiredType);
            return context =>
            {
                var iter = argPull(context);
                var count = 0;
                for (IItem? item; (item = iter.Next()) is not null;)
                {
                    count++;
                    if (!itemTypeOk && !requiredType.Matches(item))
                    {
                        iter.Dispose();
                        return false;
                    }
                    if (!allowsMany && count == 2)
                    {
                        iter.Dispose();
                        return false;
                    }
                }
                return allowsZero || count != 0;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("instance", this);
        output.EmitAttribute("of", SequenceType.MakeSequenceType(_targetType, _targetCardinality).ToAlphaCode());
        BaseExpression.Export(output);
        output.EndElement();
    }
}
