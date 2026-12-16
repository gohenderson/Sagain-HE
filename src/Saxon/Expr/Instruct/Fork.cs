// Ported from net/sf/saxon/expr/instruct/Fork.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr.Elab;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Type;

namespace Sagain.Expr.Instruct;

/// <summary>
/// The instruction <c>xsl:fork</c>. Without streaming, its prongs are evaluated one after
/// another, as a sequence.
/// </summary>
/// <remarks>Streaming isn't ported.</remarks>
internal class Fork : Instruction
{
    private readonly Operand[] _operanda;

    /// <summary>Creates the instruction from the operands of a block.</summary>
    /// <param name="prongs">The prongs.</param>
    public Fork(IReadOnlyList<Operand> prongs)
    {
        if (prongs is null)
        {
            throw new ArgumentNullException(nameof(prongs));
        }
        _operanda = new Operand[prongs.Count];
        for (var i = 0; i < prongs.Count; i++)
        {
            _operanda[i] = new Operand(this, prongs[i].ChildExpression, OperandRole.SameFocusAction);
        }
    }

    /// <summary>Creates the instruction.</summary>
    /// <param name="prongs">The prongs.</param>
    public Fork(Expression[] prongs)
    {
        if (prongs is null)
        {
            throw new ArgumentNullException(nameof(prongs));
        }
        _operanda = new Operand[prongs.Length];
        for (var i = 0; i < prongs.Length; i++)
        {
            _operanda[i] = new Operand(this, prongs[i], OperandRole.SameFocusAction);
        }
    }

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => _operanda;

    /// <inheritdoc/>
    public override int InstructionNameCode => StandardNames.XslFork;

    /// <summary>The number of prongs.</summary>
    public int Size => _operanda.Length;

    /// <summary>A prong.</summary>
    /// <param name="i">Its index, from 0.</param>
    public Expression GetProng(int i) => _operanda[i].ChildExpression;

    /// <inheritdoc/>
    public override IItemType ItemType
    {
        get
        {
            if (Size == 0)
            {
                return ErrorType.Instance;
            }
            IItemType? t1 = null;
            foreach (var o in Operands())
            {
                var t2 = o.ChildExpression.ItemType;
                t1 = t1 is null ? t2 : SaxonType.GetCommonSuperType(t1, t2);
                if (t1 is AnyItemType)
                {
                    return t1; // no point going any further
                }
            }
            return t1!;
        }
    }

    /// <inheritdoc/>
    public override Expression Copy(Parser.RebindingMap rebindings)
    {
        var e2 = new Expression[Size];
        var i = 0;
        foreach (var o in Operands())
        {
            e2[i++] = o.ChildExpression.Copy(rebindings);
        }
        var f2 = new Fork(e2);
        Parser.ExpressionTool.CopyLocationInfo(this, f2);
        return f2;
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new ForkElaborator();

    private sealed class ForkElaborator : PushElaborator
    {
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (Fork)Expression;
            var prongs = new PushEvaluator[expr.Size];
            for (var i = 0; i < prongs.Length; i++)
            {
                prongs[i] = expr.GetProng(i).MakeElaborator().ElaborateForPush();
            }
            return (output, context) =>
            {
                foreach (var prong in prongs)
                {
                    Expression.DispatchTailCall(prong(output, context));
                }
                return null;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("fork", this);
        foreach (var o in Operands())
        {
            o.ChildExpression.Export(output);
        }
        output.EndElement();
    }
}
