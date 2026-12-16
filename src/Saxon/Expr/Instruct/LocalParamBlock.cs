// Ported from net/sf/saxon/expr/instruct/LocalParamBlock.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Trace;
using Sagain.Type;

namespace Sagain.Expr.Instruct;

/// <summary>
/// The parameters of <c>xsl:iterate</c>: evaluating the block sets each parameter to its
/// initial value.
/// </summary>
internal class LocalParamBlock : Instruction
{
    private readonly Operand[] _operanda;

    /// <summary>Makes the block.</summary>
    /// <param name="parameters">The parameters.</param>
    public LocalParamBlock(IReadOnlyList<LocalParam> parameters)
    {
        if (parameters is null)
        {
            throw new ArgumentNullException(nameof(parameters));
        }
        _operanda = new Operand[parameters.Count];
        for (var i = 0; i < parameters.Count; i++)
        {
            _operanda[i] = new Operand(this, parameters[i], OperandRole.Navigate);
        }
    }

    /// <inheritdoc/>
    public override string ExpressionName => "params";

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() => _operanda;

    /// <summary>The number of parameters.</summary>
    public int NumberOfParams => _operanda.Length;

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties() => 0;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        if (rebindings is null)
        {
            throw new ArgumentNullException(nameof(rebindings));
        }
        var lps2 = new LocalParam[NumberOfParams];
        var i = 0;
        foreach (var o in Operands())
        {
            var oldLps = (LocalParam)o.ChildExpression;
            var newLps = (LocalParam)oldLps.Copy(rebindings);
            rebindings.Put(oldLps, newLps);
            lps2[i++] = newLps;
        }
        return new LocalParamBlock(lps2);
    }

    /// <inheritdoc/>
    public sealed override IItemType ItemType => ErrorType.Instance;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.Empty;

    /// <inheritdoc/>
    public override int GetImplementationMethod() => ProcessMethod;

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new LocalParamBlockElaborator();

    /// <summary>The elaborator for <see cref="LocalParamBlock"/>.</summary>
    public class LocalParamBlockElaborator : PushElaborator
    {
        /// <inheritdoc/>
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (LocalParamBlock)Expression;
            var paramEval = new ISequenceEvaluator[expr._operanda.Length];
            for (var i = 0; i < expr._operanda.Length; i++)
            {
                paramEval[i] = expr._operanda[i].ChildExpression.MakeElaborator().Eagerly();
            }
            return (output, context) =>
            {
                foreach (var eagerEvaluator in paramEval)
                {
                    eagerEvaluator.Evaluate(context);
                }
                return null;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("params", this);
        foreach (var o in Operands())
        {
            o.ChildExpression.Export(output);
        }
        output.EndElement();
    }
}
