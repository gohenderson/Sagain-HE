// Ported from net/sf/saxon/expr/AdjacentTextNodeMerger.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// Merges adjacent text nodes in the result of an expression, and drops empty ones: as XSLT
/// requires before the content of an attribute, comment or other leaf node is atomized.
/// </summary>
internal sealed class AdjacentTextNodeMerger : UnaryExpression
{
    /// <summary>Makes the merger.</summary>
    /// <param name="p0">The expression.</param>
    public AdjacentTextNodeMerger(Expression p0)
        : base(p0)
    {
    }

    /// <summary>A merger for an expression, or the expression itself if it is a literal atomic sequence.</summary>
    /// <param name="base">The expression.</param>
    public static Expression MakeAdjacentTextNodeMerger(Expression @base) =>
        @base is Literal lit && lit.GroundedValue is IAtomicSequence ? @base : new AdjacentTextNodeMerger(@base);

    /// <inheritdoc/>
    protected override OperandRole OperandRole => OperandRole.SameFocusAction;

    /// <inheritdoc/>
    public override Expression Simplify()
    {
        var operand = BaseExpression;
        return operand is Literal lit && lit.GroundedValue is AtomicValue ? operand : base.Simplify();
    }

    // Whether an expression can deliver more than one text node.
    private static bool CanDeliverAdjacentTextNodes(Expression expr, TypeHierarchy th) =>
        th.Relationship(expr.ItemType, NodeKindType.Text) != Affinity.Disjoint && Value.Cardinality.AllowsMany(expr.Cardinality);

    /// <summary>Type-checks the expression, removing the merger where it can't be needed.</summary>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        if (contextInfo is null)
        {
            throw new ArgumentNullException(nameof(contextInfo));
        }
        Operand.TypeCheck(visitor, contextInfo);
        var th = visitor.Configuration.TypeHierarchy;
        if (!CanDeliverAdjacentTextNodes(BaseExpression, th))
        {
            var b = BaseExpression;
            b.ParentExpression = ParentExpression;
            return b;
        }
        if (BaseExpression is Choose choose)
        {
            // Merge adjacent text nodes in each branch separately
            for (var i = 0; i < choose.Size; i++)
            {
                if (CanDeliverAdjacentTextNodes(choose.GetAction(i), th))
                {
                    choose.SetAction(i, new AdjacentTextNodeMerger(choose.GetAction(i)));
                }
            }
            return choose;
        }
        if (BaseExpression is Block block)
        {
            // Check whether the block can deliver adjacent text nodes; if not, the merger isn't needed
            var prevtext = false;
            var needed = false;
            var maybeEmpty = false;
            foreach (var o in block.Operanda)
            {
                var action = o.ChildExpression;
                bool maybetext;
                if (action is ValueOf valueOf)
                {
                    maybetext = true;
                    var content = valueOf.Select;
                    if (content is StringLiteral sl)
                    {
                        // if it's empty, an empty text node will be generated
                        maybeEmpty |= sl.UnicodeString.IsEmpty;
                    }
                    else
                    {
                        maybeEmpty = true;
                    }
                }
                else
                {
                    maybetext = action.GetStaticUType(contextInfo.ContextItemUType).Overlaps(UType.Text);
                    maybeEmpty |= maybetext;
                }
                if (prevtext && maybetext)
                {
                    needed = true;
                    break; // may contain adjacent text nodes
                }
                if (maybetext && Value.Cardinality.AllowsMany(action.Cardinality))
                {
                    needed = true;
                    break; // may contain adjacent text nodes
                }
                prevtext = maybetext;
            }
            if (!needed)
            {
                // We don't need to merge adjacent text nodes, but we still need to remove empty ones.
                return maybeEmpty ? new EmptyTextNodeRemover(block) : block;
            }
        }
        return this;
    }

    /// <inheritdoc/>
    public override IItemType ItemType => BaseExpression.ItemType;

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) => BaseExpression.GetStaticUType(contextItemType);

    /// <inheritdoc/>
    protected override int ComputeCardinality() => BaseExpression.Cardinality | StaticProperty.AllowsZero;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var a2 = new AdjacentTextNodeMerger(BaseExpression.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, a2);
        return a2;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => ProcessMethod | IterateMethod | ItemFeedMethod | WatchMethod;

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) =>
        new AdjacentTextNodeMergingIterator(BaseExpression.Iterate(context));

    /// <inheritdoc/>
    public override string ExpressionName => "mergeAdj";

    /// <summary>Whether an item is a text node.</summary>
    /// <param name="item">The item, or null.</param>
    public static bool IsTextNode(IItem? item) => item is INodeInfo { NodeKind: SaxonType.Text };

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new AdjacentTextNodeMergerElaborator();

    /// <summary>Evaluates the merger.</summary>
    public class AdjacentTextNodeMergerElaborator : PullElaborator
    {
        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (AdjacentTextNodeMerger)Expression;
            var baseEval = expr.BaseExpression.MakeElaborator().ElaborateForPull();
            return context => new AdjacentTextNodeMergingIterator(baseEval(context));
        }
    }
}
