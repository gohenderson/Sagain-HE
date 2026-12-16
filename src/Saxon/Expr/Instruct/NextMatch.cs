// Ported from net/sf/saxon/expr/instruct/NextMatch.java (Saxon-HE 13.1).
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

/// <summary>An <c>xsl:next-match</c> instruction: applies the next template rule, in rank order,
/// that matches the context item.</summary>
/// <remarks>Not ported: tracing and streaming.</remarks>
internal class NextMatch : ApplyNextMatchingTemplate
{
    /// <summary>Creates the instruction.</summary>
    /// <param name="useTailRecursion">
    /// Whether it's in a tail position, so that it returns a tail call for the caller to make.
    /// </param>
    public NextMatch(bool useTailRecursion)
    {
        UseTailRecursion = useTailRecursion;
    }

    /// <summary>Whether the instruction is in a tail position.</summary>
    public bool UseTailRecursion { get; }

    /// <inheritdoc/>
    public override int InstructionNameCode => StandardNames.XslNextMatch;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var nm2 = new NextMatch(UseTailRecursion);
        nm2.ActualParams = WithParam.Copy(nm2, ActualParams, rebindings);
        nm2.TunnelParams = WithParam.Copy(nm2, TunnelParams, rebindings);
        ExpressionTool.CopyLocationInfo(this, nm2);
        return nm2;
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new NextMatchElaborator();

    private sealed class NextMatchElaborator : PushElaborator
    {
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (NextMatch)Expression;
            var loc = expr.Location;
            return (output, context) =>
            {
                var parameters = AssembleParams(context, expr.ActualParams);
                var tunnels = AssembleTunnelParams(context, expr.TunnelParams);
                var currentRule = context.CurrentTemplateRule
                    ?? throw new XPathException("There is no current template rule", "XTDE0560")
                        .WithXPathContext(context).WithLocation(loc);
                var modeComponent = context.CurrentMode ?? throw new InvalidOperationException("Current mode is null");
                var mode = modeComponent.Mode;
                var currentItem = context.CurrentIterator!.Current!;
                var c1 = context.NewContext();
                c1.SetCurrentMode(modeComponent);
                c1.Origin = expr;
                c1.SetCurrentComponent(modeComponent);
                output.PipelineConfiguration.XPathContext = c1;
                Trans.Rules.Rule? rule;
                try
                {
                    rule = mode.GetNextMatchRule(currentItem, currentRule, c1);
                }
                catch (XPathException e) when (StackGuard.PassOn(e.WithLocation(loc)))
                {
                    throw;
                }
                if (rule is null)
                {
                    // use the default action for the item
                    mode.BuiltInRuleSet.Process(currentItem, parameters, tunnels, output, context, loc);
                }
                else if (expr.UseTailRecursion)
                {
                    // clear all the local variables: they are no longer needed
                    Array.Clear(context.StackFrame.Slots, 0, context.StackFrame.Slots.Length);
                    context.MajorContext.SetCurrentComponent(modeComponent); // bug 2818
                    return new NextMatchPackage(expr, rule, parameters, tunnels, output, context);
                }
                else
                {
                    expr.ApplyRule(rule, modeComponent, parameters, tunnels, output, context, "next-match", currentItem);
                }
                return null;
            };
        }
    }

    /// <summary>
    /// An <c>xsl:next-match</c> in a tail position, not yet made: the rule, parameters and context,
    /// so that the caller can make the call from lower down the stack.
    /// </summary>
    private sealed class NextMatchPackage : ITailCall
    {
        private readonly NextMatch _instruction;
        private readonly Trans.Rules.Rule _rule;
        private readonly ParameterSet? _params;
        private readonly ParameterSet? _tunnelParams;
        private readonly Event.IOutputter _output;
        private readonly IXPathContext _evaluationContext;

        public NextMatchPackage(NextMatch instruction, Trans.Rules.Rule rule, ParameterSet? parameters,
            ParameterSet? tunnelParams, Event.IOutputter output, IXPathContext evaluationContext)
        {
            _instruction = instruction;
            _rule = rule;
            _params = parameters;
            _tunnelParams = tunnelParams;
            _output = output;
            _evaluationContext = evaluationContext;
        }

        public ITailCall? ProcessLeavingTail()
        {
            var nh = (TemplateRule)_rule.Action;
            nh.Initialize();
            var c2 = _evaluationContext.NewContext();
            c2.Origin = _instruction;
            c2.SetLocalParameters(_params);
            c2.SetTunnelParameters(_tunnelParams);
            c2.OpenStackFrame(nh.StackFrameMap ?? SlotManager.Empty);
            c2.SetCurrentTemplateRule(_rule);
            c2.SetCurrentComponent(_evaluationContext.CurrentComponent);
            c2.SetCurrentMergeGroupIterator(null);
            var mode = _evaluationContext.CurrentMode!.Mode;
            if (mode.IsModeTracing)
            {
                var tracer = ((XsltController)_evaluationContext.Controller!).TemplateRuleTraceListener!;
                tracer.Enter("next-match", _instruction.Location, _evaluationContext.ContextItem!, nh);
                var tc = nh.ApplyLeavingTail(_output, c2);
                tracer.Leave();
                return tc;
            }
            return nh.ApplyLeavingTail(_output, c2);
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("nextMatch", this);
        output.EmitAttribute("flags", UseTailRecursion ? "t" : "i");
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
