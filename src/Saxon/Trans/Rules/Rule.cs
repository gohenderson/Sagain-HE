// Ported from net/sf/saxon/trans/rules/Rule.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Om;
using Saxon.Pattern;

namespace Saxon.Trans.Rules;

/// <summary>
/// A rule in a mode: a pattern, the action to take when it matches (a template rule, or an
/// accumulator rule), its import precedence and priority, and its place in a chain of rules.
/// </summary>
/// <remarks>Not ported: exporting a rule (<c>export</c>, <c>exportOtherProperties</c>).</remarks>
public class Rule
{
    /// <summary>Creates a rule with nothing set, for subclasses.</summary>
    protected Rule()
    {
        Pattern = null!;
        Action = null!;
    }

    /// <summary>Creates a rule, and registers it with its action.</summary>
    /// <param name="pattern">The pattern that fires the rule.</param>
    /// <param name="action">The action taken when the pattern matches.</param>
    /// <param name="precedence">The import precedence.</param>
    /// <param name="minImportPrecedence">The lowest import precedence that <c>xsl:apply-imports</c> considers.</param>
    /// <param name="priority">The priority.</param>
    /// <param name="sequence">The rule's position in declaration order.</param>
    /// <param name="part">The rule's position among the rules made by splitting one union pattern.</param>
    public Rule(MatchPattern pattern, IRuleTarget action, int precedence, int minImportPrecedence, double priority, int sequence, int part)
    {
        Pattern = pattern;
        Action = action ?? throw new ArgumentNullException(nameof(action));
        Precedence = precedence;
        MinImportPrecedence = minImportPrecedence;
        Priority = priority;
        Sequence = sequence;
        PartNumber = part;
        action.RegisterRule(this);
    }

    /// <summary>The rule's position in declaration order.</summary>
    public int Sequence { get; protected set; }

    /// <summary>The rule's position among the rules made by splitting one union pattern.</summary>
    public int PartNumber { get; protected set; }

    /// <summary>The action taken when the pattern matches.</summary>
    public IRuleTarget Action { get; set; }

    /// <summary>The next rule in the chain, or null.</summary>
    public Rule? Next { get; set; }

    /// <summary>The pattern that fires the rule.</summary>
    public MatchPattern Pattern { get; set; }

    /// <summary>The import precedence.</summary>
    public int Precedence { get; protected set; }

    /// <summary>The lowest import precedence that <c>xsl:apply-imports</c> considers.</summary>
    public int MinImportPrecedence { get; protected set; }

    /// <summary>The priority.</summary>
    public double Priority { get; protected set; }

    /// <summary>Whether the pattern always matches an item in the rule's chain, so it needn't be tested.</summary>
    public bool IsAlwaysMatches { get; set; }

    /// <summary>The rule's rank in its mode: a higher rank wins, and rules of equal precedence
    /// and priority have equal rank.</summary>
    public int Rank { get; set; }

    /// <summary>Compares the ranks of two rules.</summary>
    /// <param name="other">The other rule.</param>
    /// <returns>Negative, zero or positive as this rule's rank is lower, the same, or higher.</returns>
    public int CompareRank(Rule other) => Rank - other.Rank;

    /// <summary>Compares two rules by precedence and then priority, before ranks are allocated.</summary>
    /// <param name="other">The other rule.</param>
    /// <returns>Negative, zero or positive as this rule ranks lower, the same, or higher.</returns>
    public int CompareComputedRank(Rule other)
    {
        if (Precedence == other.Precedence)
        {
            return Priority.CompareTo(other.Priority);
        }
        return Precedence < other.Precedence ? -1 : +1;
    }

    /// <summary>Whether the rule matches an item.</summary>
    /// <param name="item">The item.</param>
    /// <param name="context">The dynamic context.</param>
    /// <returns>True if the rule's pattern matches the item.</returns>
    public virtual bool Matches(IItem item, XPathContextMajor context) =>
        IsAlwaysMatches || Pattern.MatchesItem(item, context);
}
