// Ported from net/sf/saxon/type/coercion/SequenceCoercer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Type.Coercion;

/// <summary>
/// Applies the coercion rules to a sequence at run time, converting it to a required type.
/// </summary>
/// <remarks>
/// Not ported: streaming.
/// </remarks>
internal class SequenceCoercer : UnaryExpression
{
    private readonly SequenceType _requiredType;
    private readonly Func<RoleDiagnostic> _roleSupplier;
    private readonly bool _allow40;

    /// <summary>Creates the coercer (use <see cref="MakeSequenceCoercer"/>).</summary>
    /// <param name="sequence">The supplied expression.</param>
    /// <param name="requiredType">The required type.</param>
    /// <param name="role">Describes the expression's role, for error messages.</param>
    /// <param name="allow40">Whether XPath 4.0 coercion rules apply.</param>
    protected SequenceCoercer(Expression sequence, SequenceType requiredType, Func<RoleDiagnostic> role, bool allow40)
        : base(sequence)
    {
        _requiredType = requiredType ?? throw new ArgumentNullException(nameof(requiredType));
        _roleSupplier = role ?? throw new ArgumentNullException(nameof(role));
        _allow40 = allow40;
        if (requiredType.PrimaryType.UType.Overlaps(UType.XNode))
        {
            Operand.OperandRole = Operand.OperandRole.WithUsage(OperandUsage.Transmission);
        }
        ExpressionTool.CopyLocationInfo(sequence, this);
    }

    /// <summary>
    /// Makes an expression that coerces a sequence to a required type. For node types no real
    /// coercion happens, so the result is an <see cref="ItemChecker"/> or
    /// <see cref="CardinalityChecker"/>.
    /// </summary>
    /// <param name="sequence">The supplied expression.</param>
    /// <param name="requiredType">The required type.</param>
    /// <param name="role">Describes the expression's role, for error messages.</param>
    /// <param name="allow40">Whether XPath 4.0 coercion rules apply.</param>
    public static Expression MakeSequenceCoercer(Expression sequence, SequenceType requiredType,
                                                 Func<RoleDiagnostic> role, bool allow40)
    {
        if (sequence is null)
        {
            throw new ArgumentNullException(nameof(sequence));
        }
        if (requiredType is null)
        {
            throw new ArgumentNullException(nameof(requiredType));
        }
        var requiredItemType = requiredType.PrimaryType;
        var supplied = sequence.ItemType.Genre;
        if (requiredItemType.IsAtomicType && supplied == Genre.XNode)
        {
            sequence = new Atomizer(sequence, role);
        }
        if (requiredItemType is XNodeType)
        {
            var result = sequence;
            if (requiredType.Cardinality != StaticProperty.AllowsZeroOrMore)
            {
                result = CardinalityChecker.MakeCardinalityChecker(result, requiredType.Cardinality, role);
            }
            if (!(sequence.ItemType is XNodeType && ReferenceEquals(requiredItemType, AnyXNodeType.Instance)))
            {
                result = new ItemChecker(result, requiredItemType, role);
            }
            return result;
        }
        if (requiredItemType is GNodeType)
        {
            var result = sequence;
            if (requiredType.Cardinality != StaticProperty.AllowsZeroOrMore)
            {
                result = CardinalityChecker.MakeCardinalityChecker(result, requiredType.Cardinality, role);
            }
            return new ItemChecker(result, requiredItemType, role);
        }
        return new SequenceCoercer(sequence, requiredType, role, allow40);
    }

    /// <inheritdoc/>
    protected override OperandRole OperandRole => OperandRole.AtomicSequence;

    /// <summary>The required type.</summary>
    public SequenceType RequiredType => _requiredType;

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties()
    {
        var p = base.ComputeSpecialProperties();
        return _requiredType.PrimaryType.IsAtomicType ? p | StaticProperty.NoNodesNewlyCreated : p;
    }

