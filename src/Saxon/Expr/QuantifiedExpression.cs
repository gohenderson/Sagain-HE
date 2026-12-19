// Ported from net/sf/saxon/expr/QuantifiedExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>A quantified expression: <c>some $x in seq satisfies cond</c> or <c>every $x in seq satisfies cond</c>.</summary>
/// <remarks>
/// Not ported: XQuery Update checks and streaming (Saxon-EE).
/// </remarks>
internal class QuantifiedExpression : Assignation
{
    /// <summary>The quantifier.</summary>
    public enum Qualifier
    {
        /// <summary><c>some</c>.</summary>
        Some,

        /// <summary><c>every</c>.</summary>
        Every,
    }

    /// <summary>The quantifier.</summary>
    public Qualifier Operator { get; set; }

    /// <inheritdoc/>
    public override string ExpressionName => Operator == Qualifier.Some ? "some" : "every";

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.ExactlyOne;

    /// <summary>
    /// Type-checks the sequence (against the variable's type) and the condition (which must have
    /// an effective boolean value); a quantifier over the empty sequence is a constant.
    /// </summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">What is known about the context item.</param>
    /// <exception cref="XPathException">A static type error.</exception>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        SequenceOp.TypeCheck(visitor, contextInfo);
        if (Literal.IsEmptySequence(Sequence))
        {
            return Literal.MakeLiteral(BooleanValue.Get(Operator != Qualifier.Some), this);
        }

        // The order of items in the sequence doesn't matter.
        Sequence = Sequence.Unordered(false, false);

        var decl = RequiredType;
        if (decl.Cardinality == StaticProperty.AllowsZero)
        {
            throw new XPathException("Range variable will never satisfy the type empty-sequence()", "XPTY0004")
                .AsTypeError().WithLocation(Location);
        }
        var sequenceType = SequenceType.MakeZeroOrMore(decl.PrimaryType);
        RoleDiagnostic Role() => new(RoleDiagnostic.Variable, VariableQName.DisplayName, 0);
        if (visitor.StaticContext.XPathVersion < 40)
        {
            Sequence = TypeChecker.StrictTypeCheck(Sequence, sequenceType, Role, visitor.StaticContext);
        }
        else
        {
            var tc = visitor.Configuration.GetTypeChecker(false);
            Sequence = tc.StaticTypeCheck(Sequence, sequenceType, Role, visitor);
        }

        var actualItemType = Sequence.ItemType;
        RefineTypeInformation(actualItemType, StaticProperty.ExactlyOne, null, Sequence.SpecialProperties, this);

        ActionOp.TypeCheck(visitor, contextInfo);
        TypeChecker.EbvTypeCheck(Action, visitor);
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        SequenceOp.Optimize(visitor, contextInfo);
        ActionOp.Optimize(visitor, contextInfo);
        var ebv = BooleanFn.RewriteEffectiveBooleanValue(Action, visitor, contextInfo);
        if (ebv is not null)
        {
            Action = ebv;
            AdoptChildExpression(ebv);
        }
        if (ebv is not null && Literal.HasEffectiveBooleanValue(ebv, true))
        {
            // some $x satisfies true() => exists($x); every $x satisfies true() => true()
            if (Operator == Qualifier.Some)
            {
                return SystemFunction.MakeCall("exists", RetainedStaticContext!, Sequence);
            }
            var e2 = Literal.MakeLiteral(BooleanValue.True);
            ExpressionTool.CopyLocationInfo(this, e2);
            return e2;
        }
        if (ebv is not null && Literal.HasEffectiveBooleanValue(ebv, false))
        {
            // some $x satisfies false() => false(); every $x satisfies false() => empty($x)
            if (Operator == Qualifier.Some)
            {
                var e2 = Literal.MakeLiteral(BooleanValue.False);
                ExpressionTool.CopyLocationInfo(this, e2);
                return e2;
            }
            return SystemFunction.MakeCall("empty", RetainedStaticContext!, Sequence);
        }
        if (Sequence is Literal lit)
        {
            var len = lit.GroundedValue.Length;
            if (len == 0)
            {
                var e2 = Literal.MakeLiteral(BooleanValue.Get(Operator == Qualifier.Every));
                ExpressionTool.CopyLocationInfo(this, e2);
                return e2;
            }
            if (len == 1)
            {
                if (Action is VariableReference vr && ReferenceEquals(vr.Binding, this))
                {
                    return SystemFunction.MakeCall("boolean", RetainedStaticContext!, Sequence);
                }
                ReplaceVariable(Sequence);
                return Action;
            }
        }
        // (The Java then rewrites the expression for streaming, which isn't ported.)
        return this;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => EvaluateMethod;

