// Ported from net/sf/saxon/expr/instruct/Block.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Linq;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>
/// A sequence of expressions whose results are concatenated: XPath's comma operator (and XSLT's
/// sequence constructor).
/// </summary>
/// <remarks>
/// Not ported yet: push evaluation (<c>process</c>) and XPath 1.0 compatibility in
/// <see cref="StaticTypeCheck"/>.
/// Not ported: update evaluation and XQuery Update checks, and <c>checkPermittedContents</c>
/// (schema-aware).
/// </remarks>
internal class Block : Instruction
{
    private readonly Operand[] _operanda;
    private bool _allNodesUntyped;

    /// <summary>Creates a block.</summary>
    /// <param name="children">The expressions, in order.</param>
    public Block(Expression[] children)
    {
        if (children is null)
        {
            throw new ArgumentNullException(nameof(children));
        }
        _operanda = new Operand[children.Length];
        for (var i = 0; i < children.Length; i++)
        {
            _operanda[i] = new Operand(this, children[i], OperandRole.SameFocusAction);
        }
        foreach (var e in children)
        {
            AdoptChildExpression(e);
        }
    }

    /// <summary>False: a block is a plain expression here, not an instruction.</summary>
    public override bool IsInstruction => false;

    private Expression Child(int n) => _operanda[n].ChildExpression;

    private void SetChild(int n, Expression child) => _operanda[n].ChildExpression = child;

    /// <summary>The number of expressions.</summary>
    public int Size => _operanda.Length;

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => _operanda;

    /// <summary>
    /// Joins two expressions into a block (either may be null or empty, and blocks are flattened).
    /// </summary>
    /// <param name="e1">The first expression, or null.</param>
    /// <param name="e2">The second expression, or null.</param>
    public static Expression? MakeBlock(Expression? e1, Expression? e2)
    {
        if (e1 is null || Literal.IsEmptySequence(e1))
        {
            return e2;
        }
        if (e2 is null || Literal.IsEmptySequence(e2))
        {
            return e1;
        }
        if (e1 is Block || e2 is Block)
        {
            var list = new List<Expression>(10);
            if (e1 is Block)
            {
                foreach (var o in e1.Operands())
                {
                    list.Add(o.ChildExpression);
                }
            }
            else
            {
                list.Add(e1);
            }
            if (e2 is Block)
            {
                foreach (var o in e2.Operands())
                {
                    list.Add(o.ChildExpression);
                }
            }
            else
            {
                list.Add(e2);
            }
            return new Block(list.ToArray());
        }
        return new Block([e1, e2]);
    }

    /// <summary>Makes a block from a list of expressions (an empty literal for none, the expression itself for one).</summary>
    /// <param name="list">The expressions.</param>
    public static Expression MakeBlock(IReadOnlyList<Expression> list)
    {
        if (list is null)
        {
            throw new ArgumentNullException(nameof(list));
        }
        if (list.Count == 0)
        {
            return Literal.MakeEmptySequence();
        }
        if (list.Count == 1)
        {
            return list[0];
        }
        return new Block(list.ToArray());
    }

    /// <inheritdoc/>
    public override string ExpressionName => "sequence";

