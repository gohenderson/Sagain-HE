// Ported from net/sf/saxon/trans/rules/RuleSetWithWarnings.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Tree.Util;

namespace Sagain.Trans.Rules;

/// <summary>
/// A built-in rule set that reports a warning (XTDE0555) for each item it processes, and then
/// does what another rule set does (<c>xsl:mode/@warning-on-no-match="yes"</c>).
/// </summary>
/// <remarks>The warning goes to the configuration's logger, where the Java sends it to the
/// controller's error reporter.</remarks>
internal sealed class RuleSetWithWarnings : IBuiltInRuleSet
{
    /// <summary>Creates the rule set.</summary>
    /// <param name="baseRuleSet">The rule set that processes the items.</param>
    public RuleSetWithWarnings(IBuiltInRuleSet baseRuleSet)
    {
        BaseRuleSet = baseRuleSet;
    }

    /// <summary>The rule set that processes the items.</summary>
    public IBuiltInRuleSet BaseRuleSet { get; }

    /// <inheritdoc/>
    public void Process(IItem item, ParameterSet? parameters, ParameterSet? tunnelParams, IOutputter output,
        IXPathContext context, ILocation locationId)
    {
        OutputWarning(item, context);
        BaseRuleSet.Process(item, parameters, tunnelParams, output, context, locationId);
    }

    /// <inheritdoc/>
    public string Name => BaseRuleSet + " with warnings";

    /// <summary>Reports that no rule matches an item.</summary>
    /// <param name="item">The item.</param>
    /// <param name="context">The dynamic context.</param>
    public static void OutputWarning(IItem item, IXPathContext context)
    {
        var id = item is INodeInfo node
            ? "the node " + Navigator.GetPath(node)
            : "the atomic value " + item.UnicodeStringValue;
        var warning = new XmlProcessingIncident("No user-defined template rule matches " + id, "XTDE0555").AsWarning();
        context.Controller!.ErrorReporter.Report(warning);
    }

    /// <inheritdoc/>
    public IReadOnlyList<BuiltInRules> GetActionForParentNodes(int nodeKind) => BaseRuleSet.GetActionForParentNodes(nodeKind);
}
