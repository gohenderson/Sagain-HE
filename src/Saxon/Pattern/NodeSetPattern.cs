// Ported from net/sf/saxon/pattern/NodeSetPattern.java (Saxon-HE 13.1).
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
using Saxon.Type;
using Saxon.Type.GNode;
using Saxon.Value;

namespace Saxon.Pattern;

/// <summary>
/// A pattern that matches the nodes an expression selects, such as <c>$nodes</c>,
/// <c>id('a')</c> or <c>key('k', 'v')</c>.
/// </summary>
/// <remarks>The Java's <c>GroundedValue.containsNode</c> for a global variable's value is a
/// search through the value's items here (<see cref="SingletonIntersectExpression.ContainsNode"/>),
/// which gives the same answer.</remarks>
internal class NodeSetPattern : MatchPattern
{
    private readonly Operand _selectionOp;
    private IItemType? _itemType;

    /// <summary>Creates the pattern.</summary>
    /// <param name="exp">The expression that selects the nodes.</param>
    public NodeSetPattern(Expression exp) => _selectionOp = new Operand(this, exp, OperandRole.Navigate);

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => _selectionOp;

    /// <summary>The expression that selects the nodes.</summary>
    public Expression SelectionExpression => _selectionOp.ChildExpression;

    /// <inheritdoc/>
    public override MatchPattern TypeCheckPattern(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        _selectionOp.ChildExpression = SelectionExpression.TypeCheck(visitor, contextInfo);
        RoleDiagnostic Role() => new(RoleDiagnostic.MatchPattern, SelectionExpression.ToString(), 0);
        var tc = visitor.Configuration.GetTypeChecker(false);
        Expression checkedExp;
        try
        {
            checkedExp = tc.StaticTypeCheck(SelectionExpression, SequenceType.NodeSequence, Role, visitor);
        }
        catch (XPathException e)
        {
            visitor.IssueWarning("Pattern will never match anything. " + e.Message, "SXWN9015", Location);
            checkedExp = Literal.MakeEmptySequence();
        }
        _selectionOp.ChildExpression = checkedExp;
        _itemType = SelectionExpression.ItemType;
        return this;
    }

    /// <inheritdoc/>
    public override MatchPattern OptimizePattern(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        // The Java asks the optimizer (Optimizer.optimizeNodeSetPattern), which does nothing in Saxon-HE.
        return this;
    }

    /// <summary>Sets the item type.</summary>
    /// <param name="type">The item type.</param>
    public void SetItemType(IItemType type) => _itemType = type;

    /// <inheritdoc/>
    public override int Dependencies => SelectionExpression.Dependencies;

    /// <inheritdoc/>
    public override int AllocateSlots(SlotManager slotManager, int nextFree) =>
        ExpressionTool.AllocateSlots(SelectionExpression, nextFree, slotManager);

    /// <inheritdoc/>
    public override ISequenceIterator SelectNodes(ITreeInfo document, IXPathContext context)
    {
        var c2 = context.NewMinorContext();
        c2.CurrentIterator = new ManualIterator(document.RootNode);
        return SelectionExpression.Iterate(c2);
    }

    /// <inheritdoc/>
    public override bool Matches(IItem item, IXPathContext context)
    {
        if (item is not INodeInfo node)
        {
            return false;
        }
        try
        {
            var exp = SelectionExpression;
            if (exp is GlobalVariableReference gvr)
            {
                var value = gvr.EvaluateVariable(context);
                return SingletonIntersectExpression.ContainsNode(value.Iterate(), node);
            }
            return SingletonIntersectExpression.ContainsNode(exp.Iterate(context), node);
        }
        catch (XPathException.Circularity)
        {
            throw;
        }
        catch (XPathException.StackOverflow)
        {
            throw;
        }
        catch (XPathException)
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public override UType UType => ItemType.UType;

    /// <inheritdoc/>
    public override IItemType ItemType
    {
        get
        {
            _itemType ??= SelectionExpression.ItemType;
            return _itemType is INodeTest ? _itemType : AnyXNodeType.Instance;
        }
    }

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is NodeSetPattern nsp && nsp.SelectionExpression.IsEqual(SelectionExpression);

    /// <inheritdoc/>
    protected override int ComputeHashCode() => 0x73108728 ^ SelectionExpression.GetHashCode();

    /// <inheritdoc/>
    public override MatchPattern CopyPattern(RebindingMap rebindings)
    {
        var n = new NodeSetPattern(SelectionExpression.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, n);
        n.OriginalText = OriginalText;
        return n;
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("p.nodeSet");
        if (_itemType is not null)
        {
            output.EmitAttribute("test", AlphaCode.FromItemType(_itemType));
        }
        SelectionExpression.Export(output);
        output.EndElement();
    }
}
