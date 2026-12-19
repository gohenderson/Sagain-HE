// Ported from net/sf/saxon/functions/CurrentMergeGroup.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Sort;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Functions;

/// <summary>The XSLT function <c>current-merge-group()</c>, with or without a source name.</summary>
internal class CurrentMergeGroup : SystemFunction
{
    private readonly HashSet<string> _allowedNames = new(StringComparer.Ordinal);

    /// <summary>
    /// Ties the function to the <c>xsl:merge</c> it is in, which gives the names of its
    /// sources.
    /// </summary>
    /// <param name="instruction">The instruction.</param>
    /// <param name="isInLoop">Whether the call is evaluated repeatedly within it.</param>
    public void SetControllingInstruction(MergeInstr instruction, bool isInLoop)
    {
        ControllingInstruction = instruction ?? throw new ArgumentNullException(nameof(instruction));
        IsInLoop = isInLoop;
        foreach (var m in instruction.MergeSources)
        {
            var name = m.SourceName;
            if (name is not null)
            {
                _allowedNames.Add(name);
            }
        }
    }

    /// <summary>The <c>xsl:merge</c> the call is in, or null if not known.</summary>
    public MergeInstr? ControllingInstruction { get; private set; }

    /// <summary>Whether the call is evaluated repeatedly within the instruction.</summary>
    public bool IsInLoop { get; private set; }

    /// <summary>Any item.</summary>
    public override IItemType ResultItemType => AnyItemType.Instance;

    /// <inheritdoc/>
    public override int GetSpecialProperties(Expression[] arguments) => 0;

    /// <inheritdoc/>
    public override Expression MakeFunctionCall(params Expression[] arguments) => new ScopedCall(this, arguments);

    // A call whose scope is the xsl:merge instruction.
    private sealed class ScopedCall(CurrentMergeGroup target, Expression[] arguments) : SystemFunctionCall(target, arguments)
    {
        public override Expression? ScopingExpression => ((CurrentMergeGroup)TargetFunction).ControllingInstruction;
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        string? source = null;
        if (arguments.Length > 0)
        {
            var value = arguments[0].Head();
            if (value is not null)
            {
                source = value.StringValue;
            }
        }
        return SequenceTool.ToLazySequence(CurrentGroup(source, context));
    }

    private ISequenceIterator CurrentGroup(string? source, IXPathContext c)
    {
        var gi = c.CurrentMergeGroupIterator ?? throw new XPathException("There is no current merge group", "XTDE3480");
        if (source is null)
        {
            return gi.CurrentGroup().Iterate();
        }
        if (!_allowedNames.Contains(source))
        {
            throw new XPathException("Supplied argument (" + source +
                                     ") is not the name of any xsl:merge-source in the containing xsl:merge instruction", "XTDE3490");
        }
        return gi.IterateCurrentGroup(source);
    }
}
