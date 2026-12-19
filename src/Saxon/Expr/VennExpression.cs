// Ported from net/sf/saxon/expr/VennExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// A node sequence that is the union, intersection or difference of two others: <c>A | B</c>,
/// <c>A intersect B</c> or <c>A except B</c>.
/// </summary>
internal class VennExpression : BinaryExpression
{
    /// <summary>Creates the expression.</summary>
    /// <param name="p1">The left-hand operand.</param>
    /// <param name="op"><see cref="OperatorSymbol.Union"/>, <see cref="OperatorSymbol.Intersect"/> or <see cref="OperatorSymbol.Except"/>.</param>
    /// <param name="p2">The right-hand operand.</param>
    public VennExpression(Expression p1, OperatorSymbol op, Expression p2)
        : base(p1, op, p2)
    {
    }

    /// <inheritdoc/>
    public override Expression Simplify()
    {
        // Force both operands into document order; the sort is optimized away when it isn't needed.
        if (LhsExpression is not DocumentSorter)
        {
            LhsExpression = new DocumentSorter(LhsExpression);
        }
        if (RhsExpression is not DocumentSorter)
        {
            RhsExpression = new DocumentSorter(RhsExpression);
        }
        return base.Simplify();
    }

    /// <inheritdoc/>
    public override string ExpressionName => Operator.ToDisplayString();

