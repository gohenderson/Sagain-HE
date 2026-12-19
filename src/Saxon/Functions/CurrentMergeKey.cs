// Ported from net/sf/saxon/functions/CurrentMergeKey.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Sort;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Iter;

namespace Sagain.Functions;

/// <summary>The XSLT function <c>current-merge-key()</c>.</summary>
internal class CurrentMergeKey : SystemFunction
{
    /// <summary>Ties the function to the <c>xsl:merge</c> it is in.</summary>
    /// <param name="instruction">The instruction.</param>
    public void SetControllingInstruction(MergeInstr instruction) => ControllingInstruction = instruction;

    /// <summary>The <c>xsl:merge</c> the call is in, or null if not known.</summary>
    public MergeInstr? ControllingInstruction { get; private set; }

    /// <inheritdoc/>
    public override Expression MakeFunctionCall(params Expression[] arguments) => new ScopedCall(this, arguments);

    // A call whose scope is the xsl:merge instruction.
    private sealed class ScopedCall(CurrentMergeKey target, Expression[] arguments) : SystemFunctionCall(target, arguments)
    {
        public override Expression? ScopingExpression => ((CurrentMergeKey)TargetFunction).ControllingInstruction;
    }

    /// <summary>The atomic values of the current merge key.</summary>
    /// <param name="c">The dynamic context.</param>
    /// <exception cref="XPathException">XTDE3510, if there is no current merge key.</exception>
    public static ISequenceIterator Iterate(IXPathContext c)
    {
        var gi = (c ?? throw new ArgumentNullException(nameof(c))).CurrentMergeGroupIterator
                 ?? throw new XPathException("There is no current merge key", "XTDE3510");
        var items = new List<IItem>();
        foreach (var val in gi.CompositeMergeKey!)
        {
            var iter = val.Iterate();
            for (var item = iter.Next(); item is not null; item = iter.Next())
            {
                items.Add(item);
            }
        }
        return new ListIterator<IItem>(items);
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments) =>
        SequenceTool.ToLazySequence(Iterate(context));
}
