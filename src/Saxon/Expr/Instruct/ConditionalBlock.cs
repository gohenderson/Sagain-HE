// Ported from net/sf/saxon/expr/instruct/ConditionalBlock.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Event;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Expr.Instruct;

/// <summary>
/// A sequence constructor that contains <c>xsl:on-empty</c> or <c>xsl:on-non-empty</c>
/// instructions (<see cref="OnEmptyExpr"/>, <see cref="OnNonEmptyExpr"/>): those are evaluated
/// or not depending on whether the other instructions produce anything significant.
/// </summary>
/// <remarks>Streaming and checking permitted contents against a schema type aren't ported.</remarks>
internal class ConditionalBlock : Instruction
{
    private const int OnEmpty = 0;
    private const int OnNonEmpty = 1;
    private const int Always = 2;

    private readonly Operand[] _operanda;
    private bool _allNodesUntyped;

    /// <summary>Makes the block.</summary>
    /// <param name="children">The instructions, in order.</param>
    public ConditionalBlock(IReadOnlyList<Expression> children)
    {
        if (children is null)
        {
            throw new ArgumentNullException(nameof(children));
        }
        _operanda = new Operand[children.Count];
        for (var i = 0; i < children.Count; i++)
        {
            _operanda[i] = new Operand(this, children[i], OperandRole.SameFocusAction);
            if (children[i] is OnEmptyExpr)
            {
                _operanda[i].OperandRole = OperandRole.SameFocusAction.WithConstrainedClass();
            }
        }
    }

    /// <summary>The n'th instruction.</summary>
    /// <param name="n">Its position, from 0.</param>
    public Expression GetChildExpression(int n) => _operanda[n].ChildExpression;

    /// <summary>The number of instructions.</summary>
    public int Size => _operanda.Length;

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => _operanda;

    /// <inheritdoc/>
    public override string ExpressionName => "condSeq";

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties()
    {
        if (Size == 0)
        {
            // An empty sequence has all special properties except "has side effects".
            return StaticProperty.SpecialPropertyMask & ~StaticProperty.HasSideEffects;
        }
        var p = base.ComputeSpecialProperties();
        if (_allNodesUntyped)
        {
            p |= StaticProperty.AllNodesUntyped;
        }
        // If all the expressions are axis expressions, we have a same-document node-set.
        var allAxisExpressions = true;
        var allChildAxis = true;
        var allSubtreeAxis = true;
        foreach (var o in Operands())
        {
            if (o.ChildExpression is not AxisExpression axisExpression)
            {
                allAxisExpressions = false;
                allChildAxis = false;
                allSubtreeAxis = false;
                break;
            }
            var axis = axisExpression.Axis;
            if (axis != AxisInfo.Child)
            {
                allChildAxis = false;
            }
            if (!AxisInfo.IsSubtreeAxis[axis])
            {
                allSubtreeAxis = false;
            }
        }
        if (allAxisExpressions)
        {
            p |= StaticProperty.ContextDocumentNodeset | StaticProperty.SingleDocumentNodeset |
                 StaticProperty.NoNodesNewlyCreated;
            if (allChildAxis)
            {
                p |= StaticProperty.PeerNodeset;
            }
            if (allSubtreeAxis)
            {
                p |= StaticProperty.SubtreeNodeset;
            }
            if (Size == 2 &&
                ((AxisExpression)GetChildExpression(0)).Axis == AxisInfo.Attribute &&
                ((AxisExpression)GetChildExpression(1)).Axis == AxisInfo.Child)
            {
                p |= StaticProperty.OrderedNodeset;
            }
        }
        return p;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var c2 = new Expression[Size];
        for (var c = 0; c < Size; c++)
        {
            c2[c] = GetChildExpression(c).Copy(rebindings);
        }
        var b2 = new ConditionalBlock(c2);
        foreach (var e in c2)
        {
            b2.AdoptChildExpression(e);
        }
        b2._allNodesUntyped = _allNodesUntyped;
        ExpressionTool.CopyLocationInfo(this, b2);
        return b2;
    }

    /// <summary>The common supertype of the instructions' item types.</summary>
    public sealed override IItemType ItemType
    {
        get
        {
            if (Size == 0)
            {
                return ErrorType.Instance;
            }
            var t1 = GetChildExpression(0).ItemType;
            var th = Configuration.TypeHierarchy;
            for (var i = 1; i < Size; i++)
            {
                t1 = SaxonType.GetCommonSuperType(t1, GetChildExpression(i).ItemType, th);
                if (t1 is AnyItemType)
                {
                    return t1; // no point going any further
                }
            }
            return t1;
        }
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality()
    {
        if (Size == 0)
        {
            return StaticProperty.Empty;
        }
        var c1 = GetChildExpression(0).Cardinality;
        for (var i = 1; i < Size; i++)
        {
            c1 = Value.Cardinality.Sum(c1, GetChildExpression(i).Cardinality);
            if (c1 == StaticProperty.AllowsZeroOrMore)
            {
                break;
            }
        }
        return c1;
    }

    /// <inheritdoc/>
    public sealed override bool MayCreateNewNodes => SomeOperandCreatesNewNodes();

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        TypeCheckChildren(visitor, contextInfo);
        if (Block.NeverReturnsTypedNodes(this, visitor.Configuration.TypeHierarchy))
        {
            ResetLocalStaticProperties();
            _allNodesUntyped = true;
        }
        return this;
    }