    /// <summary>Whether a parameter declared in this block (one of its children) is the binding.</summary>
    /// <param name="binding">The variable binding.</param>
    public override bool HasVariableBinding(IBinding binding)
    {
        if (binding is LocalParam)
        {
            foreach (var o in _operanda)
            {
                if (ReferenceEquals(o.ChildExpression, binding))
                {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>The operands.</summary>
    public IReadOnlyList<Operand> Operanda => _operanda;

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
            // If they all use the child axis, then we have a peer node-set.
            if (allChildAxis)
            {
                p |= StaticProperty.PeerNodeset;
            }
            if (allSubtreeAxis)
            {
                p |= StaticProperty.SubtreeNodeset;
            }
            // Special case: selecting attributes then children, node-set is sorted.
            if (Size == 2 &&
                ((AxisExpression)Child(0)).Axis == AxisInfo.Attribute &&
                ((AxisExpression)Child(1)).Axis == AxisInfo.Child)
            {
                p |= StaticProperty.OrderedNodeset;
            }
        }
        return p;
    }

    /// <inheritdoc/>
    public override bool ImplementsStaticTypeCheck => true;

    /// <summary>Checks each operand against the required item type, and the whole block's cardinality.</summary>
    /// <param name="req">The required type.</param>
    /// <param name="backwardsCompatible">Whether XPath 1.0 compatibility mode is on.</param>
    /// <param name="roleSupplier">Describes the block's role, for error messages.</param>
    /// <param name="visitor">The expression visitor.</param>
    /// <exception cref="XPathException">The block can never have the required cardinality.</exception>
    public override Expression StaticTypeCheck(SequenceType req, bool backwardsCompatible,
                                               Func<RoleDiagnostic> roleSupplier, ExpressionVisitor visitor)
    {
        if (req is null)
        {
            throw new ArgumentNullException(nameof(req));
        }
        if (roleSupplier is null)
        {
            throw new ArgumentNullException(nameof(roleSupplier));
        }
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var tc = visitor.Configuration.GetTypeChecker(backwardsCompatible);
        if (backwardsCompatible && !Value.Cardinality.AllowsMany(req.Cardinality))
        {
            var first = FirstItemExpression.MakeFirstItemExpression(this);
            return tc.StaticTypeCheck(first, req, roleSupplier, visitor);
        }
        var @checked = new Expression[_operanda.Length];
        var subReq = req;
        if (req.Cardinality != StaticProperty.AllowsZeroOrMore && req.Cardinality != StaticProperty.AllowsZero)
        {
            subReq = SequenceType.MakeZeroOrMore(req.PrimaryType);
        }
        for (var i = 0; i < _operanda.Length; i++)
        {
            @checked[i] = tc.StaticTypeCheck(_operanda[i].ChildExpression, subReq, roleSupplier, visitor);
        }
        var b2 = new Block(@checked);
        ExpressionTool.CopyLocationInfo(this, b2);
        b2._allNodesUntyped = _allNodesUntyped;
        var reqCard = req.Cardinality;
        var suppliedCard = b2.Cardinality;
        if (!Value.Cardinality.Subsumes(req.Cardinality, suppliedCard))
        {
            if ((reqCard & suppliedCard) == 0)
            {
                var role = roleSupplier();
                throw new XPathException(
                        "The required cardinality of the " + role.Message + " is " + Value.Cardinality.Describe(reqCard) +
                        ", but the supplied cardinality is " + Value.Cardinality.Describe(suppliedCard),
                        role.ErrorCode, Location)
                    .AsTypeError()
                    .WithFailingExpression(this);
            }
            return CardinalityChecker.MakeCardinalityChecker(b2, reqCard, roleSupplier);
        }
        return b2;
    }

    /// <summary>Whether none of an instruction's operands can return typed (schema-validated) nodes.</summary>
    /// <param name="insn">The instruction.</param>
    /// <param name="th">The type hierarchy.</param>
    public static bool NeverReturnsTypedNodes(Instruction insn, TypeHierarchy th)
    {
        if (insn is null)
        {
            throw new ArgumentNullException(nameof(insn));
        }
        if (th is null)
        {
            throw new ArgumentNullException(nameof(th));
        }
        foreach (var o in insn.Operands())
        {
            var exp = o.ChildExpression;
            if (!exp.HasSpecialProperty(StaticProperty.AllNodesUntyped))
            {
                var it = exp.ItemType;
                if (th.Relationship(it, NodeKindType.Element) != Affinity.Disjoint ||
                    th.Relationship(it, NodeKindType.Attribute) != Affinity.Disjoint)
                {
                    return false;
                }
            }
        }
        return true;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var c2 = new Expression[Size];
        for (var c = 0; c < Size; c++)
        {
            c2[c] = Child(c).Copy(rebindings);
        }
        var b2 = new Block(c2);
        for (var c = 0; c < Size; c++)
        {
            b2.AdoptChildExpression(c2[c]);
        }
        b2._allNodesUntyped = _allNodesUntyped;
        ExpressionTool.CopyLocationInfo(this, b2);
        return b2;
    }

    /// <summary>The common supertype of the operands' item types.</summary>
    public sealed override IItemType ItemType
    {
        get
        {
            if (Size == 0)
            {
                return ErrorType.Instance;
            }
            IItemType? t1 = null;
            var th = Configuration.TypeHierarchy;
            for (var i = 0; i < Size; i++)
            {
                var childExpr = Child(i);
                if (childExpr is MessageInstr)
                {
                    continue;
                }
                var t = childExpr.ItemType;
                t1 = t1 is null ? t : SaxonType.GetCommonSuperType(t1, t, th);
                if (t1 is AnyItemType)
                {
                    return t1; // no point going any further
                }
            }
            return t1 ?? ErrorType.Instance;
        }
    }

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType)
    {
        if (IsInstruction)
        {
            return base.GetStaticUType(contextItemType);
        }
        if (Size == 0)
        {
            return UType.Void;
        }
        var t1 = Child(0).GetStaticUType(contextItemType);
        for (var i = 1; i < Size; i++)
        {
            t1 = t1.Union(Child(i).GetStaticUType(contextItemType));
            if (ReferenceEquals(t1, UType.Any))
            {
                return t1; // no point going any further
            }
        }
        return t1;
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality()
    {
        if (Size == 0)
        {
            return StaticProperty.Empty;
        }
        var c1 = Child(0).Cardinality;
        for (var i = 1; i < Size; i++)
        {
            c1 = Value.Cardinality.Sum(c1, Child(i).Cardinality);
            if (c1 == StaticProperty.AllowsMany)
            {
                break;
            }
        }
        return c1;
    }

    /// <inheritdoc/>
    public sealed override bool MayCreateNewNodes => SomeOperandCreatesNewNodes();

    /// <inheritdoc/>
    public override bool IsVacuousExpression
    {
        get
        {
            // true if all subexpressions are vacuous
            foreach (var o in Operands())
            {
                if (!o.ChildExpression.IsVacuousExpression)
                {
                    return false;
                }
            }
            return true;
        }
    }

    /// <summary>
    /// Simplifies the operands, flattening nested blocks and empty sequences; a block of atomic
    /// literals becomes one literal.
    /// </summary>
    public override Expression Simplify()
    {
        var allAtomic = true;
        var nested = false;
        for (var c = 0; c < Size; c++)
        {
            SetChild(c, Child(c).Simplify());
            if (!Literal.IsAtomic(Child(c)))
            {
                allAtomic = false;
            }
            if (Child(c) is Block || Literal.IsEmptySequence(Child(c)))
            {
                nested = true;
            }
        }
        if (Size == 1)
        {
            var e = _operanda[0].ChildExpression;
            e.ParentExpression = ParentExpression;
            return e;
        }
        if (Size == 0)
        {
            var result = Literal.MakeEmptySequence();
            ExpressionTool.CopyLocationInfo(this, result);
            result.ParentExpression = ParentExpression;
            return result;
        }
        if (nested)
        {
            var list = new List<Expression>(Size * 2);
            Flatten(list);
            var newBlock = new Block(list.ToArray());
            ExpressionTool.CopyLocationInfo(this, newBlock);
            return newBlock.Simplify();
        }
        if (allAtomic)
        {
            var values = new AtomicValue[Size];
            for (var c = 0; c < Size; c++)
            {
                values[c] = (AtomicValue)((Literal)Child(c)).GroundedValue;
            }
            Expression result = Literal.MakeLiteral(new SequenceExtent<AtomicValue>(values), this);
            result.ParentExpression = ParentExpression;
            return result;
        }
        return this;
    }

    private void Flatten(List<Expression> targetList)
    {
        List<IItem>? currentLiteralList = null;
        foreach (var o in Operands())
        {
            var child = o.ChildExpression;
            if (Literal.IsEmptySequence(child))
            {
                // Do nothing.
            }
            else if (child is Block block)
            {
                FlushCurrentLiteralList(currentLiteralList, targetList);
                currentLiteralList = null;
                block.Flatten(targetList);
            }
            else if (child is Literal literal && literal.GroundedValue is not IntegerRange)
            {
                currentLiteralList ??= new List<IItem>(10);
                currentLiteralList.AddRange(literal.GroundedValue.Items());
            }
            else
            {
                FlushCurrentLiteralList(currentLiteralList, targetList);
                currentLiteralList = null;
                targetList.Add(child);
            }
        }
        FlushCurrentLiteralList(currentLiteralList, targetList);
    }

    private void FlushCurrentLiteralList(List<IItem>? currentLiteralList, List<Expression> list)
    {
        if (currentLiteralList is not null)
        {
            var iter = new ListIterator<IItem>(currentLiteralList);
            var lit = Literal.MakeLiteral(iter.Materialize(), this);
            list.Add(lit);
        }
    }

    /// <summary>Whether shared-append evaluation would pay off (some operand is a variable reference or literal).</summary>
    public bool IsCandidateForSharedAppend()
    {
        foreach (var o in Operands())
        {
            if (o.ChildExpression is VariableReference or Literal)
            {
                return true;
            }
        }
        return false;
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        TypeCheckChildren(visitor, contextInfo);
        if (NeverReturnsTypedNodes(this, visitor.Configuration.TypeHierarchy))
        {
            ResetLocalStaticProperties();
            _allNodesUntyped = true;
        }
        return this;
    }

    /// <summary>Optimizes the operands, flattening nested blocks and adjacent literals.</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">What is known about the context item.</param>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        OptimizeChildren(visitor, contextInfo);
        var canSimplify = false;
        var prevLiteral = false;
        foreach (var o in Operands())
        {
            var child = o.ChildExpression;
            if (child is Block)
            {
                canSimplify = true;
                break;
            }
            if (child is Literal literal && literal.GroundedValue is not IntegerRange)
            {
                if (prevLiteral || Literal.IsEmptySequence(child))
                {
                    canSimplify = true;
                    break;
                }
                prevLiteral = true;
            }
            else
            {
                prevLiteral = false;
            }
        }
        if (canSimplify)
        {
            var list = new List<Expression>(Size * 2);
            Flatten(list);
            var result = MakeBlock(list);
            result.SetRetainedStaticContext(RetainedStaticContext);
            return result;
        }
        return Size switch
        {
            0 => Literal.MakeEmptySequence(),
            1 => Child(0),
            _ => this,
        };
    }

    /// <inheritdoc/>
    public override string ToShortString() => "(" + Child(0).ToShortString() + ", ...)";

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod | ProcessMethod;

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) =>
        Size switch
        {
            0 => EmptyIterator.Instance,
            1 => Child(0).Iterate(context),
            _ => new BlockIterator(_operanda, context),
        };

