// Ported from net/sf/saxon/expr/instruct/ApplyNextMatchingTemplate.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;

namespace Sagain.Expr.Instruct;

/// <summary>What <c>xsl:next-match</c> and <c>xsl:apply-imports</c> have in common: they
/// apply another template rule to the context item, passing parameters.</summary>
internal abstract class ApplyNextMatchingTemplate : Instruction, ITemplateCall
{
    /// <summary>Creates the instruction.</summary>
    protected ApplyNextMatchingTemplate()
    {
    }

    /// <inheritdoc/>
    public override int GetImplementationMethod() => base.GetImplementationMethod() | WatchMethod;

    /// <inheritdoc/>
    public IReadOnlyList<WithParam>? ActualParams { get; set; } = WithParam.EmptyArray;

    /// <inheritdoc/>
    public IReadOnlyList<WithParam>? TunnelParams { get; set; } = WithParam.EmptyArray;

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands()
    {
        var operands = new List<Operand>();
        WithParam.GatherOperands(ActualParams, operands);
        WithParam.GatherOperands(TunnelParams, operands);
        return operands;
    }

    /// <inheritdoc/>
    public override Expression Simplify()
    {
        WithParam.Simplify(ActualParams);
        WithParam.Simplify(TunnelParams);
        return this;
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        WithParam.TypeCheck(ActualParams, visitor, contextInfo);
        WithParam.TypeCheck(TunnelParams, visitor, contextInfo);
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        WithParam.Optimize(visitor, ActualParams, contextInfo);
        WithParam.Optimize(visitor, TunnelParams, contextInfo);
        return this;
    }

    /// <inheritdoc/>
    public override int IntrinsicDependencies => StaticProperty.DependsOnContextItem;

    /// <inheritdoc/>
    public sealed override bool MayCreateNewNodes => true;

    /// <summary>Applies a template rule to the context item, as <c>xsl:next-match</c> and
    /// <c>xsl:apply-imports</c> do once they have chosen it (new in the port: the Java repeats
    /// this in each).</summary>
    /// <param name="rule">The rule.</param>
    /// <param name="modeComponent">The current mode.</param>
    /// <param name="parameters">The parameters.</param>
    /// <param name="tunnels">The tunnel parameters.</param>
    /// <param name="output">The destination.</param>
    /// <param name="context">The dynamic context.</param>
    /// <param name="instName">The instruction's name, for a mode with <c>saxon:trace</c>.</param>
    /// <param name="currentItem">The context item, for a mode with <c>saxon:trace</c>.</param>
    private protected void ApplyRule(Trans.Rules.Rule rule, Component.M modeComponent, ParameterSet? parameters,
        ParameterSet? tunnels, Event.IOutputter output, IXPathContext context, string instName, Om.IItem currentItem)
    {
        var nh = (TemplateRule)rule.Action;
        nh.Initialize();
        var c2 = context.NewContext();
        c2.Origin = this;
        c2.OpenStackFrame(nh.StackFrameMap ?? SlotManager.Empty);
        c2.SetLocalParameters(parameters);
        c2.SetTunnelParameters(tunnels);
        c2.SetCurrentTemplateRule(rule);
        c2.SetCurrentComponent(modeComponent); // needed where the instruction is in a named template
        c2.SetCurrentMergeGroupIterator(null);
        if (modeComponent.Mode.IsModeTracing)
        {
            var tracer = ((Trans.XsltController)context.Controller!).TemplateRuleTraceListener!;
            tracer.Enter(instName, Location, currentItem, nh);
            nh.Apply(output, c2);
            tracer.Leave();
        }
        else
        {
            nh.Apply(output, c2);
        }
    }
}