    /// <summary>
    /// Optimizes the instructions; if the others' result is known statically to be always empty
    /// or never empty, the <c>xsl:on-empty</c> and <c>xsl:on-non-empty</c> instructions are
    /// resolved now, with a warning.
    /// </summary>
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
        var lastOrdinaryInstruction = -1;
        var alwaysNonEmpty = false;
        var alwaysEmpty = true;
        var documentOrText = UType.Document.Union(UType.Text);
        for (var c = 0; c < Size; c++)
        {
            var child = GetChildExpression(c);
            if (child is not (OnEmptyExpr or OnNonEmptyExpr))
            {
                lastOrdinaryInstruction = c;
                if (child.ItemType.UType.Intersection(documentOrText) == UType.Void)
                {
                    var card = child.Cardinality;
                    if (!Value.Cardinality.AllowsZero(card))
                    {
                        alwaysNonEmpty = true;
                    }
                    if (card != StaticProperty.AllowsZero)
                    {
                        alwaysEmpty = false;
                    }
                }
                else
                {
                    alwaysEmpty = false;
                    alwaysNonEmpty = false;
                    break;
                }
            }
        }
        if (alwaysEmpty)
        {
            visitor.StaticContext.IssueWarning("The result of the sequence constructor will always be empty, so xsl:on-empty " +
                "instructions will always be evaluated, and xsl:on-non-empty instructions will never be evaluated",
                SaxonErrorCode.SXWN9029, Location);
            var retain = new List<Expression>();
            for (var c = 0; c < Size; c++)
            {
                switch (GetChildExpression(c))
                {
                    case OnNonEmptyExpr:
                        break;
                    case OnEmptyExpr onEmpty:
                        retain.Add(onEmpty.BaseExpression);
                        break;
                    case var other:
                        retain.Add(other);
                        break;
                }
            }
            return Block.MakeBlock(retain);
        }
        if (alwaysNonEmpty)
        {
            visitor.StaticContext.IssueWarning("The result of the sequence constructor will never be empty, so xsl:on-empty " +
                "instructions will never be evaluated, and xsl:on-non-empty instructions will always be evaluated",
                SaxonErrorCode.SXWN9029, Location);
            var retain = new List<Expression>();
            for (var c = 0; c < Size; c++)
            {
                switch (GetChildExpression(c))
                {
                    case OnEmptyExpr:
                        break;
                    case OnNonEmptyExpr onNonEmpty:
                        retain.Add(onNonEmpty.BaseExpression);
                        break;
                    case var other:
                        retain.Add(other);
                        break;
                }
            }
            return Block.MakeBlock(retain);
        }
        if (lastOrdinaryInstruction == -1)
        {
            var retain = new List<Expression>();
            for (var c = 0; c < Size; c++)
            {
                if (GetChildExpression(c) is OnEmptyExpr onEmpty)
                {
                    retain.Add(onEmpty.BaseExpression);
                }
            }
            return Block.MakeBlock(retain);
        }
        return this;
    }

    /// <inheritdoc/>
    public override string ToShortString() => "(" + GetChildExpression(0).ToShortString() + ", ...)";

    /// <inheritdoc/>
    public override int GetImplementationMethod() => ProcessMethod;

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new ConditionalBlockElaborator();

    private sealed class ConditionalBlockElaborator : PushElaborator
    {
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (ConditionalBlock)Expression;
            var pushers = new PushEvaluator[expr._operanda.Length];
            var instruction = new int[expr._operanda.Length];
            for (var i = 0; i < pushers.Length; i++)
            {
                var child = expr._operanda[i].ChildExpression;
                pushers[i] = child.MakeElaborator().ElaborateForPush();
                instruction[i] = child switch
                {
                    OnEmptyExpr => OnEmpty,
                    OnNonEmptyExpr => OnNonEmpty,
                    _ => Always,
                };
            }
            return (output, context) =>
            {
                var onNonEmptyPending = new List<PushEvaluator>();
                void Action()
                {
                    foreach (var e in onNonEmptyPending)
                    {
                        Expression.DispatchTailCall(e(output, context));
                    }
                }
                var significantItemDetector = new SignificantItemDetector(output, Action);
                for (var i = 0; i < instruction.Length; i++)
                {
                    try
                    {
                        switch (instruction[i])
                        {
                            case OnEmpty:
                                break;
                            case OnNonEmpty:
                                if (significantItemDetector.IsEmpty)
                                {
                                    onNonEmptyPending.Add(pushers[i]);
                                }
                                else
                                {
                                    Expression.DispatchTailCall(pushers[i](output, context));
                                }
                                break;
                            default:
                                Expression.DispatchTailCall(pushers[i](significantItemDetector, context));
                                break;
                        }
                    }
                    catch (XPathException e)
                        when (StackGuard.PassOn(e.MaybeWithLocation(expr._operanda[i].ChildExpression.Location).MaybeWithContext(context)))
                    {
                        throw;
                    }
                }
                if (significantItemDetector.IsEmpty)
                {
                    for (var i = 0; i < instruction.Length; i++)
                    {
                        if (instruction[i] == OnEmpty)
                        {
                            Expression.DispatchTailCall(pushers[i](output, context));
                        }
                    }
                }
                return null;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("condSeq", this);
        foreach (var o in Operands())
        {
            o.ChildExpression.Export(output);
        }
        output.EndElement();
    }
}
