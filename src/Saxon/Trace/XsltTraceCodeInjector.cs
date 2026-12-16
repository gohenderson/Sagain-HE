// Ported from net/sf/saxon/trace/XSLTTraceCodeInjector.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Tree;

namespace Sagain.Trace;

/// <summary>The code injector for XSLT: traces instructions and the expressions written in the stylesheet.</summary>
internal class XsltTraceCodeInjector : TraceCodeInjector
{
    /// <inheritdoc/>
    protected override bool IsApplicable(Expression exp)
    {
        if (TraceLevel == Trace.TraceLevel.High)
        {
            return exp is not (TraceExpression or OnEmptyExpr or OnNonEmptyExpr);
        }
        return IsTraceableExpression(exp);
    }

    /// <summary>
    /// Whether an expression is worth tracing: an instruction, a call on <c>fn:transform</c>, or
    /// an expression that is a whole attribute or has a line of its own.
    /// </summary>
    /// <param name="exp">The expression.</param>
    public static bool IsTraceableExpression(Expression exp)
    {
        if (exp is null)
        {
            throw new ArgumentNullException(nameof(exp));
        }
        if (Literal.IsEmptySequence(exp))
        {
            return false;
        }
        if (exp is OnEmptyExpr or OnNonEmptyExpr)
        {
            return false;
        }
        var parent = exp.ParentExpression;
        if (parent is TraceExpression)
        {
            parent = parent.ParentExpression;
        }
        if (exp.IsCallOn<TransformFn>())
        {
            return true;
        }
        if (exp.IsInstruction)
        {
            return true;
        }
        if (parent is not null && parent.Location is XPathParser.NestedLocation)
        {
            return false;
        }
        var loc = exp.Location;
        if (loc is XPathParser.NestedLocation nested)
        {
            loc = nested.ContainingLocation;
        }
        if (loc is AttributeLocation attLoc)
        {
            var elementName = attLoc.ElementName!;
            return elementName.HasUri(NamespaceUri.Xslt) && elementName.LocalPart == "sequence";
        }
        return loc is not null
               && loc.LineNumber != -1
               && !(parent is not null && ReferenceEquals(loc, parent.Location)
                    && parent is not (Block or ComponentTracer or ItemChecker or CardinalityChecker));
    }
}
