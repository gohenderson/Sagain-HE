// Ported from net/sf/saxon/expr/ItemChecker.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Expr.Elab;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>Checks at run time that each item of a sequence is of a required item type.</summary>
/// <remarks>Not ported: <c>process</c> (push evaluation goes through the
/// elaborator).</remarks>
internal sealed class ItemChecker : UnaryExpression
{
    private readonly IItemType _requiredItemType;
    private readonly Func<RoleDiagnostic> _roleSupplier;

    /// <summary>Creates the check.</summary>
    /// <param name="sequence">The sequence to check.</param>
    /// <param name="itemType">The required item type.</param>
    /// <param name="roleSupplier">Describes the sequence's role, for error messages.</param>
    public ItemChecker(Expression sequence, IItemType itemType, Func<RoleDiagnostic> roleSupplier)
        : base(sequence)
    {
        _requiredItemType = itemType ?? throw new ArgumentNullException(nameof(itemType));
        _roleSupplier = roleSupplier ?? throw new ArgumentNullException(nameof(roleSupplier));
    }

    /// <summary>The required item type.</summary>
    public IItemType RequiredType => _requiredItemType;

    /// <inheritdoc/>
    protected override OperandRole OperandRole => OperandRole.SameFocusAction;

    /// <summary>The role of the checked sequence.</summary>
    public RoleDiagnostic RoleLocator => _roleSupplier();

    /// <inheritdoc/>
    public override Expression Simplify()
    {
        var operand = BaseExpression.Simplify();
        if (_requiredItemType is AnyItemType)
        {
            return operand;
        }
        BaseExpression = operand;
        return this;
    }

    /// <summary>
    /// Type-checks the operand; the check goes if the operand's type is already right, and it's a
    /// type error if it can never be.
    /// </summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">What is known about the context item.</param>
    /// <exception cref="XPathException">The operand can never be of the required type.</exception>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        Operand.TypeCheck(visitor, contextInfo);
        var operand = BaseExpression;
        if (operand is Block block)
        {
            // Do the item-checking on each operand of the block separately (it might not be needed on all of them).
            var checkedOperands = new List<Expression>();
            foreach (var o in block.Operands())
            {
                checkedOperands.Add(new ItemChecker(o.ChildExpression, _requiredItemType, _roleSupplier));
            }
            var newBlock = new Block(checkedOperands.ToArray());
            ExpressionTool.CopyLocationInfo(this, newBlock);
            return newBlock.TypeCheck(visitor, contextInfo);
        }

        var th = Configuration.TypeHierarchy;
        var card = operand.Cardinality;
        if (card == StaticProperty.Empty)
        {
            // The item type doesn't matter for an empty sequence.
            return operand;
        }
        var supplied = operand.ItemType;
        var relation = th.Relationship(_requiredItemType, supplied);
        if (relation is Affinity.SameType or Affinity.Subsumes)
        {
            return operand;
        }
        if (relation == Affinity.Disjoint)
        {
            if (Value.Cardinality.AllowsZero(card))
            {
                if (operand is not Literal)
                {
                    var role = _roleSupplier();
                    var message = role.ComposeErrorMessage(_requiredItemType, operand, th);
                    visitor.StaticContext.IssueWarning(
                        "The only value that can pass type-checking is an empty sequence. " + message, "SXWN9026", Location);
                }
            }
            else
            {
                var version = RetainedStaticContext.PackageData.HostLanguageVersion;
                var role = _roleSupplier();
                var message = role.ComposeErrorMessage(_requiredItemType, operand, th);
                throw new XPathException(message)
                    .WithErrorCode(role.ErrorCode)
                    .WithLocation(Location)
                    .AsTypeErrorIf(version >= 40 || role.IsTypeError);
            }
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        Operand.Optimize(visitor, contextInfo);
        var th = visitor.Configuration.TypeHierarchy;
        var rel = th.Relationship(_requiredItemType, BaseExpression.ItemType);
        return rel is Affinity.SameType or Affinity.Subsumes ? BaseExpression : this;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod()
    {
        var m = IterateMethod | ProcessMethod | ItemFeedMethod;
        if (!Value.Cardinality.AllowsMany(Cardinality))
        {
            m |= EvaluateMethod;
        }
        return m;
    }

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => MakeElaborator().ElaborateForPull()(context);

    private ItemCheckingIterator CheckSequence(ISequenceIterator @base, IXPathContext context)
    {
        var baseExpr = BaseExpression;
        var th = context.Configuration.TypeHierarchy;
        return new ItemCheckingIterator(@base, item =>
        {
            if (!_requiredItemType.Matches(item))
            {
                var version = baseExpr.RetainedStaticContext.PackageData.HostLanguageVersion;
                var role = _roleSupplier();
                var message = role.ComposeErrorMessage(_requiredItemType, item, th);
                var errorCode = role.ErrorCode;
                throw new XPathException(message, errorCode)
                    .WithFailingExpression(baseExpr)
                    .WithLocation(baseExpr.Location)
                    .AsTypeErrorIf(version >= 40 || errorCode != "XPDY0050");
            }
        });
    }

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => MakeElaborator().ElaborateForItem()(context);

    /// <summary>Checks one item (null passes).</summary>
    /// <param name="item">The item, or null.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">The item isn't of the required type.</exception>
    public IItem? CheckItem(IItem? item, IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var th = context.Configuration.TypeHierarchy;
        if (item is null)
        {
            return null;
        }
        if (_requiredItemType.Matches(item))
        {
            return item;
        }
        var role = _roleSupplier();
        var message = role.ComposeErrorMessage(_requiredItemType, item, th);
        var errorCode = role.ErrorCode;
        if (errorCode == "XPDY0050")
        {
            DynamicError(message, errorCode, context);
        }
        else
        {
            TypeError(message, errorCode, context);
        }
        return null;
    }

    /// <inheritdoc/>
    public override Pattern.MatchPattern ToPattern(Configuration config, bool firstInPath) =>
        ReferenceEquals(_requiredItemType, Type.GNode.AnyGNodeType.Instance) || ReferenceEquals(_requiredItemType, Type.GNode.AnyXNodeType.Instance)
            ? BaseExpression.ToPattern(config, firstInPath)
            : base.ToPattern(config, firstInPath);

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new ItemChecker(BaseExpression.Copy(rebindings), _requiredItemType, _roleSupplier);
        ExpressionTool.CopyLocationInfo(this, exp);
        return exp;
    }

