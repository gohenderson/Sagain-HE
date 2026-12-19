// Ported from net/sf/saxon/expr/RootExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Type.GNode;

namespace Sagain.Expr;

/// <summary>The expression <c>/</c>: the document node at the root of the context node's tree.</summary>
/// <remarks>
/// JNodes aren't ported, so the JNode branches are left out and <see cref="ItemType"/>, before
/// type checking, is a choice of the document node kind alone. Not ported:
/// export and streaming.
/// </remarks>
internal class RootExpression : Expression
{
    private bool _contextMaybeUndefined = true;
    private bool _doneWarnings;
    private IItemType? _itemType;

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var th = visitor.Configuration.TypeHierarchy;
        if (contextInfo is null || contextInfo.ItemType is null || contextInfo.ItemType.Equals(ErrorType.Instance))
        {
            throw new XPathException(NoContextMessage + ": the context item is absent")
                .WithErrorCode("XPDY0002")
                .AsTypeError()
                .WithLocation(Location);
        }
        if (!_doneWarnings && contextInfo.IsParentless &&
            th.Relationship(contextInfo.ItemType, NodeKindType.Document) == Affinity.Disjoint)
        {
            visitor.IssueWarning(NoContextMessage + ": the context item is parentless and is not a document node",
                                 "SXWN9026", Location);
            _doneWarnings = true;
        }
        _contextMaybeUndefined = contextInfo.Optionality != Optionality.Required;
        if (th.IsSubType(contextInfo.ItemType, AnyXNodeType.Instance))
        {
            _itemType = NodeKindType.Document;
            if (th.IsSubType(contextInfo.ItemType, NodeKindType.Document))
            {
                // the root of a document node is the node itself
                var cie = new ContextItemExpression();
                ExpressionTool.CopyLocationInfo(this, cie);
                cie.StaticInfo = contextInfo;
                return cie;
            }
        }
        else if (th.Relationship(contextInfo.ItemType, AnyGNodeType.Instance) == Affinity.Disjoint)
        {
            throw new XPathException(NoContextMessage + ": the context item is not a node")
                .WithErrorCode("XPTY0020")
                .AsTypeError()
                .WithLocation(Location);
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo) =>
        TypeCheck(visitor, contextInfo);

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() =>
        StaticProperty.OrderedNodeset |
        StaticProperty.ContextDocumentNodeset |
        StaticProperty.SingleDocumentNodeset |
        StaticProperty.NoNodesNewlyCreated;

    /// <summary>Whether the context item might be absent.</summary>
    public bool IsContextPossiblyUndefined => _contextMaybeUndefined;

    /// <summary>The start of the error messages: "Leading '/' selects nothing".</summary>
    protected virtual string NoContextMessage => "Leading '/' selects nothing";

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) => other is RootExpression;

    /// <inheritdoc/>
    public override Pattern.MatchPattern ToPattern(Configuration config, bool firstInPath) =>
        new Pattern.ItemTypePattern(NodeKindType.Document);

    /// <inheritdoc/>
    protected sealed override int ComputeCardinality() => StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override IItemType ItemType => _itemType ?? ChoiceItemType.Of(NodeKindType.Document);

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType)
    {
        if (contextItemType is null)
        {
            throw new ArgumentNullException(nameof(contextItemType));
        }
        var maybeX = contextItemType.Overlaps(UType.XNode);
        var maybeJ = contextItemType.Overlaps(UType.JNode);
        if (maybeX && maybeJ)
        {
            return UType.Document.Union(UType.JNode);
        }
        if (maybeX)
        {
            return UType.Document;
        }
        return maybeJ ? UType.JNode : UType.Void;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => EvaluateMethod;

    /// <inheritdoc/>
    protected override int ComputeHashCode() => -1655731910; // Java "RootExpression".hashCode()

    /// <summary>The root node of the context item's tree, which must be a document node.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">The context item is absent (XPDY0002) or not a node (XPTY0020), or the root isn't a document node (XPDY0050).</exception>
    public IGNode? GetNode(IXPathContext context)
    {
        var current = (context ?? throw new ArgumentNullException(nameof(context))).ContextItem;
        if (current is null)
        {
            DynamicError("Finding root of tree: the context item is absent", "XPDY0002", context);
        }
        if (current is INodeInfo node)
        {
            var doc = node.Root;
            if (doc.NodeKind != SaxonType.Document)
            {
                DynamicError("The root of the tree containing the context item is not a document node", "XPDY0050", context);
            }
            return doc;
        }
        TypeError("Finding root of tree: the context item is not a node", "XPTY0020", context);
        return null;
    }

    /// <inheritdoc/>
    public override int IntrinsicDependencies => StaticProperty.DependsOnContextDocument;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new RootExpression();
        ExpressionTool.CopyLocationInfo(this, exp);
        return exp;
    }

    /// <inheritdoc/>
    public override string ToString() => "(/)";

    /// <inheritdoc/>
    public override string ExpressionName => "root";

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => SingletonIterator.MakeIterator(GetNode(context));

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => GetNode(context);

    /// <inheritdoc/>
    public override bool EffectiveBooleanValue(IXPathContext context) => GetNode(context) is not null;

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new RootExprElaborator();

    /// <summary>Evaluates <c>/</c>.</summary>
    public class RootExprElaborator : ItemElaborator
    {
        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (RootExpression)Expression;
            return expr.GetNode;
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("root", this);
        output.EndElement();
    }
}
