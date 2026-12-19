// Ported from net/sf/saxon/expr/instruct/BreakInstr.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Tree.Iter;

namespace Sagain.Expr.Instruct;

/// <summary>
/// The instruction <c>xsl:break</c>: it asks the enclosing <c>xsl:iterate</c> to stop, after
/// the current iteration (its <c>select</c> or content, if any, is compiled into a block before it).
/// </summary>
internal class BreakInstr : Instruction, ITailCallInfo
{
    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => [];

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var b2 = new BreakInstr();
        ExpressionTool.CopyLocationInfo(this, b2);
        return b2;
    }

    /// <inheritdoc/>
    public override bool MayCreateNewNodes => true;

    /// <inheritdoc/>
    public override bool IsLiftable(bool forStreaming) => false;

    /// <inheritdoc/>
    public override int InstructionNameCode => StandardNames.XslBreak;

    /// <summary>Asks the enclosing loop to stop.</summary>
    /// <param name="context">The dynamic context.</param>
    public void MarkContext(IXPathContext context) =>
        (context ?? throw new ArgumentNullException(nameof(context))).MajorContext.RequestTailCall(this, null);

    /// <inheritdoc/>
    public override string ExpressionName => "xsl:break";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new BreakElaborator();

    /// <summary>The elaborator for <see cref="BreakInstr"/>.</summary>
    public class BreakElaborator : PushElaborator
    {
        /// <inheritdoc/>
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (BreakInstr)Expression;
            return (output, context) =>
            {
                expr.MarkContext(context);
                return null;
            };
        }

        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var expr = (BreakInstr)Expression;
            return context =>
            {
                expr.MarkContext(context);
                return null;
            };
        }

        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (BreakInstr)Expression;
            return context =>
            {
                expr.MarkContext(context);
                return EmptyIterator.Instance;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("break", this);
        output.EndElement();
    }
}
