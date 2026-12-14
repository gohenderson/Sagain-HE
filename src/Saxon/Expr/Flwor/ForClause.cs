// Ported from net/sf/saxon/expr/flwor/ForClause.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Saxon.Expr.Elab;
using Saxon.Expr.Parser;
using Saxon.Functions;
using Saxon.Om;
using Saxon.Trace;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Expr.Flwor;

/// <summary>A <c>for</c> clause of a FLWOR expression, with one range variable and perhaps a position variable.</summary>
internal class ForClause : Clause
{
    private LocalVariableBinding? _rangeVariable;
    private Operand? _sequenceOp;
    private PullEvaluator? _sequenceOperandEvaluator;

    /// <inheritdoc/>
    public override ClauseName ClauseKey => ClauseName.For;

    /// <inheritdoc/>
    public override Clause Copy(FlworExpression flwor, RebindingMap rebindings)
    {
        var f2 = new ForClause
        {
            Location = Location,
            PackageData = PackageData,
            _rangeVariable = RangeVariable.Copy(),
            PositionVariable = PositionVariable?.Copy(),
            IsAllowingEmpty = IsAllowingEmpty,
        };
        f2.InitSequence(flwor, Sequence.Copy(rebindings));
        return f2;
    }

    /// <summary>Sets the expression the variable ranges over, as an operand of the FLWOR expression.</summary>
    /// <param name="flwor">The FLWOR expression.</param>
    /// <param name="sequence">The expression.</param>
    public void InitSequence(FlworExpression flwor, Expression sequence) =>
        _sequenceOp = new Operand(flwor, sequence, IsRepeated ? OperandRole.RepeatNavigate : OperandRole.Navigate);

    /// <summary>The expression the variable ranges over.</summary>
    public Expression Sequence
    {
        get => SequenceOp.ChildExpression;
        set => SequenceOp.ChildExpression = value;
    }

    /// <summary>The operand holding the expression the variable ranges over.</summary>
    public Operand SequenceOp => _sequenceOp ?? throw new InvalidOperationException("The for clause has no sequence");

    /// <summary>Iterates over the sequence.</summary>
    /// <param name="context">The dynamic context.</param>
    protected internal ISequenceIterator GetIterator(IXPathContext context)
    {
        _sequenceOperandEvaluator ??= Sequence.MakeElaborator().ElaborateForPull();
        return _sequenceOperandEvaluator(context);
    }

    /// <summary>The range variable.</summary>
    public LocalVariableBinding RangeVariable
    {
        get => _rangeVariable ?? throw new InvalidOperationException("The for clause has no variable");
        set => _rangeVariable = value;
    }

    /// <summary>The position variable (<c>at $p</c>), or null.</summary>
    public LocalVariableBinding? PositionVariable { get; set; }

    /// <inheritdoc/>
    public override LocalVariableBinding[] RangeVariables =>
        PositionVariable is null ? [RangeVariable] : [RangeVariable, PositionVariable];

    /// <summary>Whether the clause says <c>allowing empty</c>.</summary>
    public bool IsAllowingEmpty { get; set; }

