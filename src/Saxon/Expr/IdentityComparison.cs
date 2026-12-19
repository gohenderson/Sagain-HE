// Ported from net/sf/saxon/expr/IdentityComparison.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Om;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// A node comparison: <c>is</c>, <c>&lt;&lt;</c> or <c>&gt;&gt;</c> (and XPath 4.0's
/// <c>is-not</c>, <c>precedes-or-is</c> and <c>follows-or-is</c>).
/// </summary>
/// <remarks>
/// The Java's elaborator writes out a separate lambda for each operator; the port shares one
/// test per operator, which behaves the same.
/// </remarks>
internal sealed class IdentityComparison : BinaryExpression
{
    /// <summary>Creates the comparison.</summary>
    /// <param name="p1">The first operand.</param>
    /// <param name="op">The operator, such as <see cref="OperatorSymbol.Is"/>.</param>
    /// <param name="p2">The second operand.</param>
    public IdentityComparison(Expression p1, OperatorSymbol op, Expression p2)
        : base(p1, op, p2)
    {
    }

    /// <summary>
    /// Whether the comparison emulates <c>generate-id(A) = generate-id(B)</c>, which is true
    /// when both operands are empty.
    /// </summary>
    public bool IsGenerateIdEmulation { get; set; }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        Lhs.TypeCheck(visitor, contextInfo);
        Rhs.TypeCheck(visitor, contextInfo);
        if (!IsGenerateIdEmulation &&
            (Literal.IsEmptySequence(LhsExpression) || Literal.IsEmptySequence(RhsExpression)))
        {
            return Literal.MakeEmptySequence();
        }
        var opName = Operator.ToDisplayString();
        RoleDiagnostic Role0() => new(RoleDiagnostic.BinaryExpr, opName, 0);
        var tc = visitor.Configuration.GetTypeChecker(false);
        LhsExpression = tc.StaticTypeCheck(LhsExpression, SequenceType.OptionalGNode, Role0, visitor);
        RoleDiagnostic Role1() => new(RoleDiagnostic.BinaryExpr, opName, 1);
        RhsExpression = tc.StaticTypeCheck(RhsExpression, SequenceType.OptionalGNode, Role1, visitor);
        if (!Value.Cardinality.AllowsZero(LhsExpression.Cardinality) && !Value.Cardinality.AllowsZero(RhsExpression.Cardinality))
        {
            IsGenerateIdEmulation = false;
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        var r = base.Optimize(visitor, contextInfo);
        if (r != this && !IsGenerateIdEmulation &&
            (Literal.IsEmptySequence(LhsExpression) || Literal.IsEmptySequence(RhsExpression)))
        {
            return Literal.MakeEmptySequence();
        }
        return r;
    }

