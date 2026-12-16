// Ported from net/sf/saxon/trans/rules/FailRuleSet.java (Saxon-HE 13.1).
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

/// <summary>The built-in rules of <c>on-no-match="fail"</c>: fail with XTDE0555.</summary>
internal sealed class FailRuleSet : IBuiltInRuleSet
{
    private FailRuleSet()
    {
    }

    /// <summary>The instance.</summary>
    public static FailRuleSet Instance { get; } = new();

    /// <inheritdoc/>
    public void Process(IItem item, ParameterSet? parameters, ParameterSet? tunnelParams, IOutputter output,
        IXPathContext context, ILocation locationId)
    {
        var id = Err.Depict(item);
        throw new XPathException("No user-defined template rule in " +
            (context.CurrentMode ?? throw new InvalidOperationException("No current mode")).Mode.GetModeTitle(false) +
            " matches " + id, "XTDE0555", locationId.SaveLocation());
    }

    /// <inheritdoc/>
    public string Name => "fail";

    /// <inheritdoc/>
    public IReadOnlyList<BuiltInRules> GetActionForParentNodes(int nodeKind) => [BuiltInRules.Fail];
}
