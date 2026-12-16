// Ported from net/sf/saxon/expr/flwor/LetClause.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Trace;

namespace Sagain.Expr.Flwor;

/// <summary>A <c>let</c> clause of a FLWOR expression.</summary>
internal class LetClause : Clause
{
    private LocalVariableBinding? _rangeVariable;
    private Operand? _sequenceOp;
    private ISequenceEvaluator? _variableEvaluator;

    /// <inheritdoc/>
    public override ClauseName ClauseKey => ClauseName.Let;

    /// <summary>Evaluates the variable's value (lazily, learning whether that pays).</summary>
    public ISequenceEvaluator Evaluator =>
        _variableEvaluator ??= LearningEvaluator.MakeLearningEvaluator(Sequence, Sequence.MakeElaborator().Lazily(true, false));

    /// <inheritdoc/>
    public override Clause Copy(FlworExpression flwor, RebindingMap rebindings)
    {
        var let2 = new LetClause
        {
            Location = Location,
            PackageData = PackageData,
            _rangeVariable = RangeVariable.Copy(),
        };
        let2.InitSequence(flwor, Sequence.Copy(rebindings));
        return let2;
    }

    /// <summary>Sets the expression whose value the variable takes, as an operand of the FLWOR expression.</summary>
    /// <param name="flwor">The FLWOR expression.</param>
    /// <param name="sequence">The expression.</param>
    public void InitSequence(FlworExpression flwor, Expression sequence) =>
        _sequenceOp = new Operand(flwor, sequence, IsRepeated ? OperandRole.RepeatNavigate : OperandRole.Navigate);

    /// <summary>The expression whose value the variable takes.</summary>
    public Expression Sequence
    {
        get => (_sequenceOp ?? throw new InvalidOperationException("The let clause has no value")).ChildExpression;
        set => (_sequenceOp ?? throw new InvalidOperationException("The let clause has no value")).ChildExpression = value;
    }

    /// <summary>The variable.</summary>
    public LocalVariableBinding RangeVariable
    {
        get => _rangeVariable ?? throw new InvalidOperationException("The let clause has no variable");
        set => _rangeVariable = value;
    }

    /// <summary>Evaluates the variable and puts its value in its slot.</summary>
    /// <param name="context">The dynamic context.</param>
    public void EvaluateRangeVariable(IXPathContext context)
    {
        var val = Evaluator.Evaluate(context);
        (context ?? throw new ArgumentNullException(nameof(context))).SetLocalVariable(RangeVariable.LocalSlotNumber, val);
    }

    /// <inheritdoc/>
    public override LocalVariableBinding[] RangeVariables => [RangeVariable];

    /// <inheritdoc/>
    public override TuplePull GetPullStream(TuplePull source, IXPathContext context) => new LetClausePull(source, this);

    /// <inheritdoc/>
    public override TuplePush GetPushStream(TuplePush destination, Event.IOutputter output, IXPathContext context) =>
        new LetClausePush(output, destination, this);

    /// <inheritdoc/>
    public override void ProcessOperands(OperandProcessor processor) =>
        (processor ?? throw new ArgumentNullException(nameof(processor)))(_sequenceOp!);

    /// <inheritdoc/>
    public override void TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        RoleDiagnostic Role() => new(RoleDiagnostic.Variable, RangeVariable.VariableQName.DisplayName, 0);
        if (visitor.StaticContext.XPathVersion < 40)
        {
            Sequence = TypeChecker.StrictTypeCheck(Sequence, RangeVariable.RequiredType, Role, visitor.StaticContext);
        }
        else
        {
            Sequence = visitor.Configuration.GetTypeChecker(false).StaticTypeCheck(Sequence, RangeVariable.RequiredType, Role, visitor);
        }
    }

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
    public override string ToShortString() => "let $" + RangeVariable.VariableQName.DisplayName + " := " + Sequence.ToShortString();

    /// <inheritdoc/>
    public override string ToString() => "let $" + RangeVariable.VariableQName.DisplayName + " := " + Sequence;

    /// <inheritdoc/>
    public override void Explain(ExpressionPresenter output)
    {
        output.StartElement("let");
        output.EmitAttribute("var", RangeVariable.VariableQName);
        output.EmitAttribute("slot", RangeVariable.LocalSlotNumber);
        Sequence.Export(output);
        output.EndElement();
    }
}
