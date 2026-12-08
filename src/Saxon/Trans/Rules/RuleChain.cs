// Ported from net/sf/saxon/trans/rules/RuleChain.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Trans.Rules;

/// <summary>A linked list of the rules for one kind of item, in descending order of rank.</summary>
public class RuleChain
{
    /// <summary>Creates an empty chain.</summary>
    public RuleChain()
    {
    }

    /// <summary>Creates a chain.</summary>
    /// <param name="head">Its first rule.</param>
    public RuleChain(Rule? head)
    {
        Head = head;
    }

    /// <summary>The first rule in the chain, or null if there is none.</summary>
    public Rule? Head { get; set; }

    /// <summary>Data that an optimizer keeps for the chain (Saxon-EE).</summary>
    public object? OptimizationData { get; set; }

    /// <summary>The number of rules in the chain.</summary>
    public int Length
    {
        get
        {
            var i = 0;
            for (var r = Head; r is not null; r = r.Next)
            {
                i++;
            }
            return i;
        }
    }

    /// <summary>Whether an optimizer keeps data for the chain.</summary>
    public bool HasOptimizationData => OptimizationData is not null;
}
