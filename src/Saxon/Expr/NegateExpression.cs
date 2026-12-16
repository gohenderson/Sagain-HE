// Ported from net/sf/saxon/expr/NegateExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>A unary minus: <c>-x</c>.</summary>
internal class NegateExpression : UnaryExpression
{
    /// <summary>Creates the expression.</summary>
    /// <param name="base">The operand.</param>
    public NegateExpression(Expression @base)
        : base(@base)
    {
    }

    /// <summary>Whether XPath 1.0 compatibility mode applies (an empty operand gives NaN).</summary>
    public bool IsBackwardsCompatible { get; set; }

    /// <inheritdoc/>
    protected override OperandRole OperandRole => OperandRole.SingleAtomic;

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        Operand.TypeCheck(visitor, contextInfo);
        RoleDiagnostic Role() => new(RoleDiagnostic.UnaryExpr, "-", 0);
        var operand = visitor.Configuration.GetTypeChecker(IsBackwardsCompatible).StaticTypeCheck(
            BaseExpression, SequenceType.OptionalNumeric, Role, visitor);
        BaseExpression = operand;
        if (operand is Literal { GroundedValue: NumericValue v })
        {
            return Literal.MakeLiteral(v.Negate(), this);
        }
        return this;
    }

    /// <inheritdoc/>
    public override IItemType ItemType => BaseExpression.ItemType.PrimitiveItemType;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => BaseExpression.Cardinality & ~StaticProperty.AllowsMany;

    /// <inheritdoc/>
    public override int GetImplementationMethod() => EvaluateMethod;

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => MakeElaborator().ElaborateForItem()(context);

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new NegateExpression(BaseExpression.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, exp);
        return exp;
    }

    /// <inheritdoc/>
    public override string ExpressionName => "minus";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new NegateElaborator();

    /// <summary>The elaborator for a <see cref="NegateExpression"/>.</summary>
    public class NegateElaborator : ItemElaborator
    {
        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var exp = (NegateExpression)Expression;
            var argEval = exp.BaseExpression.MakeElaborator().ElaborateForItem();
            var maybeEmpty = Value.Cardinality.AllowsZero(exp.BaseExpression.Cardinality);
            if (!maybeEmpty)
            {
                return context => ((NumericValue)argEval(context)!).Negate();
            }
            if (exp.IsBackwardsCompatible)
            {
                return context => ((NumericValue?)argEval(context))?.Negate() ?? DoubleValue.NaN;
            }
            return context => ((NumericValue?)argEval(context))?.Negate();
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("minus", this);
        if (IsBackwardsCompatible)
        {
            output.EmitAttribute("vn", "1");
        }
        BaseExpression.Export(output);
        output.EndElement();
    }
}
