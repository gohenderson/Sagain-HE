// Ported from net/sf/saxon/trace/XSLTTraceListener.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Lib;
using Sagain.Om;

namespace Sagain.Trace;

/// <summary>
/// The trace listener for XSLT (the command line's <c>-T</c>): writes an element for each
/// template, function, global variable and instruction entered, and each item processed.
/// </summary>
internal class XsltTraceListener : AbstractTraceListener
{
    /// <inheritdoc/>
    protected override bool IsApplicable(ITraceable info)
    {
        if (!base.IsApplicable(info))
        {
            return false;
        }
        if (Level(info) == TraceLevel.Low)
        {
            return Detail != TraceLevel.None;
        }
        if (Detail == TraceLevel.High)
        {
            return true;
        }
        if (info is Expression exp)
        {
            return XsltTraceCodeInjector.IsTraceableExpression(exp);
        }
        return false;
    }

    /// <inheritdoc/>
    protected override string GetOpeningAttributes() => "xmlns:xsl=\"" + NamespaceConstant.Xslt + '"';

    /// <inheritdoc/>
    protected override string Tag(ITraceable info) => TagName(info);

    /// <summary>The element name for a construct in an XSLT trace.</summary>
    /// <param name="info">The construct.</param>
    public static string TagName(ITraceable info) => info switch
    {
        FixedElement => "LRE",
        FixedAttribute => "ATTR",
        LetExpression => "xsl:variable",
        Expression expr when expr.IsCallOn<Functions.Trace>() => "fn-trace",
        SystemFunctionCall => "call",
        Expression expr => expr.ExpressionName,
        UserFunction => "xsl:function",
        TemplateRule => "xsl:template",
        NamedTemplate => "xsl:template",
        GlobalParam => "xsl:param",
        GlobalVariable => "xsl:variable",
        Functions.Trace => "fn-trace",
        _ => "misc",
    };
}
