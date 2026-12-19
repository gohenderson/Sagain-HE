// Ported from net/sf/saxon/expr/instruct/NumberInstruction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Trace;
using Sagain.Tree.Iter;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>
/// The part of <c>xsl:number</c> that computes the place marker: the list of integers giving
/// the position of the node being numbered. The formatting is done by
/// <see cref="NumberSequenceFormatter"/>.
/// </summary>
/// <remarks>The Enterprise Edition optimization isn't ported.</remarks>
internal class NumberInstruction : Expression
{
    /// <summary>level="single".</summary>
    public const int SingleLevel = 0;

    /// <summary>level="multiple".</summary>
    public const int MultiLevel = 1;

    /// <summary>level="any".</summary>
    public const int AnyLevel = 2;

    /// <summary>level="single" with no count or from pattern.</summary>
    public const int SimpleLevel = 3;

    /// <summary>The names of the levels, indexed by level.</summary>
    public static readonly IReadOnlyList<string> LevelNames = ["single", "multi", "any", "simple"];

    private readonly Operand _selectOp;
    private readonly Operand? _countOp;
    private readonly Operand? _fromOp;
    private readonly bool _hasVariablesInPatterns;

    /// <summary>Creates the instruction.</summary>
    /// <param name="select">The node to be numbered.</param>
    /// <param name="level">One of <see cref="SingleLevel"/>, <see cref="MultiLevel"/>, <see cref="AnyLevel"/> or <see cref="SimpleLevel"/>.</param>
    /// <param name="count">The count pattern, or null.</param>
    /// <param name="from">The from pattern, or null.</param>
    public NumberInstruction(Expression select, int level, MatchPattern? count, MatchPattern? from)
    {
        _selectOp = new Operand(this, select, new OperandRole(0, OperandUsage.Navigation, SequenceType.SingleNode));
        Level = level;
        if (count is not null)
        {
            _countOp = new Operand(this, count, OperandRole.Inspect);
        }
        if (from is not null)
        {
            _fromOp = new Operand(this, from, OperandRole.Inspect);
        }
        _hasVariablesInPatterns = MatchPattern.PatternContainsVariable(count) || MatchPattern.PatternContainsVariable(from);
    }

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => OperandSparseList(_selectOp, _countOp, _fromOp);

    /// <summary>The level.</summary>
    public int Level { get; }

    /// <summary>The count pattern, or null.</summary>
    public MatchPattern? Count => (MatchPattern?)_countOp?.ChildExpression;

    /// <summary>The from pattern, or null.</summary>
    public MatchPattern? From => (MatchPattern?)_fromOp?.ChildExpression;

    /// <summary>The node to be numbered.</summary>
    public Expression Select => _selectOp.ChildExpression;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var exp = new NumberInstruction(Select.Copy(rebindings), Level,
                                        (MatchPattern?)Count?.Copy(rebindings), (MatchPattern?)From?.Copy(rebindings));
        ExpressionTool.CopyLocationInfo(this, exp);
        return exp;
    }

    /// <inheritdoc/>
    public override IItemType ItemType => BuiltInAtomicType.Integer;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => Level switch
    {
        SimpleLevel or SingleLevel or AnyLevel => StaticProperty.AllowsZeroOrOne,
        _ => StaticProperty.AllowsZeroOrMore,
    };

    /// <inheritdoc/>
    public override int GetImplementationMethod() => IterateMethod;

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context)
    {
        var source = (INodeInfo)Select.EvaluateItem(context)!;
        return GetPlaceMarker(source, context);
    }

    private ListIterator<IItem> GetPlaceMarker(INodeInfo source, IXPathContext context)
    {
        var numbers = new List<IItem>(1);
        switch (Level)
        {
            case SimpleLevel:
                AddIfNotZero(numbers, Navigator.GetNumberSimple(source, context));
                break;
            case SingleLevel:
                AddIfNotZero(numbers, Navigator.GetNumberSingle(source, Count, From, context));
                break;
            case AnyLevel:
                AddIfNotZero(numbers, Navigator.GetNumberAny(this, source, Count, From, context, _hasVariablesInPatterns));
                break;
            case MultiLevel:
                foreach (var n in Navigator.GetNumberMulti(source, Count, From, context))
                {
                    numbers.Add(Int64Value.MakeIntegerValue(n));
                }
                break;
        }
        return new ListIterator<IItem>(numbers);
    }

    private static void AddIfNotZero(List<IItem> numbers, long value)
    {
        if (value != 0)
        {
            numbers.Add(Int64Value.MakeIntegerValue(value));
        }
    }

    /// <inheritdoc/>
    public override string ExpressionName => "xsl:number";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new NumberInstructionElaborator();

    private sealed class NumberInstructionElaborator : PullElaborator
    {
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (NumberInstruction)Expression;
            var sourceEval = expr.Select.MakeElaborator().ElaborateForItem();
            return context =>
            {
                var source = (INodeInfo)sourceEval(context)!;
                return expr.GetPlaceMarker(source, context);
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("nodeNum", this);
        output.EmitAttribute("level", LevelNames[Level]);
        output.SetChildRole("select");
        Select.Export(output);
        if (Count is not null)
        {
            output.SetChildRole("count");
            Count.Export(output);
        }
        if (From is not null)
        {
            output.SetChildRole("from");
            From.Export(output);
        }
        output.EndElement();
    }
}
