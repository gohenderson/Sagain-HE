// Ported from net/sf/saxon/functions/CurrentGroupCall.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Functions;

/// <summary>A call on <c>current-group()</c>, tied to the <c>xsl:for-each-group</c> it's in.</summary>
internal class CurrentGroupCall : Expression, ICallable
{
    private IItemType _itemType = AnyItemType.Instance;
    private ForEachGroup? _controllingInstruction; // may be unknown, when the current group has dynamic scope

    /// <inheritdoc/>
    public override Expression? ScopingExpression => ControllingInstruction;

    /// <summary>Ties the call to its <c>xsl:for-each-group</c>.</summary>
    /// <param name="instruction">The instruction.</param>
    /// <param name="itemType">The type of the items it groups.</param>
    /// <param name="isHigherOrder">Whether the call is in a higher-order operand (evaluated repeatedly).</param>
    public void SetControllingInstruction(ForEachGroup instruction, IItemType itemType, bool isHigherOrder)
    {
        ResetLocalStaticProperties();
        _controllingInstruction = instruction;
        IsInHigherOrderOperand = isHigherOrder;
        _itemType = itemType;
    }

    /// <inheritdoc/>
    public override void ResetLocalStaticProperties()
    {
        base.ResetLocalStaticProperties();
        _controllingInstruction = null;
        _itemType = AnyItemType.Instance;
    }

    /// <summary>The <c>xsl:for-each-group</c> the call is in, or null.</summary>
    public ForEachGroup? ControllingInstruction => _controllingInstruction ??= FindControllingInstruction(this);

    /// <summary>The innermost <c>xsl:for-each-group</c> whose action or sort keys contain an expression, or null.</summary>
    /// <param name="exp">The expression.</param>
    public static ForEachGroup? FindControllingInstruction(Expression exp)
    {
        var child = exp ?? throw new ArgumentNullException(nameof(exp));
        var parent = exp.ParentExpression;
        while (parent is not null)
        {
            if (parent is ForEachGroup feg &&
                (ReferenceEquals(child, feg.ActionExpression) || ReferenceEquals(child, feg.SortKeyDefinitions)))
            {
                return feg;
            }
            child = parent;
            parent = parent.ParentExpression;
        }
        return null;
    }

    /// <summary>Whether the call is in a higher-order operand of its instruction.</summary>
    public bool IsInHigherOrderOperand { get; private set; }

    /// <inheritdoc/>
    public override IItemType ItemType
    {
        get
        {
            if (_itemType == AnyItemType.Instance && _controllingInstruction is not null)
            {
                _itemType = _controllingInstruction.SelectExpression.ItemType;
            }
            return _itemType;
        }
    }

    /// <inheritdoc/>
    public override int IntrinsicDependencies => StaticProperty.DependsOnCurrentGroup;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.AllowsZeroOrMore;

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod;

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() =>
        ControllingInstruction is null ? 0 : _controllingInstruction!.SelectExpression.SpecialProperties;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings) => new CurrentGroupCall
    {
        IsInHigherOrderOperand = IsInHigherOrderOperand,
        _itemType = _itemType,
        _controllingInstruction = _controllingInstruction,
    };

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => MakeElaborator().ElaborateForPull()(context);

    /// <inheritdoc/>
    public ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        var gi = (context ?? throw new ArgumentNullException(nameof(context))).CurrentGroupIterator
                 ?? throw new XPathException("There is no current group", "XTDE1061").WithLocation(Location);
        return gi.CurrentGroup();
    }

    /// <inheritdoc/>
    public override string ToString() => "current-group()";

    /// <inheritdoc/>
    public override string ToShortString() => ToString();

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new CurrentGroupCallElaborator();

    private sealed class CurrentGroupCallElaborator : PullElaborator
    {
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (CurrentGroupCall)Expression;
            return context =>
            {
                var gi = context.CurrentGroupIterator
                         ?? throw new XPathException("There is no current group", "XTDE1061").WithLocation(expr.Location);
                return gi.CurrentGroup().Iterate();
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("currentGroup");
        output.EndElement();
    }
}
