// Ported from net/sf/saxon/trans/rules/RuleSearchState.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Trans.Rules;

/// <summary>
/// The state of a search for the rule that matches an item, which can save work across the
/// rules of a chain. Saxon-HE keeps no state: every rule's preconditions hold.
/// </summary>
public class RuleSearchState
{
    /// <summary>The instance.</summary>
    public static RuleSearchState Instance { get; } = new();

    /// <summary>Creates a search state.</summary>
    protected RuleSearchState()
    {
    }

    /// <summary>Whether a rule's preconditions are met, so that its pattern must be tested.</summary>
    /// <param name="rule">The rule.</param>
    /// <returns>Always true in Saxon-HE.</returns>
    public virtual bool CheckPreconditions(Rule rule) => true;
}
