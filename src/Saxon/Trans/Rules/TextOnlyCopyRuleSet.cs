// Ported from net/sf/saxon/trans/rules/TextOnlyCopyRuleSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Ma.Arrays;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Trans.Rules;

/// <summary>
/// The built-in rules of XSLT 1.0 and 2.0, and of <c>on-no-match="text-only-copy"</c>: apply
/// templates to the children of a document or element node, copy text nodes, attributes and
/// atomic values as text, and do nothing with anything else.
/// </summary>
internal sealed class TextOnlyCopyRuleSet : IBuiltInRuleSet
{
    private TextOnlyCopyRuleSet()
    {
    }

    /// <summary>The instance.</summary>
    public static TextOnlyCopyRuleSet Instance { get; } = new();

    /// <inheritdoc/>
    public void Process(IItem item, ParameterSet? parameters, ParameterSet? tunnelParams, IOutputter output,
        IXPathContext context, ILocation locationId)
    {
        if (item is INodeInfo node)
        {
            switch (node.NodeKind)
            {
                case SaxonType.Document:
                case SaxonType.Element:
                    BuiltInRuleSetHelper.ApplyTemplatesTo(this, node.IterateChildAxis(AnyGNode.Instance),
                        parameters, tunnelParams, output, context, locationId);
                    return;
                case SaxonType.Text:
                case SaxonType.Attribute:
                    output.Characters(item.UnicodeStringValue, locationId, ReceiverOption.None);
                    return;
                default:
                    // comments, processing instructions and namespaces: do nothing
                    return;
            }
        }
        if (item is ArrayItem array)
        {
            var members = ArrayFunctionSet.ArrayToSequence.ToSequence(array).Iterate();
            BuiltInRuleSetHelper.ApplyTemplatesTo(this, members, parameters, tunnelParams, output, context, locationId);
        }
        else if (item is AtomicValue)
        {
            output.Characters(item.UnicodeStringValue, locationId, ReceiverOption.None);
        }
        // Do nothing with a function item or a map.
    }

    /// <inheritdoc/>
    public string Name => "text-only";

    /// <inheritdoc/>
    public IReadOnlyList<BuiltInRules> GetActionForParentNodes(int nodeKind) => [BuiltInRules.ApplyTemplatesToChildren];
}
