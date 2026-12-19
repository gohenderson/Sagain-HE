// Ported from net/sf/saxon/expr/sort/GroupEndingIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr.Elab;
using Sagain.Functions;
using Sagain.Om;

namespace Sagain.Expr.Sort;

/// <summary>The groups of <c>group-ending-with</c>: a group ends at each item that matches the pattern.</summary>
internal class GroupEndingIterator : GroupMatchingIterator
{
    /// <summary>Creates the iterator.</summary>
    /// <param name="select">The evaluator of the population.</param>
    /// <param name="endPattern">The pattern.</param>
    /// <param name="context">The dynamic context.</param>
    public GroupEndingIterator(PullEvaluator select, Pattern.MatchPattern endPattern, IXPathContext context)
        : base(select, endPattern, context)
    {
    }

    /// <inheritdoc/>
    /// <remarks>Counts the groups with a second iterator.</remarks>
    public override int GetLength() => Count.SteppingCount(new GroupEndingIterator(Select, Pattern, BaseContext));

    /// <inheritdoc/>
    protected override void Advance()
    {
        CurrentMembers = new List<IItem>(20) { Current! };
        NextItem = Current;
        while (NextItem is not null)
        {
            if (Pattern.MatchesItem(NextItem, RunningContext))
            {
                NextItem = Population.Next();
                if (NextItem is not null)
                {
                    break;
                }
            }
            else
            {
                NextItem = Population.Next();
                if (NextItem is not null)
                {
                    CurrentMembers.Add(NextItem);
                }
            }
        }
    }
}
