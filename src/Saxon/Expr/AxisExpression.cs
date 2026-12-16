// Ported from net/sf/saxon/expr/AxisExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Pattern.NodeTest;
using Sagain.Pattern.QName;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Tree.Tiny;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Type.GNode;

namespace Sagain.Expr;

/// <summary>
/// An axis step, such as <c>child::foo</c> or <c>@id</c>: the nodes reached from the context
/// node along an axis that pass a node test.
/// </summary>
/// <remarks>
/// Not ported: XPath 4.0's coercion of a context value that isn't a GNode
/// (<c>GNodeSequenceConverter</c>), the JNode branches (JNodes aren't ported), including those of
/// <see cref="ToPattern"/>, export, and the streaming preconditions. Where the Java builds a
/// <c>CombinedNodeTest</c> for the static type (which Saxon-HE reaches only with the "d"
/// optimizer option, not in its default set) the port throws
/// <see cref="NotSupportedException"/>. HE has no schema, so the static cardinality of a named
/// child, descendant or attribute step uses the answers <c>xs:anyType</c> and
/// <c>xs:untyped</c> give, which are the only complex types it has.
/// </remarks>
internal sealed class AxisExpression : Expression
{
    private int _axis;
    private INodeTest? _test;
    private IItemType? _itemType;
    private ContextItemStaticInfo _staticInfo = ContextItemStaticInfo.Default;
    private bool _doneTypeCheck;
    private bool _doneOptimize;

    /// <summary>Creates an axis step.</summary>
    /// <param name="axis">The axis, an <see cref="AxisInfo"/> constant.</param>
    /// <param name="nodeTest">The node test, or null to select every node on the axis.</param>
    public AxisExpression(int axis, INodeTest? nodeTest)
    {
        _axis = axis;
        _test = nodeTest;
    }

    /// <summary>The axis, an <see cref="AxisInfo"/> constant.</summary>
    public int Axis
    {
        get => _axis;
        set => _axis = value;
    }

    /// <summary>The node test, or null if every node on the axis is selected.</summary>
    public INodeTest? NodeTest
    {
        get => _test;
        set => _test = value;
    }

    /// <inheritdoc/>
    public override string ExpressionName => "axisStep";

    /// <inheritdoc/>
    public override Expression Simplify()
    {
        var e2 = base.Simplify();
        if (!ReferenceEquals(e2, this))
        {
            return e2;
        }
        if ((_test is null || _test is AnyGNodeType) && (_axis == AxisInfo.Parent || _axis == AxisInfo.Ancestor))
        {
            _test = MultipleNodeKindTest.ParentNode;
        }
        return this;
    }

    /// <inheritdoc/>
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
        var config = visitor.Configuration;
        var th = config.TypeHierarchy;
        var contextItemType = contextInfo.ItemType;
        var noWarnings = _doneOptimize || (_doneTypeCheck && _staticInfo.ItemType.Equals(contextItemType));
        _doneTypeCheck = true;
        if (ReferenceEquals(contextItemType, ErrorType.Instance))
        {
            throw new XPathException("Axis step " + this + " cannot be used here: the context item is absent")
                .WithErrorCode("XPDY0002")
                .WithLocation(Location);
        }
        if (visitor.StaticContext.XPathVersion >= 40 && !th.IsSubType(contextItemType, AnyGNodeType.Instance))
        {
            throw new NotSupportedException("XPath 4.0 coercion of the context value to a GNode is not ported yet");
        }

        if (contextInfo.Cardinality != StaticProperty.AllowsOne)
        {
            var slash = new SlashExpression(new ContextValueExpression(), this);
            Expression sortedSlash = new DocumentSorter(slash);
            ExpressionTool.CopyLocationInfo(this, sortedSlash);
            return sortedSlash;
        }
        _staticInfo = contextInfo;

