// Ported from net/sf/saxon/expr/SingletonAtomizer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>Atomizes a sequence that must give at most one atomic value (or exactly one, if empty isn't allowed).</summary>
internal sealed class SingletonAtomizer : UnaryExpression
{
    private readonly bool _allowEmpty;
    private readonly Func<RoleDiagnostic> _roleSupplier;

    /// <summary>Creates the atomizer.</summary>
    /// <param name="sequence">The sequence.</param>
    /// <param name="role">Describes the sequence's role, for error messages.</param>
    /// <param name="allowEmpty">Whether an empty result is allowed.</param>
    public SingletonAtomizer(Expression sequence, Func<RoleDiagnostic> role, bool allowEmpty)
        : base(sequence)
    {
        _allowEmpty = allowEmpty;
        _roleSupplier = role ?? throw new ArgumentNullException(nameof(role));
    }

    /// <inheritdoc/>
    protected override OperandRole OperandRole => OperandRole.SingleAtomic;

    /// <summary>Whether an empty result is allowed.</summary>
    public bool IsAllowEmpty => _allowEmpty;

    /// <inheritdoc/>
    public override Expression Simplify()
    {
        var operand = BaseExpression.Simplify();
        if (operand is Literal { GroundedValue: AtomicValue })
        {
            return operand;
        }
        BaseExpression = operand;
        return this;
    }

    /// <summary>Type-checks the operand; the atomizer goes if the operand is already atomic.</summary>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextInfo">What is known about the context item.</param>
    /// <exception cref="XPathException">The operand is empty when that isn't allowed, or can't be atomized.</exception>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        Operand.TypeCheck(visitor, contextInfo);
        var operand = BaseExpression;
        ExpressionTool.ResetStaticProperties(this);
        if (Literal.IsEmptySequence(operand))
        {
            if (!_allowEmpty)
            {
                var role = _roleSupplier();
                TypeError("An empty sequence is not allowed as the " + role.Message, role.ErrorCode, null);
            }
            return operand;
        }
        var operandType = operand.ItemType;
        if (operandType.IsPlainType)
        {
            return operand;
        }
        if (!operandType.IsAtomizable)
        {
            XPathException err;
            if (operandType is MapType)
            {
                err = new XPathException("Cannot atomize a map (" + ToShortString() + ")", "FOTY0013");
            }
            else if (operandType is IFunctionItemType)
            {
                err = new XPathException("Cannot atomize a function item", "FOTY0013");
            }
            else if (operandType is XNodeType && visitor.StaticContext.PackageData.IsSchemaAware)
            {
                err = new XPathException("Cannot atomize an element that is defined in the schema to have element-only content",
                    "FOTY0012");
            }
            else
            {
                err = new XPathException("Type " + operandType + " is not atomizable", "XPTY0004");
            }
            throw err.AsTypeError()
                .WithLocation(Location)
                .WithFailingExpression(ParentExpression);
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        var exp = base.Optimize(visitor, contextInfo);
        if (ReferenceEquals(exp, this))
        {
            BaseExpression = BaseExpression.Unordered(true, false);
            if (BaseExpression.ItemType.IsPlainType && !Value.Cardinality.AllowsMany(BaseExpression.Cardinality))
            {
                return BaseExpression;
            }
            return this;
        }
        return exp;
    }

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() => base.ComputeSpecialProperties() | StaticProperty.NoNodesNewlyCreated;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        Expression e2 = new SingletonAtomizer(BaseExpression.Copy(rebindings), _roleSupplier, _allowEmpty);
        ExpressionTool.CopyLocationInfo(this, e2);
        return e2;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => EvaluateMethod;

    /// <summary>The role of the atomized sequence.</summary>
    public RoleDiagnostic Role => _roleSupplier();

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => MakeElaborator().ElaborateForItem()(context);

    /// <inheritdoc/>
    public override IItemType ItemType
    {
        get
        {
            var isSchemaAware = PackageData.IsSchemaAware;
            var @in = BaseExpression.ItemType;
            if (@in.IsPlainType)
            {
                return @in;
            }
            if (@in is INodeTest)
            {
                var kinds = @in.UType;
                if (!isSchemaAware)
                {
                    // Some node kinds always have a typed value that is a string.
                    if (Atomizer.StringKinds.Subsumes(kinds))
                    {
                        return BuiltInAtomicType.String;
                    }
                    // Some node kinds are always untyped atomic; some are untyped atomic if the node is untyped.
                    if (Atomizer.UntypedIfUntypedKinds.Subsumes(kinds))
                    {
                        return BuiltInAtomicType.UntypedAtomic;
                    }
                }
                else if (Atomizer.UntypedKinds.Subsumes(kinds))
                {
                    return BuiltInAtomicType.UntypedAtomic;
                }
                return @in.AtomizedItemType;
            }
            if (@in is DotNetExternalObjectType)
            {
                return @in.AtomizedItemType;
            }
            return BuiltInAtomicType.AnyAtomic;
        }
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality() =>
        _allowEmpty ? StaticProperty.AllowsZeroOrOne : StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override string ExpressionName => "atomizeSingleton";

    /// <inheritdoc/>
    public override string ToShortString() => BaseExpression.ToShortString();

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new SingletonAtomizerElaborator();

    private sealed class SingletonAtomizerElaborator : ItemElaborator
    {
        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (SingletonAtomizer)Expression;
            var baseEval = expr.BaseExpression.MakeElaborator().ElaborateForPull();
            return context =>
            {
                var found = 0;
                AtomicValue? result = null;
                var iter = baseEval(context);
                for (var item = iter.Next(); item is not null; item = iter.Next())
                {
                    IAtomicSequence seq;
                    try
                    {
                        seq = item.Atomize();
                    }
                    catch (XPathException e)
                    {
                        var role = expr._roleSupplier();
                        var message = e.Message + ". Failed while atomizing the " + role.Message;
                        throw new XPathException(message)
                            .WithErrorCode(e.ErrorCodeQName)
                            .WithLocation(e.Location)
                            .WithXPathContext(context);
                    }
                    found += seq.Length;
                    if (found > 1)
                    {
                        var role = expr._roleSupplier();
                        expr.TypeError("A sequence of more than one item is not allowed as the " + role.Message +
                                       CardinalityChecker.DepictSequenceStart(baseEval(context), 3),
                                       role.ErrorCode, context);
                    }
                    if (found == 1)
                    {
                        result = (AtomicValue?)seq.Head();
                    }
                }
                if (found == 0 && !expr._allowEmpty)
                {
                    var role = expr._roleSupplier();
                    expr.TypeError("An empty sequence is not allowed as the " + role.Message, role.ErrorCode, null);
                }
                return result;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("atomSing", this);
        if (_allowEmpty)
        {
            output.EmitAttribute("card", "?");
        }
        output.EmitAttribute("diag", Role.Save());
        BaseExpression.Export(output);
        output.EndElement();
    }
}
