// Ported from net/sf/saxon/trans/rules/DeepSkipRuleSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Type;

namespace Sagain.Trans.Rules;

/// <summary>
/// The built-in rules of <c>on-no-match="deep-skip"</c>: apply templates to the children of a
/// document node, and drop anything else.
/// </summary>
internal sealed class DeepSkipRuleSet : IBuiltInRuleSet
{
    private DeepSkipRuleSet()
    {
    }

    /// <summary>The instance.</summary>
    public static DeepSkipRuleSet Instance { get; } = new();

    /// <inheritdoc/>
    public void Process(IItem item, ParameterSet? parameters, ParameterSet? tunnelParams, IOutputter output,
        IXPathContext context, ILocation locationId)
    {
        if (item is INodeInfo node && node.NodeKind == SaxonType.Document)
        {
            BuiltInRuleSetHelper.ApplyTemplatesTo(this, node.IterateChildAxis(AnyGNode.Instance),
                parameters, tunnelParams, output, context, locationId);
        }
    }

    /// <inheritdoc/>
    public string Name => "deep-skip";

    /// <inheritdoc/>
    public IReadOnlyList<BuiltInRules> GetActionForParentNodes(int nodeKind) =>
        nodeKind == SaxonType.Document ? [BuiltInRules.ApplyTemplatesToChildren] : [BuiltInRules.DeepSkip];
}
