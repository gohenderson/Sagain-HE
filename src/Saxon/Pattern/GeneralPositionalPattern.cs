// Ported from net/sf/saxon/pattern/GeneralPositionalPattern.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Expr.Instruct;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Pattern.NodeTest;
using Saxon.Trace;
using Saxon.Trans;
using Saxon.Tree.Iter;
using Saxon.Tree.Util;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Pattern;

/// <summary>
/// A pattern <c>T[E]</c> where <c>T</c> is a node test on the child axis and <c>E</c> may
/// depend on the position, such as <c>para[position() mod 2 = 0]</c> or <c>para[$n]</c>.
/// </summary>
internal class GeneralPositionalPattern : MatchPattern
{
    private Expression _positionExpr;
    private bool _usesPosition = true;

    /// <summary>Creates the pattern.</summary>
    /// <param name="base">The node test.</param>
    /// <param name="positionExpr">The predicate.</param>
    public GeneralPositionalPattern(INodeTest @base, Expression positionExpr)
    {
        NodeTest = @base;
        _positionExpr = positionExpr;
    }

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => new Operand(this, _positionExpr, OperandRole.FocusControlledAction);

    /// <summary>The predicate.</summary>
    public Expression PositionExpr => _positionExpr;

    /// <summary>The node test.</summary>
    public INodeTest NodeTest { get; }

    /// <summary>Sets whether the predicate uses <c>position()</c>.</summary>
    /// <param name="usesPosition">Whether it does.</param>
    public void SetUsesPosition(bool usesPosition) => _usesPosition = usesPosition;

    /// <inheritdoc/>
    public override MatchPattern SimplifyPattern()
    {
        _positionExpr = _positionExpr.Simplify();
        return this;
    }

    /// <inheritdoc/>
    public override MatchPattern TypeCheckPattern(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        var cit = visitor.Configuration.MakeContextItemStaticInfo(ItemType);
        _positionExpr = _positionExpr.TypeCheck(visitor, cit);
        _positionExpr = ExpressionTool.UnsortedIfHomogeneous(_positionExpr, false);
        return this;
    }

    /// <inheritdoc/>
    public override MatchPattern OptimizePattern(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        var config = visitor.Configuration;
        var cit = config.MakeContextItemStaticInfo(ItemType);
        _positionExpr = _positionExpr.Optimize(visitor, cit);
        if (Literal.IsConstantBoolean(_positionExpr, true))
        {
            return new NodeTestPattern(NodeTest);
        }
        if (Literal.IsConstantBoolean(_positionExpr, false))
        {
            return new ItemTypePattern(ErrorType.Instance);
        }
        if ((_positionExpr.Dependencies & StaticProperty.DependsOnPosition) == 0)
        {
            _usesPosition = false;
        }
        if (!FilterExpression.IsPositionalFilter(_positionExpr, config.TypeHierarchy))
        {
            var axis = AxisInfo.Child;
            if (NodeTest.UType.Equals(UType.Attribute))
            {
                axis = AxisInfo.Attribute;
            }
            else if (NodeTest.UType.Equals(UType.Namespace))
            {
                axis = AxisInfo.Namespace;
            }
            var ae = new AxisExpression(axis, NodeTest);
            var fe = new FilterExpression(ae, _positionExpr);
            return PatternMaker.FromExpression(fe, config, true).TypeCheckPattern(visitor, contextInfo);
        }
        return this;
    }

    /// <inheritdoc/>
    public override int Dependencies =>
        _positionExpr.Dependencies & (StaticProperty.DependsOnLocalVariables | StaticProperty.DependsOnUserFunctions);

    /// <inheritdoc/>
    public override int AllocateSlots(SlotManager slotManager, int nextFree) =>
        ExpressionTool.AllocateSlots(_positionExpr, nextFree, slotManager);

    /// <inheritdoc/>
    public override bool Matches(IItem item, IXPathContext context) =>
        item is INodeInfo node && MatchesBeneathAnchor(node, null, context);

    /// <inheritdoc/>
    public override bool MatchesBeneathAnchor(INodeInfo node, INodeInfo? anchor, IXPathContext context)
    {
        if (!NodeTest.Test(node))
        {
            return false;
        }
        var c2 = context.NewMinorContext();
        c2.CurrentIterator = new ManualIterator(node);
        try
        {
            IXPathContext c = c2;
            var actualPosition = -1;
            if (_usesPosition)
            {
                actualPosition = GetActualPosition(node, int.MaxValue, context.CurrentIterator);
                var c3 = c2.NewMinorContext();
                c3.CurrentIterator = new ManualIterator(node, actualPosition);
                c = c3;
            }
            var predicate = _positionExpr.EvaluateItem(c);
            if (predicate is NumericValue)
            {
                var position = (NumericValue)_positionExpr.EvaluateItem(context)!;
                var requiredPos = position.AsSubscript();
                if (actualPosition < 0 && requiredPos != -1)
                {
                    actualPosition = GetActualPosition(node, requiredPos, context.CurrentIterator);
                }
                return requiredPos != -1 && actualPosition == requiredPos;
            }
            return ExpressionTool.EffectiveBooleanValue(predicate);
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

    /// <summary>
    /// The node's position among the siblings that match the node test: the focus iterator's
    /// if it's a <see cref="FocusTrackingIterator"/>, which remembers the last one, else counted.
    /// </summary>
    private int GetActualPosition(INodeInfo node, int max, IFocusIterator? iterator) =>
        iterator is FocusTrackingIterator fti
            ? fti.GetSiblingPosition(node, NodeTest, max)
            : Navigator.GetSiblingPosition(node, NodeTest, max);

    /// <inheritdoc/>
    public override UType UType => NodeTest.UType;

    /// <inheritdoc/>
    public override int GetFingerprint(int nodeKind) =>
        NodeTest is INamedXNodePredicate p ? p.RequiredFingerprint : -1;

    /// <inheritdoc/>
    public override IItemType ItemType => NodeTest.ItemType;

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is GeneralPositionalPattern fp && NodeTest.Equals(fp.NodeTest) && _positionExpr.IsEqual(fp._positionExpr);

    /// <inheritdoc/>
    protected override int ComputeHashCode() => NodeTest.GetHashCode() ^ _positionExpr.GetHashCode();

    /// <inheritdoc/>
    public override MatchPattern CopyPattern(RebindingMap rebindings)
    {
        var n = new GeneralPositionalPattern(NodeTest, _positionExpr.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, n);
        n.OriginalText = OriginalText;
        return n;
    }

    /// <inheritdoc/>
    public override string Reconstruct() => NodeTest + "[" + _positionExpr + "]";

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("p.genPos");
        output.EmitAttribute("test", AlphaCode.FromItemType(NodeTest.ItemType));
        if (!_usesPosition)
        {
            // the flag is this way round for compatibility with Saxon 9.8
            output.EmitAttribute("flags", "P");
        }
        _positionExpr.Export(output);
        output.EndElement();
    }
}