    /// <inheritdoc/>
    protected override OperandRole GetOperandRole(int arg) => OperandRole.Inspect;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var ic = new IdentityComparison(LhsExpression.Copy(rebindings), Operator, RhsExpression.Copy(rebindings))
        {
            IsGenerateIdEmulation = IsGenerateIdEmulation,
        };
        ExpressionTool.CopyLocationInfo(this, ic);
        return ic;
    }

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context)
    {
        var node0 = GetNode(LhsExpression, context);
        if (node0 is null)
        {
            return IsGenerateIdEmulation ? BooleanValue.Get(GetNode(RhsExpression, context) is null) : null;
        }
        var node1 = GetNode(RhsExpression, context);
        if (node1 is null)
        {
            return IsGenerateIdEmulation ? BooleanValue.False : null;
        }
        return BooleanValue.Get(CompareIdentity(Operator, node0, node1));
    }

    /// <inheritdoc/>
    public override bool EffectiveBooleanValue(IXPathContext context)
    {
        var node0 = GetNode(LhsExpression, context);
        if (node0 is null)
        {
            return IsGenerateIdEmulation && GetNode(RhsExpression, context) is null;
        }
        var node1 = GetNode(RhsExpression, context);
        return node1 is not null && CompareIdentity(Operator, node0, node1);
    }

    private static bool CompareIdentity(OperatorSymbol op, IGNode node0, IGNode node1) => op switch
    {
        OperatorSymbol.Is => node0.Equals(node1),
        OperatorSymbol.IsNot => !node0.Equals(node1),
        OperatorSymbol.Precedes => GlobalOrderComparer.Instance.Compare(node0, node1) < 0,
        OperatorSymbol.Follows => GlobalOrderComparer.Instance.Compare(node0, node1) > 0,
        OperatorSymbol.PrecedesOrIs => GlobalOrderComparer.Instance.Compare(node0, node1) <= 0,
        OperatorSymbol.FollowsOrIs => GlobalOrderComparer.Instance.Compare(node0, node1) >= 0,
        _ => throw new NotSupportedException("Unknown node identity test"),
    };

    private static IGNode? GetNode(Expression exp, IXPathContext c) => (IGNode?)exp.EvaluateItem(c);

    /// <inheritdoc/>
    public override IItemType ItemType => BuiltInAtomicType.Boolean;

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) => UType.Boolean;

    /// <inheritdoc/>
    public override string ExpressionName => "nodeComparison";

    /// <inheritdoc/>
    protected override string DisplayOperator => IsGenerateIdEmulation ? "is-g" : base.DisplayOperator;

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new IdentityComparisonElaborator();

    /// <summary>The elaborator for an <see cref="IdentityComparison"/>.</summary>
    public class IdentityComparisonElaborator : ItemElaborator
    {
        /// <inheritdoc/>
        public override BooleanEvaluator ElaborateForBoolean()
        {
            var exp = (IdentityComparison)Expression;
            var p0 = exp.LhsExpression.MakeElaborator().ElaborateForItem();
            var p1 = exp.RhsExpression.MakeElaborator().ElaborateForItem();
            var nullable = Value.Cardinality.AllowsZero(exp.LhsExpression.Cardinality) ||
                           Value.Cardinality.AllowsZero(exp.RhsExpression.Cardinality);
            var op = exp.Operator;
            if (op is not (OperatorSymbol.Is or OperatorSymbol.IsNot or OperatorSymbol.Precedes or OperatorSymbol.Follows
                or OperatorSymbol.PrecedesOrIs or OperatorSymbol.FollowsOrIs))
            {
                throw new InvalidOperationException();
            }
            if (op == OperatorSymbol.Is && nullable && exp.IsGenerateIdEmulation)
            {
                return context =>
                {
                    var v0 = (IGNode?)p0(context);
                    var v1 = (IGNode?)p1(context);
                    return v0 is null ? v1 is null : v0.Equals(v1);
                };
            }
            if (op is OperatorSymbol.Is or OperatorSymbol.IsNot && !nullable)
            {
                return context => CompareIdentity(op, (IGNode)p0(context)!, (IGNode)p1(context)!);
            }
            return context =>
            {
                var v0 = (IGNode?)p0(context);
                var v1 = (IGNode?)p1(context);
                return v0 is not null && v1 is not null && CompareIdentity(op, v0, v1);
            };
        }

        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var exp = (IdentityComparison)Expression;
            var p0 = exp.LhsExpression.MakeElaborator().ElaborateForItem();
            var p1 = exp.RhsExpression.MakeElaborator().ElaborateForItem();
            var nullable = Value.Cardinality.AllowsZero(exp.LhsExpression.Cardinality) ||
                           Value.Cardinality.AllowsZero(exp.RhsExpression.Cardinality);
            var op = exp.Operator;
            if (op is not (OperatorSymbol.Is or OperatorSymbol.IsNot or OperatorSymbol.Precedes or OperatorSymbol.Follows
                or OperatorSymbol.PrecedesOrIs or OperatorSymbol.FollowsOrIs))
            {
                throw new InvalidOperationException();
            }
            if (op == OperatorSymbol.Is && nullable && exp.IsGenerateIdEmulation)
            {
                return context =>
                {
                    var v0 = (IGNode?)p0(context);
                    var v1 = (IGNode?)p1(context);
                    if (v0 is null)
                    {
                        return BooleanValue.Get(v1 is null);
                    }
                    return v1 is null ? BooleanValue.False : BooleanValue.Get(v0.Equals(v1));
                };
            }
            if (op is OperatorSymbol.Is or OperatorSymbol.IsNot && !nullable)
            {
                return context => BooleanValue.Get(CompareIdentity(op, (IGNode)p0(context)!, (IGNode)p1(context)!));
            }
            return context =>
            {
                var v0 = (IGNode?)p0(context);
                if (v0 is null)
                {
                    return null;
                }
                var v1 = (IGNode?)p1(context);
                return v1 is null ? null : BooleanValue.Get(CompareIdentity(op, v0, v1));
            };
        }
    }

    /// <inheritdoc/>
    protected override string Tag => Operator switch
    {
        OperatorSymbol.Is => "is",
        OperatorSymbol.IsNot => "is-not",
        OperatorSymbol.Precedes => "precedes",
        OperatorSymbol.Follows => "follows",
        OperatorSymbol.PrecedesOrIs => "precedes-or-is",
        OperatorSymbol.FollowsOrIs => "follows-or-is",
        _ => "?",
    };
}