    /// <inheritdoc/>
    public override bool IsUpdatingExpression => false;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        if (rebindings is null)
        {
            throw new ArgumentNullException(nameof(rebindings));
        }
        var qe = new QuantifiedExpression();
        ExpressionTool.CopyLocationInfo(this, qe);
        qe.Operator = Operator;
        qe.SetObjectName(ObjectName);
        qe.DeclaredType = DeclaredType;
        qe.Sequence = Sequence.Copy(rebindings);
        rebindings.Put(this, qe);
        var newAction = Action.Copy(rebindings);
        qe.Action = newAction;
        qe.LocalSlotNumber = LocalSlotNumber;
        return qe;
    }

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() => base.ComputeSpecialProperties() | StaticProperty.NoNodesNewlyCreated;

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => BooleanValue.Get(EffectiveBooleanValue(context));

    /// <summary>Whether some (or every) item of the sequence satisfies the condition.</summary>
    /// <param name="context">The dynamic context.</param>
    public override bool EffectiveBooleanValue(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var @base = Sequence.Iterate(context);
        var some = Operator == Qualifier.Some;
        var slot = LocalSlotNumber;
        for (var it = @base.Next(); it is not null; it = @base.Next())
        {
            context.SetLocalVariable(slot, it);
            if (some == Action.EffectiveBooleanValue(context))
            {
                @base.Dispose();
                return some;
            }
        }
        return !some;
    }

    /// <inheritdoc/>
    public override IItemType ItemType => BuiltInAtomicType.Boolean;

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) => UType.Boolean;

    /// <inheritdoc/>
    public override string ToString() =>
        (Operator == Qualifier.Some ? "some" : "every") + " $" + VariableEQName + " in " + Sequence +
        " satisfies " + ExpressionTool.Parenthesize(Action);

    /// <inheritdoc/>
    public override string ToShortString() =>
        ExpressionName + " $" + VariableName + " in " + Sequence.ToShortString() + " satisfies ...";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new QuantifiedExprElaborator();

    /// <summary>Evaluates a quantified expression, stopping at the first item that decides it.</summary>
    public class QuantifiedExprElaborator : BooleanElaborator
    {
        /// <inheritdoc/>
        public override BooleanEvaluator ElaborateForBoolean()
        {
            var expr = (QuantifiedExpression)Expression;
            var selectEval = expr.Sequence.MakeElaborator().ElaborateForPull();
            var satisfiesEval = expr.Action.MakeElaborator().ElaborateForBoolean();
            var some = expr.Operator == Qualifier.Some;
            var slot = expr.LocalSlotNumber;
            return context =>
            {
                var @base = selectEval(context);
                for (var it = @base.Next(); it is not null; it = @base.Next())
                {
                    context.SetLocalVariable(slot, it);
                    if (some == satisfiesEval(context))
                    {
                        @base.Dispose();
                        return some;
                    }
                }
                return !some;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement(ExpressionName, this);
        output.EmitAttribute("var", VariableQName);
        output.EmitAttribute("slot", LocalSlotNumber);
        Sequence.Export(output);
        Action.Export(output);
        output.EndElement();
    }
}
