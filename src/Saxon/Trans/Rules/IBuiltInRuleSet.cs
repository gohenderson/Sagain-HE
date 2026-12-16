// Ported from net/sf/saxon/trans/rules/BuiltInRuleSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Om;

namespace Sagain.Trans.Rules;

/// <summary>
/// A set of built-in template rules: what a mode does with an item that none of its rules
/// match (<c>xsl:mode/@on-no-match</c>).
/// </summary>
internal interface IBuiltInRuleSet : IContextOriginator
{
    /// <summary>Processes an item that no rule matches.</summary>
    /// <param name="item">The item.</param>
    /// <param name="parameters">The parameters passed to <c>xsl:apply-templates</c>.</param>
    /// <param name="tunnelParams">The tunnel parameters passed.</param>
    /// <param name="output">The destination.</param>
    /// <param name="context">The dynamic context.</param>
    /// <param name="locationId">The location of the instruction, for errors.</param>
    void Process(IItem item, ParameterSet? parameters, ParameterSet? tunnelParams, IOutputter output,
        IXPathContext context, ILocation locationId);

    /// <summary>The rule set's name, such as <c>text-only</c>.</summary>
    string Name { get; }

    /// <summary>What the rule set does with a node of a kind that has children.</summary>
    /// <param name="nodeKind">The node kind.</param>
    /// <returns>The actions, in order.</returns>
    IReadOnlyList<BuiltInRules> GetActionForParentNodes(int nodeKind);
}

/// <summary>Helpers for the built-in rule sets (new in the port: the Java repeats this code in each one).</summary>
internal static class BuiltInRuleSetHelper
{
    /// <summary>Applies templates in the current mode to a sequence, as the built-in rules do to
    /// a node's children or attributes.</summary>
    internal static void ApplyTemplatesTo(IContextOriginator origin, ISequenceIterator items,
        ParameterSet? parameters, ParameterSet? tunnelParams, IOutputter output,
        IXPathContext context, ILocation locationId)
    {
        var c2 = context.NewContext();
        c2.Origin = origin;
        c2.TrackFocus(items);
        c2.SetCurrentComponent(c2.CurrentMode); // Bug 3508
        Expression.DispatchTailCall((c2.CurrentMode ?? throw new InvalidOperationException("No current mode")).Mode
            .ApplyTemplates(parameters, tunnelParams, null, output, c2, locationId));
    }
}
