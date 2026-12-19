// Ported from net/sf/saxon/expr/IsLastExpression.java (Saxon-HE 13.1).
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

/// <summary>
/// Whether the context item is (or isn't) the last in the sequence being processed: what
/// <c>position() = last()</c> (or <c>position() != last()</c>) becomes.
/// </summary>
/// <remarks>Not ported: streaming.</remarks>
internal sealed class IsLastExpression : Expression
{
    /// <summary>Creates the expression.</summary>
    /// <param name="condition">True to test that the context item is the last, false that it isn't.</param>
    public IsLastExpression(bool condition)
    {
        Condition = condition;
    }

    /// <summary>True if this tests that the context item is the last, false if it tests that it isn't.</summary>
    public bool Condition { get; }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo) => this;

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo) => this;

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() => base.ComputeSpecialProperties() | StaticProperty.NoNodesNewlyCreated;

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) =>
        BooleanValue.Get(Condition == (context ?? throw new ArgumentNullException(nameof(context))).IsAtLast());

    /// <inheritdoc/>
    public override bool EffectiveBooleanValue(IXPathContext context) =>
        Condition == (context ?? throw new ArgumentNullException(nameof(context))).IsAtLast();

    /// <inheritdoc/>
    public override IItemType ItemType => BuiltInAtomicType.Boolean;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override int IntrinsicDependencies => StaticProperty.DependsOnPosition | StaticProperty.DependsOnLast;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new IsLastExpression(Condition);
        ExpressionTool.CopyLocationInfo(this, exp);
        return exp;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => EvaluateMethod;

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) => other is IsLastExpression ile && ile.Condition == Condition;

    /// <inheritdoc/>
    protected override int ComputeHashCode() => Condition ? 0x236b91a0 : 0x396b92a0;

    /// <inheritdoc/>
    public override string ExpressionName => "isLast";

    /// <inheritdoc/>
    public override string ToString() => Condition ? "isLast()" : "isNotLast()";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new IsLastElaborator();

    /// <summary>The elaborator for an <see cref="IsLastExpression"/>.</summary>
    public class IsLastElaborator : BooleanElaborator
    {
        /// <inheritdoc/>
        public override BooleanEvaluator ElaborateForBoolean()
        {
            var expr = (IsLastExpression)Expression;
            if (expr.Condition)
            {
                return context => context.IsAtLast();
            }
            return context => !context.IsAtLast();
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("isLast", this);
        output.EmitAttribute("test", Condition ? "1" : "0");
        output.EndElement();
    }
}
