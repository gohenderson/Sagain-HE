// Ported from net/sf/saxon/expr/CardinalityChecker.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Event;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>Checks at run time that a sequence has the required cardinality (number of items).</summary>
/// <remarks>Not ported: <c>process</c> (push evaluation goes through the
/// elaborator).</remarks>
internal sealed class CardinalityChecker : UnaryExpression
{
    private readonly int _requiredCardinality;
    private readonly Func<RoleDiagnostic> _roleSupplier;

    private CardinalityChecker(Expression sequence, int cardinality, Func<RoleDiagnostic> role)
        : base(sequence)
    {
        _requiredCardinality = cardinality;
        _roleSupplier = role;
    }

    /// <summary>
    /// Makes a cardinality check, unless the sequence is a literal of the right cardinality (a
    /// singleton check on an atomizer becomes a <see cref="SingletonAtomizer"/>).
    /// </summary>
    /// <param name="sequence">The sequence to check.</param>
    /// <param name="cardinality">The required cardinality.</param>
    /// <param name="roleSupplier">Describes the sequence's role, for error messages.</param>
    public static Expression MakeCardinalityChecker(Expression sequence, int cardinality, Func<RoleDiagnostic> roleSupplier)
    {
        if (sequence is Literal literal &&
            Value.Cardinality.Subsumes(cardinality, SequenceTool.GetCardinality(literal.GroundedValue)))
        {
            return sequence;
        }
        Expression result;
        if (sequence is Atomizer atomizer && !Value.Cardinality.AllowsMany(cardinality))
        {
            var @base = atomizer.BaseExpression;
            result = new SingletonAtomizer(@base, roleSupplier, Value.Cardinality.AllowsZero(cardinality));
        }
        else
        {
            result = new CardinalityChecker(sequence, cardinality, roleSupplier);
        }
        ExpressionTool.CopyLocationInfo(sequence, result);
        return result;
    }

    /// <inheritdoc/>
    protected override OperandRole OperandRole => OperandRole.SameFocusAction;