    /// <inheritdoc/>
    public override IItemType ItemType
    {
        get
        {
            var operandType = BaseExpression.ItemType;
            var th = Configuration.TypeHierarchy;
            var relationship = th.Relationship(_requiredItemType, operandType);
            return relationship == Affinity.Subsumes ? operandType : _requiredItemType;
        }
    }

    /// <inheritdoc/>
    public override UType GetStaticUType(UType contextItemType) => UType.FromTypeCode(_requiredItemType.PrimitiveType);

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        base.EqualsExpression(other) && ReferenceEquals(_requiredItemType, ((ItemChecker)other)._requiredItemType);

    /// <inheritdoc/>
    protected override int ComputeHashCode() => base.ComputeHashCode() ^ _requiredItemType.GetHashCode();

    /// <inheritdoc/>
    public override string ExpressionName => "treatAs";

    /// <inheritdoc/>
    public override string ToString() => "(" + BaseExpression + ") treat as " + _requiredItemType;

    /// <inheritdoc/>
    public override string ToShortString() => BaseExpression.ToShortString();

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new ItemCheckerElaborator();

    /// <summary>Evaluates an item check.</summary>
    public class ItemCheckerElaborator : PullElaborator
    {
        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var exp = (ItemChecker)Expression;
            var argEval = exp.BaseExpression.MakeElaborator().ElaborateForPull();
            return context => exp.CheckSequence(argEval(context), context);
        }

        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (ItemChecker)Expression;
            var argEval = expr.BaseExpression.MakeElaborator().ElaborateForItem();
            return context => expr.CheckItem(argEval(context), context);
        }

        /// <inheritdoc/>
        /// <remarks>
        /// When the argument (inside any cardinality check) can be pushed, checks the items as
        /// they are written, through a <see cref="TypeCheckingFilter"/>, so nodes the argument
        /// constructs go straight to the output. Otherwise pulls the whole argument, with its
        /// cardinality check: the Java pulls it without the check (SAXON-BUGS.md, bug 136).
        /// </remarks>
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (ItemChecker)Expression;
            var arg = expr.BaseExpression;
            var card = StaticProperty.AllowsZeroOrMore;
            if (arg is CardinalityChecker checker)
            {
                card = checker.RequiredCardinality;
                arg = checker.BaseExpression;
            }
            if ((arg.GetImplementationMethod() & ProcessMethod) != 0 && expr._requiredItemType is not DocumentNodeType)
            {
                var argPush = arg.MakeElaborator().ElaborateForPush();
                return (output, context) =>
                {
                    var filter = new TypeCheckingFilter(output);
                    filter.SetRequiredType(expr._requiredItemType, card, expr._roleSupplier(), expr.Location);
                    DispatchTailCall(argPush(filter, context));
                    filter.FinalCheck();
                    return null;
                };
            }
            var argEval = expr.BaseExpression.MakeElaborator().ElaborateForPull();
            return (output, context) =>
            {
                var iter = expr.CheckSequence(argEval(context), context);
                for (var item = iter.Next(); item is not null; item = iter.Next())
                {
                    output.Append(item);
                }
                return null;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("treat", this);
        output.EmitAttribute("as", AlphaCode.FromItemType(_requiredItemType));
        output.EmitAttribute("diag", _roleSupplier().Save());
        BaseExpression.Export(output);
        output.EndElement();
    }
}
