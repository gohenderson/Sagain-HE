// Ported from net/sf/saxon/expr/instruct/SequenceInstr.java (Saxon-HE 13.1).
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
/// An <c>xsl:sequence</c> instruction, compiled. It does nothing but deliver its operand: it
/// exists so that the instruction can be traced and so that its operand is treated as an
/// instruction.
/// </summary>
internal class SequenceInstr : UnaryExpression
{
    /// <summary>Makes the instruction.</summary>
    /// <param name="base">The expression in its <c>select</c> attribute or content.</param>
    public SequenceInstr(Expression @base)
        : base(@base)
    {
    }

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected override OperandRole OperandRole => new(0, OperandUsage.Transmission);

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        Operand.TypeCheck(visitor, contextInfo);
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        Operand.Optimize(visitor, contextInfo);
        return this;
    }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings) => new SequenceInstr(BaseExpression.Copy(rebindings));

    /// <inheritdoc/>
    public override int GetImplementationMethod() => BaseExpression.GetImplementationMethod();

    /// <inheritdoc/>
    public override string ExpressionName => "sequence";

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => BaseExpression.Iterate(context);

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new SequenceInstrElaborator();

    /// <summary>The elaborator: it hands everything to the operand's own elaborator.</summary>
    public class SequenceInstrElaborator : PushElaborator
    {
        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (UnaryExpression)Expression;
            return expr.BaseExpression.MakeElaborator().ElaborateForPull();
        }

        /// <inheritdoc/>
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (UnaryExpression)Expression;
            return expr.BaseExpression.MakeElaborator().ElaborateForPush();
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output) => BaseExpression.Export(output);
}