        if (!UType.GNode.Subsumes(contextItemType.UType))
        {
            var relation = th.Relationship(contextItemType, AnyXNodeType.Instance);
            if (relation == Affinity.Disjoint)
            {
                throw new XPathException("Axis step " + this + " cannot be used here: the context item is not a node")
                    .AsTypeError()
                    .WithErrorCode("XPTY0020")
                    .WithLocation(Location);
            }
            if (relation is Affinity.Overlaps or Affinity.Subsumes)
            {
                var thisExp = CheckPlausibility(visitor, contextInfo, !noWarnings);
                if (Literal.IsEmptySequence(thisExp))
                {
                    return thisExp;
                }
                var exp = new ContextItemExpression();
                ExpressionTool.CopyLocationInfo(this, exp);
                var axis = _axis;
                var checker = new ItemChecker(exp, AnyXNodeType.Instance,
                    () => new RoleDiagnostic(RoleDiagnostic.AxisStep, "", axis, "XPTY0020"));
                ExpressionTool.CopyLocationInfo(this, checker);
                var step = new SimpleStepExpression(checker, thisExp);
                ExpressionTool.CopyLocationInfo(this, step);
                return step;
            }
        }

        if (th.IsSubType(contextItemType, AnyXNodeType.Instance))
        {
            if (_test is null)
            {
                return new AxisExpression(_axis, AnyXNodeType.Instance);
            }
            if (_test is NodeTestStar star)
            {
                return new AxisExpression(_axis, NodeKindType.Of(star.DefaultNodeKind));
            }
            if (ReferenceEquals(_test, MultipleNodeKindTest.ParentNode))
            {
                return new AxisExpression(_axis, MultipleNodeKindTest.ParentXNode);
            }
        }

