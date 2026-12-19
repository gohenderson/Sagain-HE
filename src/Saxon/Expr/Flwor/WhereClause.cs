// Ported from net/sf/saxon/expr/flwor/WhereClause.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Trace;

namespace Sagain.Expr.Flwor;

/// <summary>A <c>where</c> clause of a FLWOR expression.</summary>
internal class WhereClause : Clause
{
    private readonly Operand _predicateOp;
    private BooleanEvaluator? _predicateEvaluator;

    /// <summary>Creates the clause.</summary>
    /// <param name="flwor">The FLWOR expression.</param>
    /// <param name="predicate">The condition.</param>
    public WhereClause(FlworExpression flwor, Expression predicate) =>
        _predicateOp = new Operand(flwor, predicate, OperandRole.Inspect);

    /// <inheritdoc/>
    public override bool IsRepeated
    {
        get => base.IsRepeated;
        set
        {
            base.IsRepeated = value;
            if (value)
            {
                _predicateOp.OperandRole = OperandRole.RepeatInspect;
            }
        }
    }

    /// <inheritdoc/>
    public override ClauseName ClauseKey => ClauseName.Where;

    /// <summary>The condition.</summary>
    public Expression Predicate
    {
        get => _predicateOp.ChildExpression;
        set => _predicateOp.ChildExpression = value;
    }

    /// <inheritdoc/>
    public override Clause Copy(FlworExpression flwor, RebindingMap rebindings) =>
        new WhereClause(flwor, Predicate.Copy(rebindings)) { Location = Location, PackageData = PackageData };

    /// <inheritdoc/>
    public override TuplePull GetPullStream(TuplePull source, IXPathContext context)
    {
        _predicateEvaluator ??= Predicate.MakeElaborator().ElaborateForBoolean();
        return new WhereClausePull(source, _predicateEvaluator);
    }

    /// <inheritdoc/>
    public override TuplePush GetPushStream(TuplePush destination, Event.IOutputter output, IXPathContext context)
    {
        _predicateEvaluator ??= Predicate.MakeElaborator().ElaborateForBoolean();
        return new WhereClausePush(output, destination, _predicateEvaluator);
    }

    /// <inheritdoc/>
    public override void GatherVariableReferences(ExpressionVisitor visitor, IBinding binding, IList<VariableReference> refs) =>
        ExpressionTool.GatherVariableReferences(Predicate, binding, refs);

    /// <inheritdoc/>
    public override void RefineVariableType(ExpressionVisitor visitor, IList<VariableReference> references, Expression returnExpr)
    {
        if (references is null)
        {
            throw new ArgumentNullException(nameof(references));
        }
        var actualItemType = Predicate.ItemType;
        foreach (var reference in references)
        {
            reference.RefineVariableType(actualItemType, Predicate.Cardinality,
                Predicate is Literal literal ? literal.GroundedValue : null, Predicate.SpecialProperties);
            ExpressionTool.ResetStaticProperties(returnExpr);
        }
    }

    /// <inheritdoc/>
    public override void ProcessOperands(OperandProcessor processor) =>
        (processor ?? throw new ArgumentNullException(nameof(processor)))(_predicateOp);

    /// <inheritdoc/>
    public override string ToShortString() => "where " + Predicate.ToShortString();

    /// <inheritdoc/>
    public override string ToString() => "where " + Predicate;

    /// <inheritdoc/>
    public override IDictionary<string, object?> GetTraceInfo() =>
        new Dictionary<string, object?>(1) { ["condition"] = Predicate.ToShortString() };

    /// <inheritdoc/>
    public override void Explain(ExpressionPresenter output)
    {
        output.StartElement("where");
        Predicate.Export(output);
        output.EndElement();
    }
}