    /// <summary>Merges adjacent text-node instructions with literal content into one, so that
    /// <c>&lt;a&gt;x{()}y&lt;/a&gt;</c> makes one text node.</summary>
    /// <returns>The merged expression, or this block if there is nothing to merge.</returns>
    /// <remarks>The Java also requires no <c>cdata</c> expression (XSLT); that isn't ported, so
    /// there never is one.</remarks>
    public Expression MergeAdjacentTextInstructions()
    {
        var isLiteralText = new bool[Size];
        var hasAdjacentTextNodes = false;
        for (var i = 0; i < Size; i++)
        {
            isLiteralText[i] = Child(i) is ValueOf vOf && vOf.Select is StringLiteral && !vOf.IsDisableOutputEscaping;
            if (i > 0 && isLiteralText[i] && isLiteralText[i - 1])
            {
                hasAdjacentTextNodes = true;
            }
        }
        if (!hasAdjacentTextNodes)
        {
            return this;
        }
        var content = new List<Expression>(Size);
        UnicodeString? pendingText = null;
        for (var i = 0; i < Size; i++)
        {
            if (isLiteralText[i])
            {
                pendingText = (pendingText ?? EmptyUnicodeString.Instance)
                    .Concat(((StringLiteral)((ValueOf)Child(i)).Select).UnicodeString);
            }
            else
            {
                if (pendingText is not null)
                {
                    content.Add(new ValueOf(new StringLiteral(pendingText), false, false));
                    pendingText = null;
                }
                content.Add(Child(i));
            }
        }
        if (pendingText is not null)
        {
            content.Add(new ValueOf(new StringLiteral(pendingText), false, false));
        }
        return MakeBlock(content);
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new BlockElaborator();

    /// <summary>
    /// Adds a part of a block's value to a <see cref="Ma.Zeno.ZenoSequence"/>, returning the new
    /// sequence (for <see cref="SharedAppendEvaluator"/>).
    /// </summary>
    /// <param name="input">The sequence so far.</param>
    /// <param name="context">The dynamic context.</param>
    internal delegate Ma.Zeno.ZenoSequence ChainAction(Ma.Zeno.ZenoSequence input, IXPathContext context);

    /// <summary>Evaluates a block: its operands' results, one after another.</summary>
    public class BlockElaborator : PullElaborator
    {
        /// <inheritdoc/>
        /// <remarks>A block that appends to a variable's value (or a literal) is evaluated into a
        /// shared sequence (<see cref="SharedAppendEvaluator"/>).</remarks>
        public override ISequenceEvaluator Lazily(bool repeatable, bool lazyEvaluationRequired)
        {
            var expr = (Block)Expression;
            if (expr.IsCandidateForSharedAppend())
            {
                return new SharedAppendEvaluator(expr);
            }
            return base.Lazily(repeatable, lazyEvaluationRequired);
        }

        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (Block)Expression;
            var operanda = expr.Operanda;
            var size = operanda.Count;
            var actions = new PullEvaluator[size];
            for (var i = 0; i < size; i++)
            {
                actions[i] = operanda[i].ChildExpression.MakeElaborator().ElaborateForPull();
            }
            return context => new PullBlockIterator(actions, context);
        }

        /// <inheritdoc/>
        /// <remarks>The Java has special cases for blocks of two, three and four, which differ only in
        /// how they handle tail calls; the port has no tail calls and runs the operands in turn.</remarks>
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (Block)Expression;
            var operanda = expr.Operanda;
            var size = operanda.Count;
            var actions = new PushEvaluator[size];
            for (var i = 0; i < size; i++)
            {
                actions[i] = operanda[i].ChildExpression.MakeElaborator().ElaborateForPush();
            }
            // Each child's tail call is made before the next child runs; the last child's is
            // returned to the caller.
            return (output, context) =>
            {
                ITailCall? tail = null;
                foreach (var action in actions)
                {
                    DispatchTailCall(tail);
                    tail = action(output, context);
                }
                return tail;
            };
        }

        /// <summary>Iterates over the results of the block's instructions (Java <c>BlockIterator</c>, a name taken here by the top-level class).</summary>
        private sealed class PullBlockIterator : AbstractBlockIterator
        {
            private readonly IXPathContext _context;
            private readonly PullEvaluator[] _pullers;

            public PullBlockIterator(PullEvaluator[] pullers, IXPathContext context)
            {
                _pullers = pullers;
                _context = context;
                Init(pullers.Length);
            }

            public override ISequenceIterator GetNthChildIterator(int n) => _pullers[n](_context);
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("sequence", this);
        foreach (var o in Operands())
        {
            o.ChildExpression.Export(output);
        }
        output.EndElement();
    }
}
