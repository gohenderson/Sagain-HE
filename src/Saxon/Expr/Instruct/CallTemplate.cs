// Ported from net/sf/saxon/expr/instruct/CallTemplate.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Expr.Instruct;

/// <summary>An <c>xsl:call-template</c> instruction: calls a named template.</summary>
/// <remarks>Not ported: streaming. In a tail position the instruction returns a
/// tail call (<see cref="CallTemplatePackage"/>) for the caller to make. Where the Java catches a
/// <c>StackOverflowError</c> to raise SXLM0001, .NET can't catch a stack overflow, so a call that
/// isn't a tail call checks there is stack left before calling, and raises SXLM0001 when there
/// isn't.</remarks>
internal class CallTemplate : Instruction, ITemplateCall, IComponentInvocation
{
    private IReadOnlyList<WithParam> _actualParams = WithParam.EmptyArray;
    private IReadOnlyList<WithParam> _tunnelParams = WithParam.EmptyArray;
    private readonly bool _isWithinDeclaredStreamableConstruct;

    /// <summary>Creates the instruction.</summary>
    /// <param name="template">The called template.</param>
    /// <param name="calledTemplateName">Its name.</param>
    /// <param name="useTailRecursion">
    /// Whether the call is in a tail position, so that it returns a tail call for the caller to make.
    /// </param>
    /// <param name="inStreamable">Whether the call is in a declared streamable construct.</param>
    public CallTemplate(NamedTemplate? template, StructuredQName calledTemplateName, bool useTailRecursion, bool inStreamable)
    {
        TargetTemplate = template;
        CalledTemplateName = calledTemplateName;
        UsesTailRecursion = useTailRecursion;
        _isWithinDeclaredStreamableConstruct = inStreamable;
    }

    /// <summary>Sets the parameters passed.</summary>
    /// <param name="actualParams">The parameters.</param>
    /// <param name="tunnelParams">The tunnel parameters.</param>
    public void SetActualParameters(IReadOnlyList<WithParam> actualParams, IReadOnlyList<WithParam> tunnelParams)
    {
        _actualParams = actualParams ?? throw new ArgumentNullException(nameof(actualParams));
        _tunnelParams = tunnelParams ?? throw new ArgumentNullException(nameof(tunnelParams));
        foreach (var actualParam in actualParams)
        {
            AdoptChildExpression(actualParam.SelectExpression);
        }
        foreach (var tunnelParam in tunnelParams)
        {
            AdoptChildExpression(tunnelParam.SelectExpression);
        }
    }

    /// <summary>The name of the called template.</summary>
    public StructuredQName CalledTemplateName { get; }

    /// <inheritdoc/>
    public SymbolicName SymbolicName => new(StandardNames.XslTemplate, CalledTemplateName);

    /// <summary>The component of the called template.</summary>
    public Component Target => (TargetTemplate ?? throw new InvalidOperationException("No target template"))
        .DeclaringComponent ?? throw new InvalidOperationException("The template has no component");

    /// <inheritdoc/>
    /// <remarks>Fixed only if the template is private or final.</remarks>
    public Component? FixedTarget
    {
        get
        {
            var c = Target;
            return c.Visibility is Visibility.Private or Visibility.Final ? c : null;
        }
    }

    /// <inheritdoc/>
    public IReadOnlyList<WithParam>? ActualParams => _actualParams;

    /// <inheritdoc/>
    public IReadOnlyList<WithParam>? TunnelParams => _tunnelParams;

    /// <summary>The called template.</summary>
    public NamedTemplate? TargetTemplate { get; set; }

    /// <summary>The name of the template called, for traces.</summary>
    public override StructuredQName? ObjectName => TargetTemplate?.TemplateName;

    /// <summary>Whether the call is in a tail position.</summary>
    public bool UsesTailRecursion { get; set; }

    /// <inheritdoc/>
    public override int InstructionNameCode => StandardNames.XslCallTemplate;

    /// <inheritdoc/>
    public int BindingSlot { get; set; } = -1;

