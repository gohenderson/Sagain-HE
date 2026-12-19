// Ported from net/sf/saxon/expr/instruct/NextIteration.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;

namespace Sagain.Expr.Instruct;

/// <summary>
/// The instruction <c>xsl:next-iteration</c>: it sets the parameters of the enclosing
/// <c>xsl:iterate</c> for the next iteration.
/// </summary>
/// <remarks>Streaming isn't ported.</remarks>
internal class NextIteration : Instruction, ITailCallInfo
{
    private IReadOnlyList<WithParam>? _actualParams;

    /// <summary>The <c>xsl:with-param</c> parameters.</summary>
    public IReadOnlyList<WithParam>? Parameters
    {
        get => _actualParams;
        set => _actualParams = value;
    }

    /// <inheritdoc/>
    public override bool IsLiftable(bool forStreaming) => false;

    /// <inheritdoc/>
    public override int InstructionNameCode => StandardNames.XslNextIteration;

    /// <inheritdoc/>
    public override Expression Simplify()
    {
        WithParam.Simplify(_actualParams);
        return this;
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        WithParam.TypeCheck(_actualParams, visitor, contextInfo);
        return this;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var c2 = new NextIteration();
        ExpressionTool.CopyLocationInfo(this, c2);
        c2._actualParams = WithParam.Copy(c2, _actualParams, rebindings);
        return c2;
    }

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands()
    {
        var list = new List<Operand>();
        WithParam.GatherOperands(_actualParams, list);
        return list;
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new NextIterationElaborator();

    /// <summary>The elaborator for <see cref="NextIteration"/>.</summary>
    public class NextIterationElaborator : PushElaborator
    {
        /// <inheritdoc/>
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (NextIteration)Expression;
            return (output, context) =>
            {
                var cm = context.MajorContext;
                var actualParams = expr._actualParams!;
                if (actualParams.Count == 1)
                {
                    cm.SetLocalVariable(actualParams[0].SlotNumber, actualParams[0].GetSelectValue(context));
                }
                else
                {
                    var oldVars = cm.GetAllVariableValues();
                    var newVars = (ISequence?[])oldVars.Clone();
                    foreach (var wp in actualParams)
                    {
                        newVars[wp.SlotNumber] = wp.GetSelectValue(context);
                    }
                    cm.ResetAllVariableValues(newVars);
                }
                cm.RequestTailCall(expr, null);
                return null;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("nextIteration", this);
        if (_actualParams is { Count: > 0 })
        {
            WithParam.ExportParameters(_actualParams, output, false);
        }
        output.EndElement();
    }
}
