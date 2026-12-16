// Ported from net/sf/saxon/expr/instruct/ApplyTemplates.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Trans.Rules;
using Sagain.Tree.Iter;
using Sagain.Tree.Util;
using Sagain.Type;

namespace Sagain.Expr.Instruct;

/// <summary>
/// An <c>xsl:apply-templates</c> instruction: applies the template rules of a mode to each item
/// of a sequence.
/// </summary>
/// <remarks>
/// Not ported: streaming. In a tail position the instruction returns a tail call
/// (<c>ApplyTemplatesPackage</c>) for the caller to make. The Java catches a stack overflow to
/// report deep recursion as SXLM0001; .NET can't catch one.
/// </remarks>
internal class ApplyTemplates : Instruction, ITemplateCall, IComponentInvocation
{
    private readonly Operand _selectOp;
    private Operand? _separatorOp;

    /// <summary>Creates the instruction.</summary>
    /// <param name="select">The items to process.</param>
    /// <param name="useCurrentMode">Whether to use the current mode (<c>mode="#current"</c>).</param>
    /// <param name="useTailRecursion">
    /// Whether the instruction is in a tail position, so that it returns a tail call for the caller to make.
    /// </param>
    /// <param name="implicitSelect">Whether the <c>select</c> attribute was omitted (meaning <c>child::node()</c>).</param>
    /// <param name="inStreamableConstruct">Whether it's in a streamable construct.</param>
    /// <param name="mode">The mode, unless <paramref name="useCurrentMode"/> is true.</param>
    /// <param name="ruleManager">The rule manager.</param>
    public ApplyTemplates(Expression select, bool useCurrentMode, bool useTailRecursion, bool implicitSelect,
        bool inStreamableConstruct, Mode? mode, RuleManager? ruleManager)
    {
        _selectOp = new Operand(this, select, OperandRole.SingleAtomic);
        UsesCurrentMode = useCurrentMode;
        UseTailRecursion = useTailRecursion;
        Mode = mode;
        AdoptChildExpression(select);
        IsImplicitSelect = implicitSelect;
        InStreamableConstruct = inStreamableConstruct;
        RuleManager = ruleManager;
    }

    /// <summary>The expression for the items to process.</summary>
    public Expression Select
    {
        get => _selectOp.ChildExpression;
        set => _selectOp.ChildExpression = value;
    }

    /// <summary>The expression for the items to process.</summary>
    public Expression SelectExpression => Select;

    /// <summary>The expression for the separator written between the results for each item, or null.</summary>
    public Expression? SeparatorExpression
    {
        get => _separatorOp?.ChildExpression;
        set => _separatorOp = value is null ? null : new Operand(this, value, OperandRole.SingleAtomic);
    }

    /// <inheritdoc/>
    public IReadOnlyList<WithParam>? ActualParams { get; set; }

    /// <inheritdoc/>
    public IReadOnlyList<WithParam>? TunnelParams { get; set; }

    /// <summary>Whether the mode is the current mode (<c>mode="#current"</c>).</summary>
    public bool UsesCurrentMode { get; }

    /// <summary>Whether the instruction is in a tail position.</summary>
    public bool UseTailRecursion { get; }

    /// <summary>Whether the <c>select</c> attribute was omitted.</summary>
    public bool IsImplicitSelect { get; }

    /// <summary>Whether the instruction is in a streamable construct.</summary>
    public bool InStreamableConstruct { get; }

    /// <summary>The mode, or null if it's the current mode.</summary>
    public Mode? Mode { get; set; }

    /// <summary>The rule manager.</summary>
    public RuleManager? RuleManager { get; private set; }

    /// <inheritdoc/>
    public int BindingSlot { get; set; } = -1;

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands()
    {
        var operands = new List<Operand> { _selectOp };
        if (_separatorOp is not null)
        {
            operands.Add(_separatorOp);
        }
        WithParam.GatherOperands(ActualParams, operands);
        WithParam.GatherOperands(TunnelParams, operands);
        return operands;
    }

    /// <inheritdoc/>
    public override int InstructionNameCode => StandardNames.XslApplyTemplates;

    /// <inheritdoc/>
    public override int GetImplementationMethod() => base.GetImplementationMethod() | WatchMethod;

