// Ported from net/sf/saxon/trace/TemplateRuleTraceListener.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using System.Text;
using Sagain.Api;
using Sagain.Expr.Instruct;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Trace;

/// <summary>
/// Reports which template rule handles each item in a mode declared with
/// <c>saxon:trace="yes"</c>: one line for each <c>xsl:apply-templates</c>,
/// <c>xsl:apply-imports</c> or <c>xsl:next-match</c>, indented by depth.
/// </summary>
/// <param name="logger">Where the lines go.</param>
internal class TemplateRuleTraceListener(Logger logger)
{
    private int _depth;

    /// <summary>Reports a template rule chosen for an item.</summary>
    /// <param name="instName">The instruction: "apply-templates", "apply-imports" or "next-match".</param>
    /// <param name="instLoc">Where the instruction is.</param>
    /// <param name="item">The item.</param>
    /// <param name="rule">The template rule, or null for the built-in rule.</param>
    public void Enter(string instName, ILocation instLoc, IItem item, TemplateRule? rule)
    {
        if (item is null)
        {
            throw new ArgumentNullException(nameof(item));
        }
        var builder = new StringBuilder();
        for (var i = 0; i < _depth; i++)
        {
            builder.Append(' ');
        }
        _depth++;
        builder.Append(instName).Append(" at ").Append(Err.Show(instLoc));
        builder.Append(" to ").Append(item.ToShortString());
        if (item is INodeInfo node && node.LineNumber != -1)
        {
            builder.Append(" at ").Append(Err.AbbreviateUri(node.BaseUri))
                .Append('#').Append(node.LineNumber);
        }
        builder.Append(" using ");
        if (rule is null)
        {
            builder.Append("built-in rule");
        }
        else
        {
            builder.Append("rule at ").Append(Err.Show(rule));
        }
        var message = builder.ToString().Replace(" .../", " ");
        logger.LogInfo(message);
    }

    /// <summary>Ends the report of a template rule: the next is indented less.</summary>
    public void Leave() => _depth--;
}