    /// <summary>The required cardinality.</summary>
    public int RequiredCardinality => _requiredCardinality;

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        Operand.TypeCheck(visitor, contextInfo);
        var @base = BaseExpression;
        if (_requiredCardinality == StaticProperty.AllowsZeroOrMore ||
            Value.Cardinality.Subsumes(_requiredCardinality, @base.Cardinality))
        {
            return @base;
        }
        return this;
    }

    /// <summary>
    /// Optimizes the operand; the check goes if it's no longer needed, and it's an error now if
    /// the operand can never have the right cardinality.
    /// </summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">What is known about the context item.</param>
    /// <exception cref="XPathException">The operand can never have the right cardinality.</exception>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        Operand.Optimize(visitor, contextInfo);
        var @base = BaseExpression;
        if (_requiredCardinality == StaticProperty.AllowsZeroOrMore ||
            Value.Cardinality.Subsumes(_requiredCardinality, @base.Cardinality))
        {
            return @base;
        }
        if ((@base.Cardinality & _requiredCardinality) == 0)
        {
            var role = _roleSupplier();
            var message = @base.Cardinality == StaticProperty.AllowsZero && !Value.Cardinality.AllowsZero(_requiredCardinality)
                ? "An empty sequence is not allowed as the " + role.Message
                : "The " + role.Message + " must contain " + Value.Cardinality.Describe(_requiredCardinality) + " item(s)";
            throw new XPathException(message)
                .WithErrorCode(role.ErrorCode)
                .WithLocation(Location)
                .AsTypeErrorIf(role.IsTypeError);
        }
        if (@base is ItemChecker checker)
        {
            var other = checker.BaseExpression;
            BaseExpression = other;
            checker.BaseExpression = this;
            checker.ParentExpression = null;
            return checker;
        }
        return this;
    }

    /// <summary>The role of the checked sequence.</summary>
    public RoleDiagnostic RoleLocator => _roleSupplier();

    /// <summary>Supplies the role of the checked sequence.</summary>
    public Func<RoleDiagnostic> RoleSupplier => _roleSupplier;

    /// <inheritdoc/>
    public override int GetImplementationMethod()
    {
        var m = IterateMethod | ProcessMethod | ItemFeedMethod;
        if (!Value.Cardinality.AllowsMany(_requiredCardinality))
        {
            m |= EvaluateMethod;
        }
        return m;
    }

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) =>
        CheckCardinality(BaseExpression.Iterate(context), context);

    /// <summary>Checks the cardinality of a sequence, returning an iterator over it.</summary>
    /// <param name="base">The sequence.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">The sequence has the wrong number of items.</exception>
    public ISequenceIterator CheckCardinality(ISequenceIterator @base, IXPathContext? context)
    {
        if (@base is null)
        {
            throw new ArgumentNullException(nameof(@base));
        }
        if (SequenceTool.SupportsGetLength(@base))
        {
            var count = SequenceTool.GetLength(@base);
            if (count == 0 && !Value.Cardinality.AllowsZero(_requiredCardinality))
            {
                var role = _roleSupplier();
                TypeError("An empty sequence is not allowed as the " + role.Message, role.ErrorCode, context);
            }
            else if (count == 1 && _requiredCardinality == StaticProperty.Empty)
            {
                var role = _roleSupplier();
                TypeError("The only value allowed for the " + role.Message + " is an empty sequence", role.ErrorCode, context);
            }
            else if (count > 1 && !Value.Cardinality.AllowsMany(_requiredCardinality))
            {
                var role = _roleSupplier();
                TypeError("A sequence of more than one item is not allowed as the " +
                          role.Message + DepictSequenceStart(@base, 2), role.ErrorCode, context);
            }
            return @base;
        }
        try
        {
            return new CardinalityCheckingIterator(@base, _requiredCardinality, _roleSupplier, Location);
        }
        catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithContext(context)))
        {
            throw;
        }
    }

    /// <summary>Shows the start of a sequence, for an error message: " (a, b, ...) ".</summary>
    /// <param name="seq">The sequence (it is read).</param>
    /// <param name="max">The most items to show.</param>
    public static string DepictSequenceStart(ISequenceIterator seq, int max)
    {
        if (seq is null)
        {
            throw new ArgumentNullException(nameof(seq));
        }
        var sb = new StringBuilder(64);
        var count = 0;
        sb.Append(" (");
        for (var next = seq.Next(); next is not null; next = seq.Next())
        {
            if (count++ > 0)
            {
                sb.Append(", ");
            }
            if (count > max)
            {
                sb.Append("...) ");
                return sb.ToString();
            }
            sb.Append(Err.Depict(next));
        }
        sb.Append(") ");
        return sb.ToString();
    }

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context)
    {
        var iter = BaseExpression.Iterate(context);
        var first = iter.Next();
        if (first is null)
        {
            if (!Value.Cardinality.AllowsZero(_requiredCardinality))
            {
                var role = _roleSupplier();
                TypeError("An empty sequence is not allowed as the " + role.Message, role.ErrorCode, context);
            }
            return null;
        }
        if (_requiredCardinality == StaticProperty.Empty)
        {
            var role = _roleSupplier();
            TypeError("An empty sequence is required as the " + role.Message, role.ErrorCode, context);
            return null;
        }
        var second = iter.Next();
        if (second is not null)
        {
            var role = _roleSupplier();
            TypeError("A sequence of more than one item is not allowed as the " +
                      role.Message + DepictSequenceStart(new Tree.Iter.TwoItemIterator(first, second), 2),
                      role.ErrorCode, context);
            return null;
        }
        return first;
    }

    /// <inheritdoc/>
    public override IItemType ItemType => BaseExpression.ItemType;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => _requiredCardinality;

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() => BaseExpression.SpecialProperties;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var c2 = new CardinalityChecker(BaseExpression.Copy(rebindings), _requiredCardinality, _roleSupplier);
        ExpressionTool.CopyLocationInfo(this, c2);
        return c2;
    }

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        base.EqualsExpression(other) && _requiredCardinality == ((CardinalityChecker)other)._requiredCardinality;

    /// <inheritdoc/>
    protected override int ComputeHashCode() => base.ComputeHashCode() ^ _requiredCardinality;

    /// <inheritdoc/>
    public override string ToString()
    {
        var operand = BaseExpression;
        return _requiredCardinality switch
        {
            StaticProperty.AllowsOne => "exactly-one(" + operand + ")",
            StaticProperty.AllowsZeroOrOne => "zero-or-one(" + operand + ")",
            StaticProperty.AllowsOneOrMore => "one-or-more(" + operand + ")",
            StaticProperty.Empty => "must-be-empty(" + operand + ")",
            _ => "check(" + operand + ")",
        };
    }

    /// <inheritdoc/>
    public override string ExpressionName => "CheckCardinality";

    /// <inheritdoc/>
    public override string ToShortString() => BaseExpression.ToShortString();

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new CardinalityCheckerElaborator();

    /// <summary>Evaluates a cardinality check.</summary>
    public class CardinalityCheckerElaborator : PullElaborator
    {
        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (CardinalityChecker)Expression;
            var argEval = expr.BaseExpression.MakeElaborator().ElaborateForPull();
            return context => expr.CheckCardinality(argEval(context), context);
        }

        /// <inheritdoc/>
        /// <remarks>
        /// When the argument (inside any item type check) can be pushed, checks the items as
        /// they are written, through a <see cref="TypeCheckingFilter"/>, so nodes the argument
        /// constructs go straight to the output. Otherwise pulls the whole argument, with its
        /// item type check: the Java pulls it without the check (SAXON-BUGS.md, bug 136).
        /// </remarks>
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (CardinalityChecker)Expression;
            var next = expr.BaseExpression;
            IItemType type = AnyItemType.Instance;
            if (next is ItemChecker checker)
            {
                type = checker.RequiredType;
                next = checker.BaseExpression;
            }
            if ((next.GetImplementationMethod() & ProcessMethod) != 0 && type is not DocumentNodeType)
            {
                var pushEval = next.MakeElaborator().ElaborateForPush();
                return (output, context) =>
                {
                    var filter = new TypeCheckingFilter(output);
                    filter.SetRequiredType(type, expr._requiredCardinality, expr._roleSupplier(), expr.Location);
                    DispatchTailCall(pushEval(filter, context));
                    try
                    {
                        filter.FinalCheck();
                    }
                    catch (XPathException e) when (StackGuard.PassOn(e.MaybeWithLocation(expr.Location)))
                    {
                        throw;
                    }
                    return null;
                };
            }
            var argEval = expr.BaseExpression.MakeElaborator().ElaborateForPull();
            return (output, context) =>
            {
                var iter = expr.CheckCardinality(argEval(context), context);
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
        output.StartElement("check", this);
        var occ = Value.Cardinality.GetOccurrenceIndicator(_requiredCardinality);
        if (occ.Length == 0)
        {
            occ = "1";
        }
        output.EmitAttribute("card", occ);
        output.EmitAttribute("diag", _roleSupplier().Save());
        BaseExpression.Export(output);
        output.EndElement();
    }
}