    /// <inheritdoc/>
    public override Expression Simplify()
    {
        WithParam.Simplify(ActualParams);
        WithParam.Simplify(TunnelParams);
        Select = Select.Simplify();
        return this;
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        WithParam.TypeCheck(ActualParams, visitor, contextInfo);
        WithParam.TypeCheck(TunnelParams, visitor, contextInfo);
        try
        {
            _selectOp.TypeCheck(visitor, contextInfo);
        }
        catch (XPathException e) when (IsImplicitSelect && e.HasErrorCode("XPTY0020", "XPTY0019"))
        {
            throw new XPathException("Cannot apply-templates to child nodes when the context item is an atomic value")
                .WithErrorCode("XTTE0510").AsTypeError();
        }
        catch (XPathException e) when (IsImplicitSelect && e.HasErrorCode("XPDY0002"))
        {
            throw new XPathException("Cannot apply-templates to child nodes when the context item is absent")
                .WithErrorCode("XTTE0510").AsTypeError();
        }
        AdoptChildExpression(Select);
        return Literal.IsEmptySequence(Select) ? Select : this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        WithParam.Optimize(visitor, ActualParams, contextInfo);
        WithParam.Optimize(visitor, TunnelParams, contextInfo);
        _selectOp.TypeCheck(visitor, contextInfo); // More info available second time around
        _selectOp.Optimize(visitor, contextInfo);
        return Literal.IsEmptySequence(Select) ? Select : this;
    }