    /// <inheritdoc/>
    public override void TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        var decl = RangeVariable.RequiredType;
        RoleDiagnostic Role() => new(RoleDiagnostic.Variable, RangeVariable.VariableQName.DisplayName, 0);
        if (IsAllowingEmpty && !Value.Cardinality.AllowsZero(decl.Cardinality))
        {
            Sequence = CardinalityChecker.MakeCardinalityChecker(Sequence, StaticProperty.AllowsOneOrMore, Role);
        }
        var sequenceType = SequenceType.MakeSequenceType(decl.PrimaryType, StaticProperty.AllowsZeroOrMore);
        if (visitor.StaticContext.XPathVersion < 40)
        {
            Sequence = TypeChecker.StrictTypeCheck(Sequence, sequenceType, Role, visitor.StaticContext);
        }
        else
        {
            Sequence = visitor.Configuration.GetTypeChecker(false).StaticTypeCheck(Sequence, sequenceType, Role, visitor);
        }
    }

    /// <inheritdoc/>
    public override TuplePull GetPullStream(TuplePull source, IXPathContext context) =>
        IsAllowingEmpty ? new ForClauseOuterPull(source, this) : new ForClausePull(source, this);

    /// <inheritdoc/>
    public override TuplePush GetPushStream(TuplePush destination, Event.IOutputter output, IXPathContext context) =>
        IsAllowingEmpty ? new ForClauseOuterPush(output, destination, this) : new ForClausePush(output, destination, this);

    /// <summary>
    /// Tries to move a condition of a <c>where</c> clause into this clause's sequence as a
    /// predicate (<c>for $x in S where C</c> becomes <c>for $x in S[C']</c>).
    /// </summary>
    /// <param name="flwor">The FLWOR expression.</param>
    /// <param name="visitor">The expression visitor.</param>
    /// <param name="contextItemType">The static context item type.</param>
    /// <param name="condition">The condition.</param>
    /// <returns>Whether it was moved.</returns>
    public bool AddPredicate(FlworExpression flwor, ExpressionVisitor visitor, ContextItemStaticInfo? contextItemType, Expression condition)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        if (condition is null)
        {
            throw new ArgumentNullException(nameof(condition));
        }
        var config = Configuration;
        var opt = visitor.ObtainOptimizer();
        var debug = config.TraceOptimizerDecisions;
        var th = config.TypeHierarchy;
        Expression? head = null;
        var selection = Sequence;
        var selectionContextItemType = contextItemType?.ItemType;
        if (Sequence is SlashExpression slash)
        {
            if (slash.IsAbsolute)
            {
                head = slash.FirstStep;
                selection = slash.RemainingSteps;
                selectionContextItemType = head.ItemType;
            }
            else
            {
                var p = slash.TryToMakeAbsolute();
                if (p is not null)
                {
                    Sequence = p;
                    head = p.FirstStep;
                    selection = p.RemainingSteps;
                    selectionContextItemType = head.ItemType;
                }
            }
        }
        var changed = false;
        if (PositionVariable is not null && PositionVariable.NominalReferenceCount == 0)
        {
            PositionVariable = null;
        }
        // (The Java also takes a CompareToIntegerConstant, which the port doesn't make.)
        if (PositionVariable is not null && condition is ValueComparison or GeneralComparison &&
            ExpressionTool.DependsOnVariable(condition, [PositionVariable]))
        {
            var comp = (IComparisonExpression)condition;
            Expression[] operands = [comp.LhsExpression, comp.RhsExpression];
            if (ExpressionTool.DependsOnVariable(flwor, [PositionVariable]))
            {
                return false;
            }
            for (var op = 0; op < 2; op++)
            {
                IBinding[] thisVar = [RangeVariable];
                if (PositionVariable is not null && operands[op] is VariableReference && !changed)
                {
                    var varRefs = new List<VariableReference>();
                    ExpressionTool.GatherVariableReferences(condition, PositionVariable, varRefs);
                    if (varRefs.Count == 1 && ReferenceEquals(varRefs[0], operands[op]) &&
                        !ExpressionTool.DependsOnFocus(operands[1 - op]) &&
                        !ExpressionTool.DependsOnVariable(operands[1 - op], thisVar))
                    {
                        var rsc = new RetainedStaticContext(visitor.StaticContext);
                        var position = SystemFunction.MakeCall("position", rsc);
                        var predicate = condition.Copy(new RebindingMap());
                        var child = op == 0 ? ((IComparisonExpression)predicate).Lhs : ((IComparisonExpression)predicate).Rhs;
                        child.ChildExpression = position;
                        if (debug)
                        {
                            opt.Trace("Replaced positional variable in predicate by position()", predicate);
                        }
                        selection = new FilterExpression(selection, predicate);
                        ExpressionTool.CopyLocationInfo(predicate, selection);
                        var cit = config.MakeContextItemStaticInfo(selectionContextItemType ?? AnyItemType.Instance, Optionality.Optional);
                        selection = selection.TypeCheck(visitor, cit);
                        if (!ExpressionTool.DependsOnVariable(flwor, [PositionVariable]))
                        {
                            PositionVariable = null;
                        }
                        changed = true;
                        break;
                    }
                }
            }
        }
        if (PositionVariable is null)
        {
            IBinding[] thisVar = [RangeVariable];
            if (opt.IsVariableReplaceableByDot(condition, thisVar))
            {
                Expression replacement = new ContextItemExpression();
                var found = ExpressionTool.InlineVariableReferences(condition, RangeVariable, replacement);
                if (found)
                {
                    var cit = config.MakeContextItemStaticInfo(Sequence.ItemType, Optionality.Optional);
                    var predicate = condition.TypeCheck(visitor, cit);
                    var rel = th.Relationship(predicate.ItemType, BuiltInAtomicType.Integer);
                    if (rel != Affinity.Disjoint)
                    {
                        var rsc = new RetainedStaticContext(visitor.StaticContext);
                        predicate = SystemFunction.MakeCall("boolean", rsc, predicate);
                    }
                    selection = new FilterExpression(selection, predicate);
                    ExpressionTool.CopyLocationInfo(predicate, selection);
                    cit = config.MakeContextItemStaticInfo(selectionContextItemType ?? AnyItemType.Instance, Optionality.Optional);
                    selection = selection.TypeCheck(visitor, cit);
                    changed = true;
                }
            }
        }
        if (changed)
        {
            if (head is null)
            {
                Sequence = selection;
            }
            else if (head is RootExpression && selection.IsCallOn<KeyFn>())
            {
                Sequence = selection;
            }
            else
            {
                var path = ExpressionTool.MakePathExpression(head, selection);
                if (path is SlashExpression pathSlash)
                {
                    ExpressionTool.CopyLocationInfo(condition, path);
                    var k = visitor.ObtainOptimizer().ConvertPathExpressionToKey(pathSlash, visitor);
                    Sequence = k ?? path;
                    SequenceOp.TypeCheck(visitor, contextItemType!);
                    SequenceOp.Optimize(visitor, contextItemType!);
                }
            }
        }
        return changed;
    }

    /// <inheritdoc/>
    public override void ProcessOperands(OperandProcessor processor) =>
        (processor ?? throw new ArgumentNullException(nameof(processor)))(SequenceOp);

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
        var actualItemType = Sequence.ItemType;
        if (actualItemType is ErrorType)
        {
            actualItemType = AnyItemType.Instance;
        }
        foreach (var reference in references)
        {
            reference.RefineVariableType(actualItemType,
                IsAllowingEmpty ? StaticProperty.AllowsZeroOrOne : StaticProperty.ExactlyOne,
                null, Sequence.SpecialProperties);
        }
    }

    /// <inheritdoc/>
    public override string ToShortString() => Stringify(true);

    /// <inheritdoc/>
    public override string ToString() => Stringify(false);

    private string Stringify(bool abbreviate)
    {
        var fsb = new StringBuilder(64);
        fsb.Append(KeyName(ClauseKey)).Append(" $").Append(RangeVariable.VariableQName.DisplayName).Append(' ');
        if (PositionVariable is not null)
        {
            fsb.Append("at $").Append(PositionVariable.VariableQName.DisplayName).Append(' ');
        }
        fsb.Append("in ").Append(abbreviate ? Sequence.ToShortString() : Sequence.ToString());
        return fsb.ToString();
    }

    /// <inheritdoc/>
    public override void Explain(ExpressionPresenter output)
    {
        output.StartElement(ClauseKey.ToString().ToLowerInvariant());
        output.EmitAttribute("var", RangeVariable.VariableQName);
        output.EmitAttribute("slot", RangeVariable.LocalSlotNumber);
        var posVar = PositionVariable;
        if (posVar is not null)
        {
            output.EmitAttribute("at", posVar.VariableQName);
            output.EmitAttribute("at-slot", posVar.LocalSlotNumber);
        }
        Sequence.Export(output);
        output.EndElement();
    }
}
