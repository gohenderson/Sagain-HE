// Ported from net/sf/saxon/expr/EmptyTextNodeRemover.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Type;

namespace Sagain.Expr;

/// <summary>Drops empty text nodes from the result of an expression.</summary>
internal sealed class EmptyTextNodeRemover : UnaryExpression
{
    /// <summary>Makes the remover.</summary>
    /// <param name="p0">The expression.</param>
    public EmptyTextNodeRemover(Expression p0)
        : base(p0)
    {
    }

    /// <inheritdoc/>
    public override IItemType ItemType => BaseExpression.ItemType;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => BaseExpression.Cardinality | StaticProperty.AllowsZero;

    /// <inheritdoc/>
    protected override OperandRole OperandRole => OperandRole.SameFocusAction;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var e2 = new EmptyTextNodeRemover(BaseExpression.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, e2);
        return e2;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod | ItemFeedMethod | WatchMethod;

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) =>
        new ItemMappingIterator(BaseExpression.Iterate(context), MapItem);

    /// <summary>The item, or null if it is an empty text node.</summary>
    /// <param name="item">The item.</param>
    public static IItem? MapItem(IItem item) =>
        item is INodeInfo { NodeKind: SaxonType.Text } && item.UnicodeStringValue.IsEmpty ? null : item;

    /// <inheritdoc/>
    public override string ExpressionName => "emptyTextNodeRemover";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new EmptyTextNodeRemoverElaborator();

    /// <summary>Evaluates the remover.</summary>
    public class EmptyTextNodeRemoverElaborator : PullElaborator
    {
        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (EmptyTextNodeRemover)Expression;
            var baseEval = expr.BaseExpression.MakeElaborator().ElaborateForPull();
            return context => new ItemMappingIterator(baseEval(context), MapItem);
        }
    }
}
