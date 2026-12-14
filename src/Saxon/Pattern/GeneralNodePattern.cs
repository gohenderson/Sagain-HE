// Ported from net/sf/saxon/pattern/GeneralNodePattern.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Expr.Elab;
using Saxon.Expr.Instruct;
using Saxon.Expr.Parser;
using Saxon.Functions;
using Saxon.Om;
using Saxon.Pattern.NodeTest;
using Saxon.Trace;
using Saxon.Trans;
using Saxon.Tree.Iter;
using Saxon.Type;
using Saxon.Type.GNode;

namespace Saxon.Pattern;

/// <summary>
/// A pattern matched by evaluating its path as an expression: a node matches if, for some
/// ancestor (or the node itself) as the context node, the expression selects it. Used for
/// patterns with positional predicates and others that can't be tested by looking upwards.
/// </summary>
internal sealed class GeneralNodePattern : MatchPattern
{
    private Expression _equivalentExpr;
    private readonly IItemType _itemType;
    private Expression? _topNodeEquivalent;
    private PullEvaluator? _equivalentExprEvaluator;
    private PullEvaluator? _equivalentTopNodeEvaluator;
    private MatchPattern? _precondition;

    /// <summary>Creates the pattern.</summary>
    /// <param name="expr">The equivalent expression.</param>
    /// <param name="type">The type of the nodes it can match.</param>
    public GeneralNodePattern(Expression expr, IItemType type)
    {
        _equivalentExpr = expr;
        _itemType = type;
    }

    /// <summary>
    /// Makes the expression that is used for a parentless node (the top of a tree): the path with
    /// its first step on the self axis rather than the child axis.
    /// </summary>
    public void MakeTopNodeEquivalent()
    {
        if (_equivalentExpr is SlashExpression slash)
        {
            var head = slash.FirstStep;
            if (ExpressionTool.GetAxisNavigation(head) == AxisInfo.Child)
            {
                var copy = (SlashExpression)_equivalentExpr.Copy(new RebindingMap());
                var copyHead = copy.FirstStep;
                while (true)
                {
                    if (copyHead is FilterExpression fe)
                    {
                        copyHead = fe.Base;
                    }
                    else if (copyHead is SingleItemFilter sif)
                    {
                        copyHead = sif.BaseExpression;
                    }
                    else
                    {
                        break;
                    }
                }
                if (copyHead is AxisExpression ae)
                {
                    ae.Axis = AxisInfo.Self;
                    _topNodeEquivalent = copy;
                }
            }
        }
    }

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => new Operand(this, _equivalentExpr, OperandRole.SameFocusAction);

    /// <inheritdoc/>
    public override bool IsMotionless => false;

    /// <inheritdoc/>
    public override MatchPattern TypeCheckPattern(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        var cit = new ContextItemStaticInfo(AnyXNodeType.Instance);
        _equivalentExpr = _equivalentExpr.TypeCheck(visitor, cit);
        MakeTopNodeEquivalent();
        return this;
    }

    /// <inheritdoc/>
    public override MatchPattern OptimizePattern(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        var config = visitor.Configuration;
        var defaultInfo = config.DefaultContextItemStaticInfo;
        _equivalentExpr = _equivalentExpr.Optimize(visitor, defaultInfo);
        if (_equivalentExpr is FilterExpression fe && !fe.IsFilterIsPositional)
        {
            try
            {
                return PatternMaker.FromExpression(_equivalentExpr, config, true).TypeCheckPattern(visitor, defaultInfo);
            }
            catch (XPathException)
            {
                // fall through
            }
        }
        if (_equivalentExpr is FirstItemExpression or LastItemExpression)
        {
            var baseExpr = ((UnaryExpression)_equivalentExpr).BaseExpression;
            if (baseExpr is FilterExpression bfe && !bfe.IsFilterIsPositional)
            {
                _precondition = new BasePatternWithPredicate(new UniversalPattern(), bfe.Filter.Copy(new RebindingMap()));
                _precondition = _precondition.TypeCheckPattern(visitor, contextInfo).OptimizePattern(visitor, contextInfo);
            }
        }
        return this;
    }

    /// <inheritdoc/>
    public override int Dependencies =>
        _equivalentExpr.Dependencies & (StaticProperty.DependsOnLocalVariables | StaticProperty.DependsOnUserFunctions);

