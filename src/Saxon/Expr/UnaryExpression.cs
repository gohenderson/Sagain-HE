// Ported from net/sf/saxon/expr/UnaryExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Type;

namespace Sagain.Expr;

/// <summary>An expression with one operand (its base expression).</summary>
internal abstract class UnaryExpression : Expression
{
    private readonly Operand _operand;

    /// <summary>Creates the expression, taking the operand's location.</summary>
    /// <param name="p0">The operand.</param>
    protected UnaryExpression(Expression p0)
    {
        _operand = new Operand(this, p0, OperandRole);
        ExpressionTool.CopyLocationInfo(p0, this);
    }

    /// <summary>The operand's expression.</summary>
    public Expression BaseExpression
    {
        get => _operand.ChildExpression;
        set => _operand.ChildExpression = value;
    }

    /// <summary>The operand.</summary>
    public Operand Operand => _operand;

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => _operand;

    /// <summary>
    /// The operand's role. (Called from the constructor, as in the Java, so it mustn't depend on
    /// the subclass's own fields.)
    /// </summary>
    protected abstract OperandRole OperandRole { get; }

    /// <summary>Type-checks the operand, then evaluates the expression now if the operand is a literal.</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">What is known about the context item.</param>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        _operand.TypeCheck(visitor, contextInfo);
        try
        {
            if (BaseExpression is Literal)
            {
                var e2 = Literal.MakeLiteral(
                    SequenceTool.ToGroundedValue(Iterate(visitor.StaticContext.MakeEarlyEvaluationContext())), this);
                ExpressionTool.CopyLocationInfo(this, e2);
                return e2;
            }
        }
#pragma warning disable CA1031 // As in the Java: if early evaluation fails for any reason, leave it until run time.
        catch (Exception)
#pragma warning restore CA1031
        {
            // Leave it until run time.
        }
        return this;
    }

    /// <summary>Optimizes the operand, then evaluates the expression now if the operand is a literal.</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">What is known about the context item.</param>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        _operand.Optimize(visitor, contextInfo);
        var baseExpression = BaseExpression;
        try
        {
            if (baseExpression is Literal)
            {
                return Literal.MakeLiteral(
                    SequenceTool.ToGroundedValue(Iterate(visitor.StaticContext.MakeEarlyEvaluationContext())), this);
            }
        }
        catch (Trans.XPathException)
        {
            // Leave it until run time.
        }
        return this;
    }

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() => BaseExpression.SpecialProperties;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => BaseExpression.Cardinality;

    /// <inheritdoc/>
    public override IItemType ItemType => BaseExpression.ItemType;

    /// <summary>Whether another expression is of the same class with an equal operand.</summary>
    /// <param name="other">The other expression.</param>
    protected override bool EqualsExpression(Expression other) =>
        other is not null && GetType() == other.GetType() &&
        BaseExpression.IsEqual(((UnaryExpression)other).BaseExpression);

    /// <inheritdoc/>
    protected override int ComputeHashCode() =>
        StringComparer.Ordinal.GetHashCode("UnaryExpression " + GetType().FullName) ^ BaseExpression.GetHashCode();

    /// <inheritdoc/>
    public override string ToString() => ExpressionName + "(" + BaseExpression + ")";

    /// <inheritdoc/>
    public override string ToShortString() => ExpressionName + "(" + BaseExpression.ToShortString() + ")";

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement(ExpressionName, this);
        EmitExtraAttributes(output);
        BaseExpression.Export(output);
        output.EndElement();
    }

    /// <summary>Writes any attributes a subclass adds to the exported element.</summary>
    /// <param name="output">The presenter.</param>
    protected virtual void EmitExtraAttributes(ExpressionPresenter output)
    {
    }
}