    /// <inheritdoc/>
    public override int IntrinsicDependencies =>
        base.IntrinsicDependencies | (UsesCurrentMode ? StaticProperty.DependsOnCurrentItem : 0);

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var a2 = new ApplyTemplates(Select.Copy(rebindings), UsesCurrentMode, UseTailRecursion, IsImplicitSelect,
            InStreamableConstruct, Mode, RuleManager);
        a2.ActualParams = WithParam.Copy(a2, ActualParams, rebindings);
        a2.TunnelParams = WithParam.Copy(a2, TunnelParams, rebindings);
        ExpressionTool.CopyLocationInfo(this, a2);
        if (SeparatorExpression is not null)
        {
            a2.SeparatorExpression = SeparatorExpression.Copy(rebindings);
        }
        return a2;
    }

    /// <inheritdoc/>
    public sealed override bool MayCreateNewNodes => true;

    /// <summary>The component of the mode to use.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The mode's component.</returns>
    public Component.M GetTargetMode(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (UsesCurrentMode)
        {
            return context.CurrentMode ?? throw new InvalidOperationException("No current mode");
        }
        if (BindingSlot >= 0)
        {
            var target = context.GetTargetComponent(BindingSlot);
            if (target is not Component.M targetMode)
            {
                throw new InvalidOperationException("In apply-templates at " + Location.SystemId + "#" + Location.LineNumber +
                    " target component for slot " + BindingSlot + " is " + target?.Actor.SymbolicName);
            }
            if (targetMode.Visibility == Visibility.Abstract)
            {
                throw new InvalidOperationException("Modes cannot be abstract");
            }
            return targetMode;
        }
        return (Mode ?? throw new InvalidOperationException("No mode")).DeclaringComponent
            ?? throw new InvalidOperationException("The mode has no component");
    }

    /// <inheritdoc/>
    public Component? FixedTarget => Mode?.DeclaringComponent;

    /// <inheritdoc/>
    public SymbolicName SymbolicName => Mode?.SymbolicName!;

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new ApplyTemplatesElaborator();

    /// <summary>Elaborates <c>xsl:apply-templates</c>: a push function.</summary>
    public class ApplyTemplatesElaborator : PushElaborator
    {
        private static Orphan MakeSeparator(UnicodeStringEvaluator sep, IXPathContext context)
        {
            var sepValue = sep(context);
            var orphan = new Orphan(context.Configuration);
            orphan.SetNodeKind((short)SaxonType.Text);
            orphan.SetStringValue(sepValue!);
            return orphan;
        }

        /// <inheritdoc/>
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (ApplyTemplates)Expression;
            var sep = expr.SeparatorExpression?.MakeElaborator().ElaborateForUnicodeString(true);
            if (expr.UseTailRecursion)
            {
                var lazySelect = expr.Select.MakeElaborator().Lazily(false, false);
                return (output, context) =>
                {
                    var targetMode = expr.GetTargetMode(context);
                    INodeInfo? separator = sep is null ? null : MakeSeparator(sep, context);
                    var parameters = AssembleParams(context, expr.ActualParams);
                    var tunnels = AssembleTunnelParams(context, expr.TunnelParams);
                    var context2 = context.NewContext();
                    context2.Origin = expr;
                    // Allow the caller's context object to be garbage-collected (only affects diagnostics)
                    context2.Caller = context.Caller;
                    return new ApplyTemplatesPackage(
                        lazySelect.Evaluate(context), targetMode, parameters, tunnels, separator, output, context2, expr.Location);
                };
            }
            var select = expr.Select.MakeElaborator().ElaborateForPull();
            return (output, context) =>
            {
                var targetMode = expr.GetTargetMode(context);
                var thisMode = targetMode.Mode;
                INodeInfo? separator = sep is null ? null : MakeSeparator(sep, context);
                var iter = select(context);
                if (iter is EmptyIterator)
                {
                    return null;
                }
                var parameters = AssembleParams(context, expr.ActualParams);
                var tunnels = AssembleTunnelParams(context, expr.TunnelParams);
                var c2 = context.NewContext();
                c2.TrackFocus(iter);
                c2.SetCurrentMode(targetMode);
                c2.Origin = expr;
                c2.SetCurrentComponent(targetMode);
                var pipe = output.PipelineConfiguration;
                pipe.XPathContext = c2;
                DispatchTailCall(thisMode.ApplyTemplates(parameters, tunnels, separator, output, c2, expr.Location));
                pipe.XPathContext = context;
                return null;
            };
        }
    }

    /// <summary>
    /// An <c>xsl:apply-templates</c> in a tail position, not yet made: the selected items, the
    /// mode, the parameters and the context, so that the caller can make the call from lower down
    /// the stack, and a tail-recursive template runs in a fixed amount of stack.
    /// </summary>
    private sealed class ApplyTemplatesPackage : ITailCall
    {
        private readonly ISequence _selectedItems;
        private readonly Component.M _targetMode;
        private readonly ParameterSet? _params;
        private readonly ParameterSet? _tunnelParams;
        private readonly INodeInfo? _separator;
        private readonly XPathContextMajor _evaluationContext;
        private readonly Event.IOutputter _output;
        private readonly Sagain.Api.ILocation _locationId;

        public ApplyTemplatesPackage(ISequence selectedItems, Component.M targetMode, ParameterSet? parameters,
            ParameterSet? tunnelParams, INodeInfo? separator, Event.IOutputter output, XPathContextMajor context,
            Sagain.Api.ILocation locationId)
        {
            _selectedItems = selectedItems;
            _targetMode = targetMode;
            _params = parameters;
            _tunnelParams = tunnelParams;
            _separator = separator;
            _output = output;
            _evaluationContext = context;
            _locationId = locationId;
        }

        public ITailCall? ProcessLeavingTail()
        {
            _evaluationContext.TrackFocus(_selectedItems.Iterate());
            _evaluationContext.SetCurrentMode(_targetMode);
            _evaluationContext.SetCurrentComponent(_targetMode);
            return _targetMode.Mode.ApplyTemplates(_params, _tunnelParams, _separator, _output, _evaluationContext, _locationId);
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("applyT", this);
        if (Mode is not null && !Mode.IsUnnamedMode)
        {
            output.EmitAttribute("mode", Mode.ModeName);
        }
        var flags = "";
        if (UsesCurrentMode)
        {
            flags = "c";
        }
        if (UseTailRecursion)
        {
            flags += "t";
        }
        if (IsImplicitSelect)
        {
            flags += "i";
        }
        if (flags.Length != 0)
        {
            output.EmitAttribute("flags", flags);
        }
        output.EmitAttribute("bSlot", BindingSlot);
        output.SetChildRole("select");
        Select.Export(output);
        if (SeparatorExpression is not null)
        {
            output.SetChildRole("separator");
            SeparatorExpression.Export(output);
        }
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