        return visitor.StaticContext.OptimizerOptions.IsSet(OptimizerOptions.VoidExpressions)
            ? CheckPlausibility(visitor, contextInfo, !noWarnings)
            : this;
    }

    private Expression CheckPlausibility(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo, bool warnings)
    {
        var contextType = contextInfo.ItemType;
        if (contextType is not INodeTest)
        {
            contextType = AnyGNodeType.Instance;
        }

        var axisName = AxisInfo.AxisName[_axis];
        if (_test is not null && !AxisInfo.GetTargetUType(UType.GNode, _axis).Overlaps(_test.UType))
        {
            if (warnings)
            {
                visitor.IssueWarning("The " + axisName + " axis will never select " +
                                     _test.UType.ToStringWithIndefiniteArticle(),
                                     "SXWN9037", Location);
            }
            return Literal.MakeEmptySequence();
        }

        if (_test is not null && _axis == AxisInfo.Namespace)
        {
            var qNameTest = _test.QNameTest;
            if (qNameTest is NamespaceQNameTest nqt && nqt.Namespace.IsEmpty)
            {
                qNameTest = AnyQNameTest.Instance;
            }
            if (qNameTest is NamespaceQNameTest ||
                (qNameTest is SpecificQNameTest sqt && !sqt.StructuredQName.NamespaceUri.IsEmpty))
            {
                if (warnings)
                {
                    visitor.IssueWarning("The names of namespace nodes are never prefixed, so this axis step will never select anything",
                                         "SXWN9037", Location);
                }
                return Literal.MakeEmptySequence();
            }
        }

        var originUType = contextType.UType;
        var targetUType = AxisInfo.GetTargetUType(originUType, _axis);
        var testUType = _test is null ? UType.XNode : _test.UType;
        if (targetUType.Equals(UType.Void))
        {
            if (warnings)
            {
                visitor.IssueWarning("The " + axisName + " axis starting at " +
                                     originUType.ToStringWithIndefiniteArticle() + " will never select anything",
                                     "SXWN9037", Location);
            }
            return Literal.MakeEmptySequence();
        }

        if (contextInfo.IsParentless && (_axis == AxisInfo.Parent || _axis == AxisInfo.Ancestor))
        {
            if (warnings)
            {
                visitor.IssueWarning("The " + axisName + " axis will never select anything because the context item is parentless",
                                     "SXWN9037", Location);
            }
            return Literal.MakeEmptySequence();
        }

        if (!targetUType.Overlaps(testUType))
        {
            if (warnings)
            {
                visitor.IssueWarning("The " + axisName + " axis starting at " +
                                     originUType.ToStringWithIndefiniteArticle() + " will never select " +
                                     _test!.UType.ToStringWithIndefiniteArticle(),
                                     "SXWN9037", Location);
            }
            return Literal.MakeEmptySequence();
        }

        // If the axis includes self, but only the self node can match, use the self axis.
        var nonSelf = AxisInfo.ExcludeSelfAxis[_axis];
        if (_axis != nonSelf)
        {
            var nonSelfTarget = AxisInfo.GetTargetUType(originUType, nonSelf);
            if (!nonSelfTarget.Overlaps(testUType))
            {
                _axis = AxisInfo.Self;
                targetUType = AxisInfo.GetTargetUType(originUType, _axis);
            }
        }

        if (targetUType.Overlaps(UType.XNode) && testUType.Overlaps(UType.JNode))
        {
            return this;
        }

        var target = targetUType.ToItemType();
        if (_test is null || _test is AnyXNodeType)
        {
            _itemType = target;
        }
        else if (target is AnyXNodeType || targetUType.Subsumes(_test.UType))
        {
            _itemType = _test.ItemType;
        }
        else if (target is INodeTest targetTest)
        {
            _itemType = new CombinedNodeTest(targetTest, OperatorSymbol.Intersect, _test).ItemType;
        }
        else
        {
            _itemType = target;
        }

        // Optimizer.checkAxisExprAgainstSchema does nothing in Saxon-HE.
        return this;
    }

    /// <summary>The item type the step delivers, set from outside (Java <c>setItemType</c>).</summary>
    /// <param name="type">The type.</param>
    public void SetItemType(IItemType type) => _itemType = type;

    /// <summary>The static type of the context item.</summary>
    public IItemType ContextItemType => _staticInfo.ItemType;

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        _doneOptimize = true; // no more warnings about empty axes
        _staticInfo = contextInfo ?? throw new ArgumentNullException(nameof(contextInfo));
        return this;
    }

    /// <inheritdoc/>
    public override double Cost => _axis switch
    {
        AxisInfo.Self or AxisInfo.Parent or AxisInfo.Attribute => 1,
        AxisInfo.Child or AxisInfo.FollowingSibling or AxisInfo.PrecedingSibling or AxisInfo.Ancestor
            or AxisInfo.AncestorOrSelf => 5,
        _ => 20,
    };

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is AxisExpression a && _axis == a._axis && Equals(_test, a._test);

    /// <inheritdoc/>
    protected override int ComputeHashCode()
    {
        // The Java's operator precedence: (9375162 + axis) << 20.
        var h = (9375162 + _axis) << 20;
        if (_test is not null)
        {
            h ^= _test.GetHashCode();
        }
        return h;
    }

    /// <inheritdoc/>
    /// <remarks>The Java's patterns for JNodes (XPath 4.0) aren't ported.</remarks>
    public override Pattern.MatchPattern ToPattern(Configuration config, bool firstInPath)
    {
        INodeTest test = _test ?? AnyGNodeType.Instance;
        Pattern.MatchPattern pat;
        test = test.AsXNodeTest(config);
        if (test is AnyXNodeType && (_axis == AxisInfo.Child || _axis == AxisInfo.Descendant || _axis == AxisInfo.Self))
        {
            test = Pattern.MultipleNodeKindTest.ChildNode;
        }
        var kind = test.ItemType.PrimitiveType;
        if (_axis == AxisInfo.Self)
        {
            pat = new Pattern.NodeTestPattern(test);
        }
        else if (_axis == AxisInfo.Attribute)
        {
            if (kind == SaxonType.XNode || kind == SaxonType.GNode)
            {
                // attribute::node() matches any attribute, and only an attribute
                pat = new Pattern.NodeTestPattern(NodeKindType.Attribute);
            }
            else if (!AxisInfo.ContainsNodeKind(_axis, kind))
            {
                // for example, attribute::comment()
                pat = new Pattern.ItemTypePattern(ErrorType.Instance);
            }
            else
            {
                pat = new Pattern.NodeTestPattern(test);
            }
        }
        else if (_axis == AxisInfo.Child || _axis == AxisInfo.Descendant || _axis == AxisInfo.DescendantOrSelf)
        {
            pat = !AxisInfo.ContainsNodeKind(_axis, kind)
                ? new Pattern.ItemTypePattern(ErrorType.Instance)
                : new Pattern.NodeTestPattern(test);
        }
        else if (_axis == AxisInfo.Namespace)
        {
            if (kind == SaxonType.XNode)
            {
                // namespace::node() matches any namespace, and only a namespace
                pat = new Pattern.NodeTestPattern(NodeKindType.Namespace);
            }
            else if (!AxisInfo.ContainsNodeKind(_axis, kind))
            {
                // for example, namespace::comment()
                pat = new Pattern.ItemTypePattern(ErrorType.Instance);
            }
            else
            {
                pat = new Pattern.NodeTestPattern(test);
            }
        }
        else
        {
            throw new XPathException("Only downwards axes are allowed in a pattern", "XTSE0340");
        }
        ExpressionTool.CopyLocationInfo(this, pat);
        return pat;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var a2 = new AxisExpression(_axis, _test)
        {
            _itemType = _itemType,
            _staticInfo = _staticInfo,
            _doneTypeCheck = _doneTypeCheck,
            _doneOptimize = _doneOptimize,
        };
        ExpressionTool.CopyLocationInfo(this, a2);
        return a2;
    }

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() =>
        StaticProperty.ContextDocumentNodeset |
        StaticProperty.SingleDocumentNodeset |
        StaticProperty.NoNodesNewlyCreated |
        (AxisInfo.IsForwards[_axis] ? StaticProperty.OrderedNodeset : StaticProperty.ReverseDocumentOrder) |
        (AxisInfo.IsPeerAxis[_axis] || IsPeerNodeTest(_test) ? StaticProperty.PeerNodeset : 0) |
        (AxisInfo.IsSubtreeAxis[_axis] ? StaticProperty.SubtreeNodeset : 0) |
        (_axis == AxisInfo.Attribute || _axis == AxisInfo.Namespace ? StaticProperty.AttributeNsNodeset : 0);

    private static bool IsPeerNodeTest(INodeTest? test)
    {
        if (test is null)
        {
            return false;
        }
        var uType = test.UType;
        if (uType.Overlaps(UType.Element))
        {
            return false;
        }
        return !uType.Overlaps(UType.Document) || uType.Equals(UType.Document);
    }

    /// <inheritdoc/>
    public override IItemType ItemType
    {
        get
        {
            if (_itemType is not null)
            {
                return _itemType;
            }
            int p = AxisInfo.PrincipalNodeType[_axis];
            return p switch
            {
                SaxonType.Attribute or SaxonType.Namespace => NodeKindType.MakeNodeKindTest(p),
                _ => _test is null ? AnyGNodeType.Instance : _test.ItemType,
            };
        }
    }

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType)
    {
        var reachable = AxisInfo.GetTargetUType(contextItemType, _axis);
        return _test is null ? reachable : reachable.Intersection(_test.UType);
    }

    /// <inheritdoc/>
    public override int IntrinsicDependencies => StaticProperty.DependsOnContextItem;

    /// <inheritdoc/>
    protected override int ComputeCardinality()
    {
        if (_staticInfo.ItemType is not GNodeType gNodeType || _test is null)
        {
            return StaticProperty.AllowsZeroOrMore;
        }
        if (_test is INamedXNodePredicate named && named.RequiredFingerprint != -1)
        {
            var contentType = gNodeType.ContentType;
            var complex = contentType is AnyType or Untyped;
            if (_axis == AxisInfo.Attribute && named.NodeKind == SaxonType.Attribute)
            {
                if (complex)
                {
                    // ComplexType.getAttributeUseCardinality, for xs:anyType and xs:untyped.
                    var card = StaticProperty.AllowsZeroOrOne;
                    if (!named.IsFingerprintSufficient)
                    {
                        card = Value.Cardinality.Union(card, StaticProperty.AllowsZero);
                    }
                    return card;
                }
                return contentType is ISimpleType ? StaticProperty.Empty : StaticProperty.AllowsZeroOrOne;
            }
            if ((_axis == AxisInfo.Child || _axis == AxisInfo.Descendant) && named.NodeKind == SaxonType.Element)
            {
                // getElementParticleCardinality and getDescendantElementCardinality, likewise.
                return complex ? StaticProperty.AllowsZeroOrMore : StaticProperty.Empty;
            }
        }
        return _axis == AxisInfo.Self ? StaticProperty.AllowsZeroOrOne : StaticProperty.AllowsZeroOrMore;
    }

    /// <inheritdoc/>
    public override bool IsSubtreeExpression => AxisInfo.IsSubtreeAxis[_axis];

    /// <summary>Whether the context item might be absent when the step is evaluated.</summary>
    public bool IsContextPossiblyUndefined => _staticInfo.Optionality != Optionality.Required;

    /// <summary>What is known statically about the context item.</summary>
    public ContextItemStaticInfo ContextItemStaticInfo => _staticInfo;

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod;

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var item = context.ContextItem;
        if (item is null)
        {
            throw new XPathException("The context item for axis step " + this + " is absent")
                .WithErrorCode("XPDY0002")
                .WithXPathContext(context)
                .WithLocation(Location)
                .AsTypeError();
        }
        if (item is not INodeInfo node)
        {
            throw new XPathException("The context item for axis step " + this + " is not a node")
                .WithErrorCode("XPTY0020")
                .WithXPathContext(context)
                .WithLocation(Location)
                .AsTypeError();
        }
        return Navigator.IterateAxis(node, _axis, _test);
    }

    /// <summary>Iterates along the axis from a given node.</summary>
    /// <param name="origin">The node to start from.</param>
    public ISequenceIterator Iterate(IGNode origin) => Navigator.IterateAxis(origin, _axis, _test);

    /// <inheritdoc/>
    public override string ToString() => AxisInfo.AxisName[_axis] + "::" + (_test is null ? "gnode()" : _test.ToString());

    /// <inheritdoc/>
    public override string ToShortString()
    {
        var fsb = new StringBuilder(16);
        if (_axis == AxisInfo.Attribute)
        {
            fsb.Append('@');
        }
        else if (_axis != AxisInfo.Child)
        {
            fsb.Append(AxisInfo.AxisName[_axis]).Append("::");
        }
        fsb.Append(_test is null ? "gnode()" : _test.ToString());
        return fsb.ToString();
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new AxisExpressionElaborator();

    /// <summary>Evaluates an axis step, with a specialized evaluator for each axis.</summary>
    internal class AxisExpressionElaborator : PullElaborator
    {
        /// <summary>The error for an axis step from a node that doesn't exist (Java <c>reportDoesNotExist</c>, which throws it).</summary>
        private static XPathException DoesNotExist(Expression expression, IXPathContext context) =>
            new XPathException("The context item for axis step " + expression + " is absent")
                .WithErrorCode("XPDY0002")
                .WithXPathContext(context)
                .WithLocation(expression.Location)
                .AsTypeError();

        /// <summary>The error for an axis step from an item that isn't a node (Java <c>reportIsNotNode</c>, which throws it).</summary>
        private static XPathException IsNotNode(Expression expression, IXPathContext context) =>
            new XPathException("The context item for axis step " + expression + " is not a node")
                .WithErrorCode("XPTY0020")
                .WithXPathContext(context)
                .WithLocation(expression.Location)
                .AsTypeError();

        private static Func<IXPathContext, IGNode> OriginGetter(AxisExpression axisExpression)
        {
            var checkContextItemExists = axisExpression.IsContextPossiblyUndefined;
            var checkContextItemIsNode = axisExpression.ContextItemType.Genre != Genre.XNode;
            return context =>
            {
                var origin = context.ContextItem;
                if (checkContextItemExists && origin is null)
                {
                    throw DoesNotExist(axisExpression, context);
                }
                if (checkContextItemIsNode && origin is not IGNode)
                {
                    throw IsNotNode(axisExpression, context);
                }
                return (IGNode)origin!;
            };
        }

        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var axisExpression = (AxisExpression)Expression;
            var test = axisExpression.NodeTest;
            INodePredicate? predicate = test is AnyXNodeType or AnyGNodeType ? null : test;
            var origin = OriginGetter(axisExpression);
            return axisExpression.Axis switch
            {
                AxisInfo.Ancestor => context => origin(context).IterateAncestorAxis(predicate),
                AxisInfo.AncestorOrSelf => context => origin(context).IterateAncestorOrSelfAxis(predicate),
                AxisInfo.Attribute => context => origin(context).IterateAttributeAxis(predicate),
                AxisInfo.Child => context => origin(context).IterateChildAxis(predicate),
                AxisInfo.Descendant => context => origin(context).IterateDescendantAxis(predicate),
                AxisInfo.DescendantOrSelf => context => origin(context).IterateDescendantOrSelfAxis(predicate),
                AxisInfo.Following => context => origin(context).IterateFollowingAxis(predicate),
                AxisInfo.FollowingOrSelf => context => origin(context).IterateFollowingOrSelfAxis(predicate),
                AxisInfo.FollowingSibling => context => origin(context).IterateFollowingSiblingAxis(predicate),
                AxisInfo.FollowingSiblingOrSelf => context => origin(context).IterateFollowingSiblingOrSelfAxis(predicate),
                AxisInfo.Namespace => context => origin(context).IterateNamespaceAxis(predicate),
                AxisInfo.Parent => context => origin(context).IterateParentAxis(predicate),
                AxisInfo.Preceding => context => origin(context).IteratePrecedingAxis(predicate),
                AxisInfo.PrecedingOrSelf => context => origin(context).IteratePrecedingOrSelfAxis(predicate),
                AxisInfo.PrecedingSibling => context => origin(context).IteratePrecedingSiblingAxis(predicate),
                AxisInfo.PrecedingSiblingOrSelf => context => origin(context).IteratePrecedingSiblingOrSelfAxis(predicate),
                AxisInfo.Self => context => origin(context).IterateSelfAxis(predicate),
                _ => throw new ArgumentException("Unknown axis number " + axisExpression.Axis),
            };
        }

        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var axisExpression = (AxisExpression)Expression;
            var test = axisExpression.NodeTest;
            var origin = OriginGetter(axisExpression);
            switch (axisExpression.Axis)
            {
                case AxisInfo.Attribute:
                    if (test is INamedXNodePredicate predicate && predicate.IsFingerprintSufficient)
                    {
                        return context =>
                        {
                            var node = origin(context);
                            if (node is TinyElementImpl tiny)
                            {
                                return tiny.GetAttributeNode(predicate.RequiredFingerprint);
                            }
                            return ((INodeInfo)node).IterateAttributeAxis(predicate).Next();
                        };
                    }
                    return base.ElaborateForItem();
                case AxisInfo.Parent:
                    return context =>
                    {
                        var parent = origin(context).Parent;
                        return parent is not null && (test is null || test.Test(parent)) ? parent : null;
                    };
                case AxisInfo.Self:
                    return context =>
                    {
                        var node = origin(context);
                        return test is null || test.Test(node) ? node : null;
                    };
                default:
                    return base.ElaborateForItem();
            }
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("axis", this);
        output.EmitAttribute("name", AxisInfo.AxisName[_axis]);
        if (_test is null)
        {
            output.EmitAttribute("nodeTest", AlphaCode.FromItemType(AnyGNodeType.Instance));
        }
        else if (_test is IItemType it)
        {
            output.EmitAttribute("nodeTest", AlphaCode.FromItemType(it));
        }
        else
        {
            output.EmitAttribute("nodeTest", _test.Export());
        }
        // The Java's schemaRole attribute is written only for a schema imported under a role, which
        // needs Saxon-EE.
        output.EndElement();
    }
}
