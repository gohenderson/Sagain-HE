// Ported from net/sf/saxon/expr/instruct/ApplyImports.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;

namespace Sagain.Expr.Instruct;

/// <summary>An <c>xsl:apply-imports</c> instruction: applies the best template rule for the
/// context item from the modules that the current rule's module imports.</summary>
/// <remarks>Not ported: tracing and streaming.</remarks>
internal class ApplyImports : ApplyNextMatchingTemplate
{
    /// <summary>Creates the instruction.</summary>
    public ApplyImports()
    {
    }

    /// <inheritdoc/>
    public override int InstructionNameCode => StandardNames.XslApplyImports;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var ai2 = new ApplyImports();
        ai2.ActualParams = WithParam.Copy(ai2, ActualParams, rebindings);
        ai2.TunnelParams = WithParam.Copy(ai2, TunnelParams, rebindings);
        ExpressionTool.CopyLocationInfo(this, ai2);
        return ai2;
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new ApplyImportsElaborator();

    private sealed class ApplyImportsElaborator : PushElaborator
    {
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (ApplyImports)Expression;
            var loc = expr.Location;
            return (output, context) =>
            {
                var parameters = AssembleParams(context, expr.ActualParams);
                var tunnels = AssembleTunnelParams(context, expr.TunnelParams);
                var currentTemplateRule = context.CurrentTemplateRule
                    ?? throw new XPathException("There is no current template rule")
                        .WithXPathContext(context).WithErrorCode("XTDE0560").WithLocation(loc);
                var min = currentTemplateRule.MinImportPrecedence;
                var max = currentTemplateRule.Precedence - 1;
                var modeComponent = context.CurrentMode ?? throw new InvalidOperationException("Current mode is null");
                var currentItem = context.CurrentIterator!.Current!;
                var mode = modeComponent.Mode;
                var rule = mode.GetRule(currentItem, min, max, context);
                if (rule is null)
                {
                    // use the default action for the item
                    mode.BuiltInRuleSet.Process(currentItem, parameters, tunnels, output, context, loc);
                }
                else
                {
                    expr.ApplyRule(rule, modeComponent, parameters, tunnels, output, context, "apply-imports", currentItem);
                }
                return null;
            };
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("applyImports", this);
        output.EmitAttribute("flags", "i"); // used to mean "allow any item", that is non-nodes
        if (ActualParams is { Count: > 0 })
        {
            WithParam.ExportParameters(ActualParams, output, false);
        }
        if (TunnelParams is { Count: > 0 })
        {
            WithParam.ExportParameters(TunnelParams, output, true);
        }
        output.EndElement();
    }
}
