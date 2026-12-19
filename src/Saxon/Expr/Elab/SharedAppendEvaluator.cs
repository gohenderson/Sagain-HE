// Ported from net/sf/saxon/expr/elab/SharedAppendEvaluator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Instruct;
using Sagain.Ma.Zeno;
using Sagain.Om;

namespace Sagain.Expr.Elab;

/// <summary>
/// Evaluates a block (such as <c>($seq, $item)</c>) into a <see cref="ZenoSequence"/>, so that
/// a value made by appending to a variable's value shares that value's storage: the case of a
/// recursive function that builds its result one item at a time.
/// </summary>
internal sealed class SharedAppendEvaluator : ISequenceEvaluator
{
    private readonly Block.ChainAction[] _actions;

    /// <summary>Makes the evaluator.</summary>
    /// <param name="expr">The block.</param>
    public SharedAppendEvaluator(Block expr)
    {
        _actions = new Block.ChainAction[expr.Size];
        for (var i = 0; i < expr.Size; i++)
        {
            var child = expr.Operanda[i].ChildExpression;
            if (child is VariableReference)
            {
                var eval = child.MakeElaborator().Eagerly();
                _actions[i] = (chain, context) => chain.AppendSequence(eval.Evaluate(context).Materialize());
            }
            else
            {
                var pull = child.MakeElaborator().ElaborateForPull();
                _actions[i] = (chain, context) =>
                {
                    var iter = pull(context);
                    for (IItem? item; (item = iter.Next()) is not null;)
                    {
                        chain = chain.Append(item);
                    }
                    return chain;
                };
            }
        }
    }

    /// <inheritdoc/>
    public ISequence Evaluate(IXPathContext context)
    {
        var chain = new ZenoSequence();
        foreach (var action in _actions)
        {
            chain = action(chain, context);
        }
        return chain;
    }
}
