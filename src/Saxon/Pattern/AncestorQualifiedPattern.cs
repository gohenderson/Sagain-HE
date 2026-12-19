// Ported from net/sf/saxon/pattern/AncestorQualifiedPattern.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Runtime.ExceptionServices;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Pattern;

/// <summary>
/// A pattern <c>P/Q</c> or <c>P//Q</c>: a node matches if it matches <c>Q</c> (the base
/// pattern) and its parent, or an ancestor, matches <c>P</c> (the upper pattern).
/// </summary>
internal sealed class AncestorQualifiedPattern : MatchPattern
{
    private MatchPattern _basePattern;
    private MatchPattern _upperPattern;
    private IItemType? _refinedItemType;
    private bool _testUpperPatternFirst;

    /// <summary>Creates the pattern.</summary>
    /// <param name="base">The pattern the node itself must match.</param>
    /// <param name="upper">The pattern its parent or an ancestor must match.</param>
    /// <param name="axis">The axis to go up by: <see cref="AxisInfo.Parent"/>,
    /// <see cref="AxisInfo.Ancestor"/>, <see cref="AxisInfo.AncestorOrSelf"/> or <see cref="AxisInfo.Self"/>.</param>
    public AncestorQualifiedPattern(MatchPattern @base, MatchPattern upper, int axis)
    {
        _basePattern = @base;
        _upperPattern = upper;
        UpwardsAxis = axis;
        AdoptChildExpression(@base);
        AdoptChildExpression(upper);
    }

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => OperandList(
        new Operand(this, _upperPattern, OperandRole.SameFocusAction),
        new Operand(this, _basePattern, OperandRole.SameFocusAction));

    /// <inheritdoc/>
    public override void BindCurrent(ILocalBinding binding)
    {
        _basePattern.BindCurrent(binding);
        _upperPattern.BindCurrent(binding);
    }

    /// <summary>The pattern the node itself must match.</summary>
    public MatchPattern BasePattern => _basePattern;

    /// <summary>The pattern its parent or an ancestor must match.</summary>
    public MatchPattern UpperPattern => _upperPattern;

    /// <summary>The axis to go up by.</summary>
    public int UpwardsAxis { get; }

    /// <inheritdoc/>
    public override bool IsMotionless => _basePattern.IsMotionless && _upperPattern.IsMotionless;

    /// <inheritdoc/>
    public override bool MatchesCurrentGroup => _upperPattern.MatchesCurrentGroup;

    /// <inheritdoc/>
    public override MatchPattern SimplifyPattern()
    {
        _upperPattern = _upperPattern.SimplifyPattern();
        _basePattern = _basePattern.SimplifyPattern();
        return this;
    }

    /// <inheritdoc/>
    public override MatchPattern TypeCheckPattern(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        _basePattern = _basePattern.TypeCheckPattern(visitor, contextInfo);
        _upperPattern = _upperPattern.TypeCheckPattern(visitor, contextInfo);
        if (UpwardsAxis == AxisInfo.Parent)
        {
            var type = _basePattern.ItemType;
            if (type is INodeTest test)
            {
                var step = type.PrimitiveType == SaxonType.Attribute
                    ? new AxisExpression(AxisInfo.Attribute, test)
                    : new AxisExpression(AxisInfo.Child, test);
                ExpressionTool.CopyLocationInfo(this, step);
                var exp = step.TypeCheck(visitor, visitor.Configuration.MakeContextItemStaticInfo(_upperPattern.ItemType));
                _refinedItemType = exp.ItemType;
            }
        }
        _testUpperPatternFirst = _upperPattern.Cost < _basePattern.Cost;
        return this;
    }

    /// <inheritdoc/>
    public override int Dependencies => _basePattern.Dependencies | _upperPattern.Dependencies;

    /// <inheritdoc/>
    public override int AllocateSlots(SlotManager slotManager, int nextFree)
    {
        nextFree = _upperPattern.AllocateSlots(slotManager, nextFree);
        return _basePattern.AllocateSlots(slotManager, nextFree);
    }

    /// <inheritdoc/>
    public override bool Matches(IItem item, IXPathContext context) =>
        item is INodeInfo node && MatchesBeneathAnchor(node, null, context);