    /// <inheritdoc/>
    public override void BindCurrent(ILocalBinding binding)
    {
        if (ExpressionTool.CallsFunction(_equivalentExpr, Current.FnCurrent, false))
        {
            if (_equivalentExpr.IsCallOn<Current>())
            {
                _equivalentExpr = new LocalVariableReference(binding);
            }
            else
            {
                ReplaceCurrent(_equivalentExpr, binding);
            }
        }
    }

    /// <inheritdoc/>
    public override int AllocateSlots(SlotManager slotManager, int nextFree) =>
        ExpressionTool.AllocateSlots(_equivalentExpr, nextFree, slotManager);

    /// <inheritdoc/>
    public override bool Matches(IItem item, IXPathContext context)
    {
        if (item is not INodeInfo node)
        {
            return false;
        }
        if (!_itemType.Matches(item))
        {
            return false;
        }
        if (_precondition is not null && !_precondition.Matches(item, context))
        {
            return false;
        }
        var anc = node.IterateAncestorOrSelfAxis(AnyGNode.Instance);
        var top = node;
        while (true)
        {
            var a = (INodeInfo?)anc.Next();
            if (a is null)
            {
                if (_topNodeEquivalent is not null && UType.ChildNodeKinds.Matches(top))
                {
                    _equivalentTopNodeEvaluator ??= _topNodeEquivalent.MakeElaborator().ElaborateForPull();
                    return IsSelected(node, top, _equivalentTopNodeEvaluator, context);
                }
                return false;
            }
            if (MatchesBeneathAnchor(node, a, context))
            {
                return true;
            }
            top = a;
        }
    }

    /// <inheritdoc/>
    public override bool MatchesBeneathAnchor(INodeInfo node, INodeInfo? anchor, IXPathContext context)
    {
        if (!_itemType.Matches(node))
        {
            return false;
        }
        if (anchor is null)
        {
            var ancestors = node.IterateAncestorOrSelfAxis(AnyGNode.Instance);
            while (true)
            {
                var ancestor = (INodeInfo?)ancestors.Next();
                if (ancestor is null)
                {
                    return false;
                }
                if (MatchesBeneathAnchor(node, ancestor, context))
                {
                    return true;
                }
            }
        }
        _equivalentExprEvaluator ??= _equivalentExpr.MakeElaborator().ElaborateForPull();
        return IsSelected(node, anchor, _equivalentExprEvaluator, context);
    }

    private bool IsSelected(INodeInfo node, INodeInfo anchor, PullEvaluator selector, IXPathContext context)
    {
        var c2 = context.NewMinorContext();
        c2.CurrentIterator = new ManualIterator(anchor);
        try
        {
            var nsv = selector(c2);
            while (true)
            {
                var n = (INodeInfo?)nsv.Next();
                if (n is null)
                {
                    return false;
                }
                if (n.Equals(node))
                {
                    return true;
                }
            }
        }
        catch (XPathException.Circularity)
        {
            throw;
        }
        catch (XPathException.StackOverflow)
        {
            throw;
        }
        catch (XPathException e)
        {
            HandleDynamicError(e, c2);
            return false;
        }
    }

    /// <inheritdoc/>
    public override UType UType => _itemType.UType;

    /// <inheritdoc/>
    public override int GetFingerprint(int nodeKind) =>
        _itemType is INamedXNodePredicate p ? p.RequiredFingerprint : -1;

    /// <summary>The item type as a node test (any node, if it isn't one).</summary>
    public INodeTest NodeTest => _itemType as INodeTest ?? AnyGNodeType.Instance;

    /// <inheritdoc/>
    public override IItemType ItemType => _itemType;

    /// <summary>The equivalent expression.</summary>
    public Expression EquivalentExpr => _equivalentExpr;

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is GeneralNodePattern lpp && _equivalentExpr.IsEqual(lpp._equivalentExpr);

    /// <inheritdoc/>
    protected override int ComputeHashCode() => 83641 ^ _equivalentExpr.GetHashCode();

    /// <inheritdoc/>
    public override MatchPattern CopyPattern(RebindingMap rebindings)
    {
        var n = new GeneralNodePattern(_equivalentExpr.Copy(rebindings), _itemType);
        ExpressionTool.CopyLocationInfo(this, n);
        n.OriginalText = OriginalText;
        n._topNodeEquivalent = _topNodeEquivalent?.Copy(rebindings);
        n._precondition = _precondition;
        return n;
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("p.genNode");
        output.EmitAttribute("test", AlphaCode.FromItemType(_itemType));
        _equivalentExpr.Export(output);
        output.EndElement();
    }
}