    /// <inheritdoc/>
    public override Expression Simplify()
    {
        BaseExpression = BaseExpression.Simplify();
        if (BaseExpression is Literal)
        {
            var val = SequenceTool.ToGroundedValue(Iterate(new EarlyEvaluationContext(Configuration)));
            return Literal.MakeLiteral(val, this);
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
        Operand.TypeCheck(visitor, contextInfo);
        // We may now know that no coercion is needed.
        // The exception is with functions, where function coercion is always done, to ensure that
        // the parameters of a function call are checked against the required types even if the
        // actual function accepts a supertype.
        var reqItemType = _requiredType.PrimaryType;
        if (reqItemType is SpecificFunctionType)
        {
            return this; // Function coercion is mandatory
        }
        var reqCardinality = _requiredType.Cardinality;
        var th = visitor.Configuration.TypeHierarchy;
        var supplied = Operand.ChildExpression;
        if (Value.Cardinality.Subsumes(reqCardinality, supplied.Cardinality) && th.IsSubType(supplied.ItemType, reqItemType))
        {
            return supplied;
        }
        return this;
    }

    /// <inheritdoc/>
    public override Pattern.MatchPattern ToPattern(Configuration config, bool firstInPath) =>
        _requiredType.Equals(SequenceType.GNodeSequence) || _requiredType.Equals(SequenceType.NodeSequence)
            ? BaseExpression.ToPattern(config, firstInPath)
            : base.ToPattern(config, firstInPath);

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var fsc2 = new SequenceCoercer(BaseExpression.Copy(rebindings), _requiredType, _roleSupplier, _allow40);
        ExpressionTool.CopyLocationInfo(this, fsc2);
        return fsc2;
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod;

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => MakeElaborator().ElaborateForPull()(context);

    /// <inheritdoc/>
    public override IItem? EvaluateItem(IXPathContext context) => MakeElaborator().ElaborateForItem()(context);

    /// <inheritdoc/>
    public override IItemType ItemType => _requiredType.PrimaryType;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => _requiredType.Cardinality;

    /// <summary>Describes the expression's role, for error messages.</summary>
    public RoleDiagnostic RoleDiagnostic => _roleSupplier();

    /// <summary>The supplier of the role description.</summary>
    public Func<RoleDiagnostic> RoleSupplier => _roleSupplier;

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) =>
        base.EqualsExpression(other) && _requiredType.Equals(((SequenceCoercer)other)._requiredType);

    /// <inheritdoc/>
    protected override int ComputeHashCode() => base.ComputeHashCode() ^ _requiredType.GetHashCode();

    /// <inheritdoc/>
    public override string ExpressionName => "coercer{" + _requiredType + "}";

    /// <inheritdoc/>
    public override void Export(Trace.ExpressionPresenter output)
    {
        _ = output ?? throw new ArgumentNullException(nameof(output));
        output.StartElement("coercer", this);
        output.EmitAttribute("type", _requiredType.ToAlphaCode());
        output.EmitAttribute("diag", _roleSupplier().Save());
        if (_allow40)
        {
            output.EmitAttribute("flags", "4");
        }
        BaseExpression.Export(output);
        output.EndElement();
    }

    /// <summary>The plan for coercing values to the required type.</summary>
    public CoercionPlan CoercionPlan =>
        _requiredType.PrimaryType.GetCoercionPlan(PackageData.HostLanguageVersion) ?? IdentityCoercionPlan.Instance;

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new SequenceCoercerElaborator();

    private sealed class SequenceCoercerElaborator : PullElaborator
    {
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (SequenceCoercer)Expression;
            var requiredType = expr._requiredType;
            var suppliedType = SequenceType.MakeSequenceType(expr.ItemType, expr.Cardinality);
            var plan = expr.CoercionPlan;
            var baseEval = expr.BaseExpression.MakeElaborator().ElaborateForPull();
            var request = new CoercionRequest(suppliedType, expr.Configuration, expr._roleSupplier, expr.Location);
            return context => plan.CoerceSequence(baseEval(context), requiredType, request);
        }
    }
}