    /// <inheritdoc/>
    public override bool MatchesBeneathAnchor(INodeInfo node, INodeInfo? anchor, IXPathContext context)
    {
        XPathException? error = null;
        if (_testUpperPatternFirst)
        {
            bool ok;
            try
            {
                ok = MatchesUpperPattern(node, anchor, context);
            }
            catch (XPathException e) when (e is not XPathException.StackOverflow)
            {
                // The error is thrown again after the catch block, not in it (StackGuard)
                error = e;
                ok = false;
            }
            if (error is not null)
            {
                if (_basePattern.Matches(node, context))
                {
                    ExceptionDispatchInfo.Capture(error).Throw();
                }
                return false;
            }
            return ok && _basePattern.Matches(node, context);
        }
        else
        {
            bool ok;
            try
            {
                ok = _basePattern.MatchesBeneathAnchor(node, anchor, context);
            }
            catch (XPathException e) when (e is not XPathException.StackOverflow)
            {
                // The error is thrown again after the catch block, not in it (StackGuard)
                error = e;
                ok = false;
            }
            if (error is not null)
            {
                _testUpperPatternFirst = true;
                if (_upperPattern.Matches(node, context))
                {
                    ExceptionDispatchInfo.Capture(error).Throw();
                }
                return false;
            }
            return ok && MatchesUpperPattern(node, anchor, context);
        }
    }

    private bool MatchesUpperPattern(INodeInfo node, INodeInfo? anchor, IXPathContext context)
    {
        switch (UpwardsAxis)
        {
            case AxisInfo.Self:
                return _upperPattern.MatchesBeneathAnchor(node, anchor, context);
            case AxisInfo.Parent:
                var par = (INodeInfo?)node.Parent;
                return par is not null && _upperPattern.MatchesBeneathAnchor(par, anchor, context);
            case AxisInfo.Ancestor:
                return HasMatchingAncestor(anchor, (INodeInfo?)node.Parent, context);
            case AxisInfo.AncestorOrSelf:
                return HasMatchingAncestor(anchor, node, context);
            default:
                throw new XPathException("Unsupported axis " + AxisInfo.AxisName[UpwardsAxis] + " in pattern");
        }
    }

    private bool HasMatchingAncestor(INodeInfo? anchor, INodeInfo? anc, IXPathContext context)
    {
        while (anc is not null)
        {
            if (_upperPattern.MatchesBeneathAnchor(anc, anchor, context))
            {
                return true;
            }
            if (anc.Equals(anchor))
            {
                return false;
            }
            anc = (INodeInfo?)anc.Parent;
        }
        return false;
    }

    /// <inheritdoc/>
    public override UType UType => _basePattern.UType;

    /// <inheritdoc/>
    public override int GetFingerprint(int nodeKind) => _basePattern.GetFingerprint(nodeKind);

    /// <inheritdoc/>
    public override IItemType ItemType => _refinedItemType ?? _basePattern.ItemType;

    /// <inheritdoc/>
    public override MatchPattern ConvertToTypedPattern(string val)
    {
        if (_upperPattern.UType.Equals(UType.Document))
        {
            var b2 = _basePattern.ConvertToTypedPattern(val);
            return ReferenceEquals(b2, _basePattern) ? this : new AncestorQualifiedPattern(b2, _upperPattern, UpwardsAxis);
        }
        var u2 = _upperPattern.ConvertToTypedPattern(val);
        return ReferenceEquals(u2, _upperPattern) ? this : new AncestorQualifiedPattern(_basePattern, u2, UpwardsAxis);
    }

    /// <inheritdoc/>
    public override string Reconstruct() =>
        _upperPattern + (UpwardsAxis == AxisInfo.Parent ? "/" : "//") + _basePattern;

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        other is AncestorQualifiedPattern aqp && _basePattern.IsEqual(aqp._basePattern) &&
        _upperPattern.IsEqual(aqp._upperPattern) && UpwardsAxis == aqp.UpwardsAxis;

    /// <inheritdoc/>
    protected override int ComputeHashCode() =>
        88267 ^ _basePattern.GetHashCode() ^ _upperPattern.GetHashCode() ^ (UpwardsAxis << 22);

    /// <inheritdoc/>
    public override MatchPattern CopyPattern(RebindingMap rebindings)
    {
        var n = new AncestorQualifiedPattern(_basePattern.CopyPattern(rebindings), _upperPattern.CopyPattern(rebindings), UpwardsAxis);
        ExpressionTool.CopyLocationInfo(this, n);
        n.OriginalText = OriginalText;
        n._testUpperPatternFirst = _testUpperPatternFirst;
        return n;
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("p.withUpper");
        output.EmitAttribute("axis", AxisInfo.AxisName[UpwardsAxis]);
        output.EmitAttribute("upFirst", _testUpperPatternFirst ? "true" : "false");
        _basePattern.Export(output);
        _upperPattern.Export(output);
        output.EndElement();
    }
}
