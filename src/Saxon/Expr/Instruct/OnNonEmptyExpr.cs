// Ported from net/sf/saxon/expr/instruct/OnNonEmptyExpr.java (Saxon-HE 13.1).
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
/// The instruction <c>xsl:on-non-empty</c>: its content is evaluated only if the rest of the sequence constructor it is in produces something significant (see <see cref="ConditionalBlock"/>).
/// </summary>
/// <remarks>Streaming isn't ported.</remarks>
internal class OnNonEmptyExpr : UnaryExpression
{
    /// <summary>Makes the instruction.</summary>
    /// <param name="base">Its content.</param>
    public OnNonEmptyExpr(Expression @base)
        : base(@base)
    {
    }

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected override OperandRole OperandRole => new(0, OperandUsage.Transmission);

    /// <inheritdoc/>
    /// <remarks>Marked as having side effects, to suppress optimizations such as loop-lifting.</remarks>
    public override int IntrinsicDependencies => StaticProperty.HasSideEffects;

    /// <inheritdoc/>
    public override bool AllowExtractingCommonSubexpressions => false;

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
    public override Expression Copy(RebindingMap rebindings) => new OnNonEmptyExpr(BaseExpression.Copy(rebindings));

    /// <inheritdoc/>
    public override int GetImplementationMethod() => BaseExpression.GetImplementationMethod();

    /// <inheritdoc/>
    public override string ExpressionName => "onNonEmpty";

    /// <inheritdoc/>
    public override ISequenceIterator Iterate(IXPathContext context) => BaseExpression.Iterate(context);

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new SequenceInstr.SequenceInstrElaborator();

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("onNonEmpty", this);
        BaseExpression.Export(output);
        output.EndElement();
    }
}