    /// <inheritdoc/>
    public override IItemType ItemType
    {
        get
        {
            var t1 = LhsExpression.ItemType;
            return Operator == OperatorSymbol.Union
                ? SaxonType.GetCommonSuperType(t1, RhsExpression.ItemType, Configuration.TypeHierarchy)
                : t1;
        }
    }

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) => Operator switch
    {
        OperatorSymbol.Union => LhsExpression.GetStaticUType(contextItemType).Union(RhsExpression.GetStaticUType(contextItemType)),
        OperatorSymbol.Intersect => LhsExpression.GetStaticUType(contextItemType).Intersection(RhsExpression.GetStaticUType(contextItemType)),
        _ => LhsExpression.GetStaticUType(contextItemType),
    };

    /// <inheritdoc/>
    protected override int ComputeCardinality()
    {
        var c1 = LhsExpression.Cardinality;
        var c2 = RhsExpression.Cardinality;
        switch (Operator)
        {
            case OperatorSymbol.Union:
                if (Literal.IsEmptySequence(LhsExpression))
                {
                    return c2;
                }
                if (Literal.IsEmptySequence(RhsExpression))
                {
                    return c1;
                }
                // allows zero only if one operand allows zero
                return c1 | c2 | StaticProperty.AllowsOne | StaticProperty.AllowsMany;
            case OperatorSymbol.Intersect:
                if (Literal.IsEmptySequence(LhsExpression) || Literal.IsEmptySequence(RhsExpression))
                {
                    return StaticProperty.Empty;
                }
                // allows many only if both operands allow many
                return (c1 & c2) | StaticProperty.AllowsZero | StaticProperty.AllowsOne;
            case OperatorSymbol.Except:
                if (Literal.IsEmptySequence(LhsExpression))
                {
                    return StaticProperty.Empty;
                }
                if (Literal.IsEmptySequence(RhsExpression))
                {
                    return c1;
                }
                // allows many only if the first operand allows many
                return c1 | StaticProperty.AllowsZero | StaticProperty.AllowsOne;
            default:
                return StaticProperty.AllowsZeroOrMore;
        }
    }

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties()
    {
        var prop0 = LhsExpression.SpecialProperties;
        var prop1 = RhsExpression.SpecialProperties;
        var props = StaticProperty.OrderedNodeset;
        if (TestProperty(prop0, prop1, StaticProperty.ContextDocumentNodeset))
        {
            props |= StaticProperty.ContextDocumentNodeset;
        }
        if (TestProperty(prop0, prop1, StaticProperty.SubtreeNodeset))
        {
            props |= StaticProperty.SubtreeNodeset;
        }
        if ((prop0 & StaticProperty.NoNodesNewlyCreated) != 0 && (prop1 & StaticProperty.NoNodesNewlyCreated) != 0)
        {
            props |= StaticProperty.NoNodesNewlyCreated;
        }
        return props;
    }

    // Java testContextDocumentNodeSet and testSubTree, which differ only in the property tested.
    private bool TestProperty(int prop0, int prop1, int property) => Operator switch
    {
        OperatorSymbol.Union => (prop0 & prop1 & property) != 0,
        OperatorSymbol.Intersect => ((prop0 | prop1) & property) != 0,
        OperatorSymbol.Except => (prop0 & property) != 0,
        _ => false,
    };

    /// <summary>
    /// Gathers the operands of a tree of union (or intersect) expressions into a set.
    /// </summary>
    /// <param name="op">The operator whose operands are gathered.</param>
    /// <param name="set">The set receiving the operands.</param>
    public void GatherComponents(OperatorSymbol op, ISet<Expression> set)
    {
        if (set is null)
        {
            throw new ArgumentNullException(nameof(set));
        }
        if (LhsExpression is VennExpression l && l.Operator == op)
        {
            l.GatherComponents(op, set);
        }
        else
        {
            set.Add(LhsExpression);
        }
        if (RhsExpression is VennExpression r && r.Operator == op)
        {
            r.GatherComponents(op, set);
        }
        else
        {
            set.Add(RhsExpression);
        }
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var config = visitor.Configuration;
        var tc = config.GetTypeChecker(false);
        Lhs.TypeCheck(visitor, contextInfo);
        Rhs.TypeCheck(visitor, contextInfo);

        // The Java skips these checks for a pattern operand; the port's pattern parser never makes one.
        var opName = Operator.ToDisplayString();
        RoleDiagnostic Role0() => new(RoleDiagnostic.BinaryExpr, opName, 0);
        var lhs2 = tc.StaticTypeCheck(LhsExpression, SequenceType.GNodeSequence, Role0, visitor);
        RoleDiagnostic Role1() => new(RoleDiagnostic.BinaryExpr, opName, 1);
        var rhs2 = tc.StaticTypeCheck(RhsExpression, SequenceType.GNodeSequence, Role1, visitor);

        // As in the Java, the checked operands are used only for these two rewrites.
        if (Literal.IsEmptySequence(lhs2))
        {
            return Operator == OperatorSymbol.Union ? Sorted(rhs2) : lhs2;
        }
        if (Literal.IsEmptySequence(rhs2))
        {
            return Operator == OperatorSymbol.Intersect ? rhs2 : Sorted(lhs2);
        }

        // For intersect and except, disjoint types simplify the expression.
        if (Operator != OperatorSymbol.Union && OperandsAreDisjoint(config.TypeHierarchy))
        {
            return Operator == OperatorSymbol.Intersect ? Literal.MakeEmptySequence() : Sorted(LhsExpression);
        }
        return this;
    }

    private static Expression Sorted(Expression operand) =>
        (operand.SpecialProperties & StaticProperty.OrderedNodeset) != 0 ? operand : new DocumentSorter(operand);

    // Whether lhs is "." and rhs is current-group() for the for-each-group that sets the focus,
    // in which case the context item is the group's first item
    private static bool ContextItemWithCurrentGroup(Expression lhs, Expression rhs)
    {
        if (lhs is ContextItemExpression && rhs is Functions.CurrentGroupCall cgc)
        {
            var focusSetter = ExpressionTool.GetFocusSettingContainer(lhs);
            var forEachGroup = cgc.ControllingInstruction;
            return forEachGroup is not null && ReferenceEquals(focusSetter, forEachGroup);
        }
        return false;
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

        var th = visitor.Configuration.TypeHierarchy;
        var lhs = LhsExpression;
        var rhs = RhsExpression;

        // An empty operand simplifies the expression. This can follow from constructs such as
        // //a[condition] | //b[not(condition)], common in XPath 1.0.
        switch (Operator)
        {
            case OperatorSymbol.Union:
                if (Literal.IsEmptySequence(lhs) && (rhs.SpecialProperties & StaticProperty.OrderedNodeset) != 0)
                {
                    return rhs;
                }
                if (Literal.IsEmptySequence(rhs) && (lhs.SpecialProperties & StaticProperty.OrderedNodeset) != 0)
                {
                    return lhs;
                }
                if (ContextItemWithCurrentGroup(lhs, rhs))
                {
                    return rhs;
                }
                if (ContextItemWithCurrentGroup(rhs, lhs))
                {
                    return lhs;
                }
                break;
            case OperatorSymbol.Intersect:
                if (Literal.IsEmptySequence(lhs))
                {
                    return lhs;
                }
                if (Literal.IsEmptySequence(rhs))
                {
                    return rhs;
                }
                if (ContextItemWithCurrentGroup(lhs, rhs))
                {
                    return lhs;
                }
                if (ContextItemWithCurrentGroup(rhs, lhs))
                {
                    return rhs;
                }
                break;
            case OperatorSymbol.Except:
                if (Literal.IsEmptySequence(lhs))
                {
                    return lhs;
                }
                if (Literal.IsEmptySequence(rhs) && (lhs.SpecialProperties & StaticProperty.OrderedNodeset) != 0)
                {
                    return lhs;
                }
                if (ContextItemWithCurrentGroup(lhs, rhs))
                {
                    return Literal.MakeEmptySequence();
                }
                if (ContextItemWithCurrentGroup(rhs, lhs))
                {
                    // (current-group() except .): the Java rewrites it for streaming (test si-group-055)
                    return new TailExpression(lhs, 2);
                }
                break;
        }

        // If both are axis expressions on the same axis, merge them
        // ie. rewrite (axis::test1 | axis::test2) as axis::(test1 | test2)
        if (lhs is AxisExpression a1 && rhs is AxisExpression a2 && a1.Axis == a2.Axis)
        {
            if (Equals(a1.NodeTest, a2.NodeTest))
            {
                return Operator == OperatorSymbol.Except ? Literal.MakeEmptySequence() : a1;
            }
            var ax = new AxisExpression(a1.Axis, new CombinedNodeTest(a1.NodeTest!, Operator, a2.NodeTest!));
            ExpressionTool.CopyLocationInfo(this, ax);
            return ax;
        }

        // Paths starting the same way are merged: (/X | /Y) becomes /(X | Y). Only for union,
        // as in the Java, where it isn't safe for except.
        if (lhs is SlashExpression path1 && rhs is SlashExpression path2 && Operator == OperatorSymbol.Union &&
            path1.FirstStep.IsEqual(path2.FirstStep))
        {
            var venn = new VennExpression(path1.RemainingSteps, Operator, path2.RemainingSteps);
            ExpressionTool.CopyLocationInfo(this, venn);
            var path = ExpressionTool.MakePathExpression(path1.FirstStep, venn);
            ExpressionTool.CopyLocationInfo(this, path);
            return path.Optimize(visitor, contextInfo);
        }

        // Two non-positional filters on the same base are merged: A[x] | A[y] becomes A[x or y].
        if (lhs is FilterExpression exp0 && rhs is FilterExpression exp1 &&
            !exp0.IsPositional(th) && !exp1.IsPositional(th) &&
            exp0.SelectExpression.IsEqual(exp1.SelectExpression))
        {
            Expression filter = Operator switch
            {
                OperatorSymbol.Union => new OrExpression(exp0.Filter, exp1.Filter),
                OperatorSymbol.Intersect => new AndExpression(exp0.Filter, exp1.Filter),
                OperatorSymbol.Except => new AndExpression(exp0.Filter,
                                                           SystemFunction.MakeCall("not", RetainedStaticContext!, exp1.Filter)),
                _ => throw new InvalidOperationException("Unknown operator " + Operator),
            };
            ExpressionTool.CopyLocationInfo(this, filter);
            var f = new FilterExpression(exp0.SelectExpression, filter);
            ExpressionTool.CopyLocationInfo(this, f);
            return f.Simplify().TypeCheck(visitor, contextInfo).Optimize(visitor, contextInfo);
        }

        // @* | node() becomes (@*, node()), avoiding the sorted merge (not when streaming).
        if (!visitor.IsOptimizeForStreaming && Operator == OperatorSymbol.Union &&
            lhs is AxisExpression ax0 && rhs is AxisExpression ax1)
        {
            if (ax0.Axis == AxisInfo.Attribute && ax1.Axis == AxisInfo.Child)
            {
                return new Block(new[] { lhs, rhs });
            }
            if (ax1.Axis == AxisInfo.Attribute && ax0.Axis == AxisInfo.Child)
            {
                return new Block(new[] { rhs, lhs });
            }
        }

        // Convert (A intersect B) to use a serial search where one operand is a singleton
        if (Operator == OperatorSymbol.Intersect && !Value.Cardinality.AllowsMany(lhs.Cardinality))
        {
            return new SingletonIntersectExpression(lhs, Operator, rhs.Unordered(false, false));
        }
        if (Operator == OperatorSymbol.Intersect && !Value.Cardinality.AllowsMany(rhs.Cardinality))
        {
            return new SingletonIntersectExpression(rhs, Operator, lhs.Unordered(false, false));
        }

        if (OperandsAreDisjoint(th))
        {
            if (Operator == OperatorSymbol.Intersect)
            {
                return Literal.MakeEmptySequence();
            }
            if (Operator == OperatorSymbol.Except)
            {
                return Sorted(lhs);
            }
        }
        return this;
    }

    private bool OperandsAreDisjoint(TypeHierarchy th) =>
        th.Relationship(LhsExpression.ItemType, RhsExpression.ItemType) == Affinity.Disjoint;

    /// <inheritdoc/>
    public override Expression Unordered(bool retainAllNodes, bool forStreaming)
    {
        if (Operator == OperatorSymbol.Union && !forStreaming && OperandsAreDisjoint(Configuration.TypeHierarchy))
        {
            // The comma operator avoids sorting into document order (XMark q7).
            var block = new Block(new[] { LhsExpression, RhsExpression });
            ExpressionTool.CopyLocationInfo(this, block);
            return block;
        }
        return this;
    }

    /// <inheritdoc/>
    public override Pattern.MatchPattern ToPattern(Configuration config, bool firstInPath)
    {
        if (IsPredicatePattern(LhsExpression) || IsPredicatePattern(RhsExpression))
        {
            throw new XPathException(
                "Cannot use a predicate pattern as an operand of a union, intersect, or except operator",
                "XTSE0340");
        }
        if (Operator == OperatorSymbol.Union)
        {
            return new Pattern.UnionPattern(
                LhsExpression.ToPattern(config, firstInPath),
                RhsExpression.ToPattern(config, firstInPath));
        }
        // Bug #5368: (A except B) is a pattern matching what A matches and B doesn't only in
        // special cases: both operands use the attribute or child axis, or one is anchored at
        // the root of the tree.
        var commonAxis = ExpressionTool.GetAxisNavigation(this);
        if (commonAxis == AxisInfo.Child || commonAxis == AxisInfo.Attribute
            || IndependentOfContextItem(LhsExpression)
            || IndependentOfContextItem(RhsExpression))
        {
            return Operator == OperatorSymbol.Except
                ? new Pattern.ExceptPattern(LhsExpression.ToPattern(config, firstInPath), RhsExpression.ToPattern(config, firstInPath))
                : new Pattern.IntersectPattern(LhsExpression.ToPattern(config, firstInPath), RhsExpression.ToPattern(config, firstInPath));
        }
        return new Pattern.GeneralNodePattern(this, ItemType);
    }

    private static bool IndependentOfContextItem(Expression exp) =>
        (exp.Dependencies & StaticProperty.DependsOnContextItem) == 0;

    private static bool IsPredicatePattern(Expression exp)
    {
        if (exp is ItemChecker checker)
        {
            exp = checker.BaseExpression;
        }
        return exp is FilterExpression fe && fe.SelectExpression is ContextItemExpression;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new VennExpression(LhsExpression.Copy(rebindings), Operator, RhsExpression.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, exp);
        return exp;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod;

    /// <inheritdoc/>
    protected override OperandRole GetOperandRole(int arg) => OperandRole.SameFocusAction;

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other)
    {
        if (other is not VennExpression b || Operator != b.Operator)
        {
            return false;
        }
        if (LhsExpression.IsEqual(b.LhsExpression) && RhsExpression.IsEqual(b.RhsExpression))
        {
            return true;
        }
        if (Operator is OperatorSymbol.Union or OperatorSymbol.Intersect)
        {
            // Commutative and associative: (A|B)|C equals B|(A|C).
            var s0 = new HashSet<Expression>();
            GatherComponents(Operator, s0);
            var s1 = new HashSet<Expression>();
            b.GatherComponents(Operator, s1);
            return s0.SetEquals(s1);
        }
        return false;
    }

    /// <inheritdoc/>
    protected override int ComputeHashCode() => LhsExpression.GetHashCode() ^ RhsExpression.GetHashCode();

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context)
    {
        switch (Operator)
        {
            case OperatorSymbol.Union:
                {
                    // If either of the operands is a union expression, then we merge its component
                    // iterators into a single multi-way union iterator
                    var operands = new List<ISequenceIterator>();
                    foreach (var e in GatherUnionLeaves(this))
                    {
                        operands.Add(e.Iterate(context));
                    }
                    return new UnionIterator(operands, GlobalOrderComparer.Instance);
                }
            case OperatorSymbol.Intersect:
                return new IntersectionIterator(LhsExpression.Iterate(context), RhsExpression.Iterate(context), GlobalOrderComparer.Instance);
            case OperatorSymbol.Except:
                return new DifferenceIterator(LhsExpression.Iterate(context), RhsExpression.Iterate(context), GlobalOrderComparer.Instance);
            default:
                throw new NotSupportedException("Unknown operator in Venn Expression");
        }
    }

    // The leaf operands of a tree of unions, left to right.
    private static List<Expression> GatherUnionLeaves(VennExpression exp)
    {
        var leaves = new List<Expression>();
        Gather(exp);
        return leaves;

        void Gather(VennExpression v)
        {
            foreach (var e in new[] { v.LhsExpression, v.RhsExpression })
            {
                if (e is VennExpression inner && inner.Operator == OperatorSymbol.Union)
                {
                    Gather(inner);
                }
                else
                {
                    leaves.Add(e);
                }
            }
        }
    }

    /// <inheritdoc/>
    public override bool EffectiveBooleanValue(IXPathContext context) =>
        Operator == OperatorSymbol.Union
            ? LhsExpression.EffectiveBooleanValue(context) || RhsExpression.EffectiveBooleanValue(context)
            : base.EffectiveBooleanValue(context);

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new VennElaborator();

    /// <summary>Evaluates <c>A union B</c>, <c>A intersect B</c> or <c>A except B</c>.</summary>
    public class VennElaborator : PullElaborator
    {
        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var exp = (VennExpression)Expression;
            if (exp.Operator == OperatorSymbol.Union)
            {
                var leafEvaluators = new List<PullEvaluator>();
                foreach (var e in GatherUnionLeaves(exp))
                {
                    leafEvaluators.Add(e.MakeElaborator().ElaborateForPull());
                }
                return context =>
                {
                    var iterators = new List<ISequenceIterator>(leafEvaluators.Count);
                    foreach (var evaluator in leafEvaluators)
                    {
                        iterators.Add(evaluator(context));
                    }
                    return new UnionIterator(iterators, GlobalOrderComparer.Instance);
                };
            }
            var p1 = exp.LhsExpression.MakeElaborator().ElaborateForPull();
            var p2 = exp.RhsExpression.MakeElaborator().ElaborateForPull();
            if (exp.Operator == OperatorSymbol.Intersect)
            {
                return context => new IntersectionIterator(p1(context), p2(context), GlobalOrderComparer.Instance);
            }
            return context => new DifferenceIterator(p1(context), p2(context), GlobalOrderComparer.Instance);
        }
    }

    /// <inheritdoc/>
    protected override string Tag => Operator == OperatorSymbol.Union ? "union" : Operator.ToDisplayString();
}