    /// <inheritdoc/>
    public override Expression Simplify()
    {
        WithParam.Simplify(_actualParams);
        WithParam.Simplify(_tunnelParams);
        return this;
    }

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        WithParam.TypeCheck(_actualParams, visitor, contextInfo);
        WithParam.TypeCheck(_tunnelParams, visitor, contextInfo);
        var backwards = visitor.StaticContext.IsInBackwardsCompatibleMode;
        var tc = visitor.Configuration.GetTypeChecker(backwards);
        for (var p = 0; p < _actualParams.Count; p++)
        {
            var wp = _actualParams[p];
            var lp = TargetTemplate?.GetLocalParamInfo(wp.VariableQName);
            if (lp is not null)
            {
                var pos = p;
                var select = tc.StaticTypeCheck(wp.SelectExpression, lp.RequiredType,
                    () => new RoleDiagnostic(RoleDiagnostic.Param, wp.VariableQName.DisplayName, pos, "XTTE0590"), visitor);
                wp.SetSelectExpression(this, select);
                wp.IsTypeChecked = true;
            }
        }
        return this;
    }

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo)
    {
        WithParam.Optimize(visitor, _actualParams, contextInfo);
        WithParam.Optimize(visitor, _tunnelParams, contextInfo);
        return this;
    }

    /// <inheritdoc/>
    protected override int ComputeCardinality() =>
        TargetTemplate is null ? StaticProperty.AllowsZeroOrMore : TargetTemplate.RequiredType.Cardinality;

    /// <inheritdoc/>
    public override IItemType ItemType =>
        TargetTemplate is null ? AnyItemType.Instance : TargetTemplate.RequiredType.PrimaryType;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var ct = new CallTemplate(TargetTemplate, CalledTemplateName, UsesTailRecursion, _isWithinDeclaredStreamableConstruct);
        ExpressionTool.CopyLocationInfo(this, ct);
        ct._actualParams = WithParam.Copy(ct, _actualParams, rebindings)!;
        ct._tunnelParams = WithParam.Copy(ct, _tunnelParams, rebindings)!;
        return ct;
    }

    /// <inheritdoc/>
    public override int IntrinsicDependencies => StaticProperty.DependsOnXsltContext | StaticProperty.DependsOnFocus;

    /// <inheritdoc/>
    public sealed override bool MayCreateNewNodes => true;

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands()
    {
        var list = new List<Operand>(10);
        WithParam.GatherOperands(_actualParams, list);
        WithParam.GatherOperands(_tunnelParams, list);
        return list;
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        var buff = new System.Text.StringBuilder(64);
        buff.Append("CallTemplate#");
        if (TargetTemplate?.TemplateName is { } name)
        {
            buff.Append(name.DisplayName);
        }
        var first = true;
        foreach (var p in _actualParams)
        {
            buff.Append(first ? "(" : ", ");
            buff.Append(p.VariableQName.DisplayName);
            buff.Append('=');
            buff.Append(p.SelectExpression);
            first = false;
        }
        if (!first)
        {
            buff.Append(')');
        }
        return buff.ToString();
    }

    /// <inheritdoc/>
    public override string ToShortString() => "CallTemplate#" + TargetTemplate?.TemplateName.DisplayName;

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new CallTemplateElaborator();

    /// <summary>Elaborates <c>xsl:call-template</c>: a push function.</summary>
    public class CallTemplateElaborator : PushElaborator
    {
        /// <inheritdoc/>
        public override PushEvaluator ElaborateForPush()
        {
            var expr = (CallTemplate)Expression;
            var bindingSlot = expr.BindingSlot;
            if (expr.UsesTailRecursion)
            {
                return (output, context) =>
                {
                    var targetComponent = bindingSlot >= 0 ? context.GetTargetComponent(bindingSlot) : expr.FixedTarget;
                    if (targetComponent is null)
                    {
                        throw new XPathException("Internal Saxon error: No binding available for call-template instruction",
                            "SXPK0001", expr.Location);
                    }
                    if (targetComponent.IsHiddenAbstractComponent)
                    {
                        throw new XPathException("Cannot call an abstract template (" +
                            expr.CalledTemplateName.DisplayName + ") with no implementation", "XTDE3052", expr.Location);
                    }
                    // Don't call the template: return a package for the caller to call it from
                    // lower down the stack.
                    var parameters = AssembleParams(context, expr._actualParams) ?? ParameterSet.Empty; // bug 490967
                    var tunnels = AssembleTunnelParams(context, expr._tunnelParams);
                    // clear all the local variables: they are no longer needed
                    Array.Clear(context.StackFrame.Slots, 0, context.StackFrame.Slots.Length);
                    return new CallTemplatePackage(targetComponent, parameters, tunnels, expr, output, context);
                };
            }
            return (output, context) =>
            {
                var target = expr.FixedTarget;
                if (bindingSlot >= 0)
                {
                    target = context.GetTargetComponent(bindingSlot)!;
                    if (target.IsHiddenAbstractComponent)
                    {
                        throw new XPathException("Cannot call an abstract template (" +
                            expr.CalledTemplateName.DisplayName + ") with no implementation", "XTDE3052")
                            .WithLocation(expr.Location);
                    }
                }
                if (target is null)
                {
                    throw new XPathException("Internal Saxon error: No binding available for call-template instruction",
                        "SXPK0001", expr.Location);
                }
                // The Java catches a StackOverflowError around the call; .NET can't, so check
                // there is stack left before calling.
                StackGuard.Check("Too many nested template or function calls. The stylesheet may be looping.",
                    SaxonErrorCode.SXLM0001, expr.Location, context);
                var t = (NamedTemplate)target.Actor;
                var c2 = context.NewContext();
                c2.SetCurrentComponent(target);
                c2.Origin = expr;
                c2.OpenStackFrame(t.StackFrameMap ?? SlotManager.Empty);
                c2.SetLocalParameters(AssembleParams(context, expr._actualParams));
                c2.SetTunnelParameters(AssembleTunnelParams(context, expr._tunnelParams));
                c2.SetCurrentMergeGroupIterator(null);
                DispatchTailCall(t.Expand(output, c2));
                return null;
            };
        }
    }

    /// <summary>
    /// An <c>xsl:call-template</c> in a tail position, not yet made: the template, parameters and
    /// context, so that the caller can make the call from lower down the stack, and a
    /// tail-recursive template runs in a fixed amount of stack.
    /// </summary>
    public sealed class CallTemplatePackage : ITailCall
    {
        private readonly Component _targetComponent;
        private readonly ParameterSet? _params;
        private readonly ParameterSet? _tunnelParams;
        private readonly CallTemplate _instruction;
        private readonly Event.IOutputter _output;
        private readonly IXPathContext _evaluationContext;

        /// <summary>Creates the package.</summary>
        /// <param name="targetComponent">The named template's component.</param>
        /// <param name="parameters">The parameters to pass.</param>
        /// <param name="tunnelParams">The tunnel parameters to pass.</param>
        /// <param name="instruction">The <c>xsl:call-template</c> instruction.</param>
        /// <param name="output">The destination.</param>
        /// <param name="evaluationContext">The caller's context (current mode and so on).</param>
        public CallTemplatePackage(Component targetComponent, ParameterSet? parameters, ParameterSet? tunnelParams,
            CallTemplate instruction, Event.IOutputter output, IXPathContext evaluationContext)
        {
            _targetComponent = targetComponent ?? throw new ArgumentNullException(nameof(targetComponent));
            if (targetComponent.Actor is not NamedTemplate)
            {
                throw new InvalidCastException("Target of call-template must be a named template");
            }
            _params = parameters;
            _tunnelParams = tunnelParams;
            _instruction = instruction;
            _output = output;
            _evaluationContext = evaluationContext;
        }

        /// <inheritdoc/>
        public ITailCall? ProcessLeavingTail()
        {
            var template = (NamedTemplate)_targetComponent.Actor;
            var c2 = _evaluationContext.NewContext();
            c2.SetCurrentComponent(_targetComponent);
            c2.Origin = _instruction;
            c2.SetLocalParameters(_params);
            c2.SetTunnelParameters(_tunnelParams);
            c2.OpenStackFrame(template.StackFrameMap ?? SlotManager.Empty);
            c2.SetCurrentMergeGroupIterator(null);
            // Drop the link to the caller, so that it can be garbage-collected
            c2.Caller = _evaluationContext.MajorContext.Caller;
            return template.Expand(_output, c2);
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("callT", this);
        var flags = "";
        if (TargetTemplate?.TemplateName is { } name)
        {
            output.EmitAttribute("name", name);
        }
        output.EmitAttribute("bSlot", BindingSlot);
        if (_isWithinDeclaredStreamableConstruct)
        {
            flags += "d";
        }
        if (UsesTailRecursion)
        {
            flags += "t";
        }
        if (flags.Length != 0)
        {
            output.EmitAttribute("flags", flags);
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
