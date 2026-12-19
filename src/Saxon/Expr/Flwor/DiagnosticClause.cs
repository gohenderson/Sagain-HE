// Ported from net/sf/saxon/expr/flwor/DiagnosticClause.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Trace;

namespace Sagain.Expr.Flwor;

/// <summary>
/// Saxon's <c>trace</c> clause of a FLWOR expression (<c>for $x in 1 to 3 trace $x return $x</c>): for
/// each tuple, writes the items of an expression to the trace function's destination.
/// </summary>
/// <remarks>
/// The port's FLWOR expressions have no push streams, so there is no <c>DiagnosticClausePush</c>, and
/// the trace lines always have the pull stream's label, <c>FLWOR&lt;-</c> (ARCHITECTURE.md,
/// <c>expr.flwor</c>).
/// </remarks>
internal class DiagnosticClause : Clause
{
    private Operand? _sequenceOp;
    private PullEvaluator? _evaluator;

    /// <inheritdoc/>
    public override ClauseName ClauseKey => ClauseName.Diag;

    /// <summary>Evaluates the expression traced.</summary>
    public PullEvaluator Evaluator => _evaluator ??= Sequence.MakeElaborator().ElaborateForPull();

    /// <inheritdoc/>
    public override Clause Copy(FlworExpression flwor, RebindingMap rebindings)
    {
        var diag2 = new DiagnosticClause { Location = Location, PackageData = PackageData };
        diag2.InitSequence(flwor, Sequence.Copy(rebindings));
        return diag2;
    }

    /// <summary>Sets the expression traced, as an operand of the FLWOR expression.</summary>
    /// <param name="flwor">The FLWOR expression.</param>
    /// <param name="sequence">The expression.</param>
    public void InitSequence(FlworExpression flwor, Expression sequence) =>
        _sequenceOp = new Operand(flwor, sequence, IsRepeated ? OperandRole.RepeatNavigate : OperandRole.Navigate);

    /// <summary>The expression traced.</summary>
    public Expression Sequence =>
        (_sequenceOp ?? throw new InvalidOperationException("The trace clause has no expression")).ChildExpression;

    /// <inheritdoc/>
    public override TuplePull GetPullStream(TuplePull source, IXPathContext context) => new DiagnosticClausePull(source, this);

    /// <inheritdoc/>
    public override TuplePush GetPushStream(TuplePush destination, Event.IOutputter output, IXPathContext context) =>
        new DiagnosticClausePush(output, destination, this);

    /// <inheritdoc/>
    public override void ProcessOperands(OperandProcessor processor) =>
        (processor ?? throw new ArgumentNullException(nameof(processor)))(_sequenceOp!);

    /// <inheritdoc/>
    public override void GatherVariableReferences(ExpressionVisitor visitor, IBinding binding, IList<VariableReference> refs) =>
        ExpressionTool.GatherVariableReferences(Sequence, binding, refs);

    /// <inheritdoc/>
    public override void RefineVariableType(ExpressionVisitor visitor, IList<VariableReference> references, Expression returnExpr)
    {
        if (references is null)
        {
            throw new ArgumentNullException(nameof(references));
        }
        var seq = Sequence;
        var actualItemType = seq.ItemType;
        foreach (var reference in references)
        {
            reference.RefineVariableType(actualItemType, Sequence.Cardinality,
                seq is Literal literal ? literal.GroundedValue : null, seq.SpecialProperties);
            ExpressionTool.ResetStaticProperties(returnExpr);
        }
    }

    /// <inheritdoc/>
    public override string ToShortString() => "trace " + Sequence.ToShortString();

    /// <inheritdoc/>
    public override string ToString() => "trace " + Sequence;

    /// <inheritdoc/>
    public override void Explain(ExpressionPresenter output)
    {
        output.StartElement("trace");
        Sequence.Export(output);
        output.EndElement();
    }
}
