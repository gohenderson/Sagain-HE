// Ported from net/sf/saxon/trace/XQueryTraceListener.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Flwor;
using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Query;
using Sagain.Trans;

namespace Sagain.Trace;

/// <summary>
/// The trace listener for XQuery (the command line's <c>-T</c>): writes an element for each
/// function, global variable, constructor, let expression and FLWOR clause entered.
/// </summary>
internal class XQueryTraceListener : AbstractTraceListener
{
    /// <inheritdoc/>
    protected override string GetOpeningAttributes() => "";

    /// <inheritdoc/>
    protected override string Tag(ITraceable info)
    {
        if (info is ITraceableComponent)
        {
            return info switch
            {
                GlobalVariable => "variable",
                UserFunction => "function",
                XQueryExpression => "query",
                _ => "misc",
            };
        }
        if (info is Functions.Trace)
        {
            return "fn:trace";
        }
        if (info is ClauseInfo ci)
        {
            return Clause.KeyName(ci.Clause.ClauseKey).ToUpperInvariant();
        }
        if (info is Expression exp)
        {
            var s = exp.ExpressionName;
            if (s.StartsWith("xsl:", StringComparison.Ordinal))
            {
                s = s.Substring(4);
            }
            return s switch
            {
                "value-of" => "text",
                "LRE" => "element",
                "ATTR" => "attribute",
                _ => s,
            };
        }
        // The Java returns null, which writes "<null"
        return "null";
    }

    /// <inheritdoc/>
    public override void StartRuleSearch()
    {
    }

    /// <inheritdoc/>
    public override void EndRuleSearch(object rule, Mode mode, IItem item)
    {
    }
}
