// Ported from net/sf/saxon/style/XSLLocalParam.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Tree.Util;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>A local <c>xsl:param</c>: a parameter of a template or function.</summary>
/// <remarks>
/// XSLT 4.0's optional function parameters, with default values, aren't ported: under XSLT 4.0
/// a function parameter that isn't required is a static error (<c>SXNP0001</c>).
/// </remarks>
internal class XSLLocalParam : XSLGeneralVariable
{
    private SourceBinding.BindingProperty _permittedAttributes =
        SourceBinding.BindingProperty.Tunnel | SourceBinding.BindingProperty.Required |
        SourceBinding.BindingProperty.Select | SourceBinding.BindingProperty.As;

    private Expression? _conversion;
    private bool _prepared;

    /// <inheritdoc/>
    public override SourceBinding? GetBindingInformation(StructuredQName name) =>
        name == SourceBinding.VariableQName ? SourceBinding : null;

    /// <summary>The parameter's slot in the stack frame.</summary>
    public int SlotNumber { get; private set; } = -9876;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        if (_prepared)
        {
            return;
        }
        _prepared = true;
        SourceBinding.SetProperty(SourceBinding.BindingProperty.Param, true);
        if (Parent is XSLFunction)
        {
            SourceBinding.SetProperty(SourceBinding.BindingProperty.Required, true);
            if (Compilation.CompilerInfo.XsltVersion < 40)
            {
                _permittedAttributes &= ~SourceBinding.BindingProperty.Select;
                SourceBinding.SetProperty(SourceBinding.BindingProperty.DisallowsContent, true);
            }
        }
        SourceBinding.PrepareAttributes(_permittedAttributes);
        if (SourceBinding.HasProperty(SourceBinding.BindingProperty.Tunnel) && Parent is not XSLTemplate)
        {
            CompileError("For attribute 'tunnel' within an " + Parent!.DisplayName +
                         " parameter, the only permitted value is 'no'", "XTSE0020");
        }
        if (Parent is XSLFunction && !SourceBinding.HasProperty(SourceBinding.BindingProperty.Required))
        {
            if (Compilation.CompilerInfo.XsltVersion >= 40)
            {
                CompileError("Optional function parameters (XSLT 4.0) are not yet supported", StyleNodeFactory.NotPortedErrorCode);
            }
            else
            {
                CompileError("For attribute 'required' within an " + Parent.DisplayName +
                             " parameter, the only permitted value is 'yes'", "XTSE0020");
            }
        }
    }

    // The parameter's position among the parameters, from 0.
    private int ParameterPosition => Navigator.GetNumberSimple(this) - 1;

    /// <summary>A supplier of the parameter's default value: its <c>select</c> expression, or the empty sequence.</summary>
    public Func<Expression> DefaultValueExpressionSupplier
    {
        get
        {
            if (!_prepared)
            {
                PrepareAttributes();
            }
            return () => SourceBinding.SelectExpression ?? Literal.MakeEmptySequence();
        }
    }

    /// <summary>Reads only the attributes that make up a template's signature.</summary>
    public void PrepareTemplateSignatureAttributes()
    {
        if (!_prepared)
        {
            SourceBinding.SetProperty(SourceBinding.BindingProperty.Param, true);
            SourceBinding.PrepareTemplateSignatureAttributes();
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        var name = SourceBinding.VariableQName;
        var parent = Parent;
        var isFunction = parent is XSLFunction;
        if (!(parent is StyleElement pse && pse.MayContainParam()))
        {
            CompileError("xsl:param must be immediately within a template, function or stylesheet", "XTSE0010");
        }
        if (HasChildNodes && isFunction && Compilation.CompilerInfo.XsltVersion != 40)
        {
            CompileError("Function parameters cannot have a default value", "XTSE0760");
        }
        using (var preceding = IteratePrecedingSiblingAxis(AnyGNode.Instance))
        {
            while (preceding.Next() is INodeInfo node)
            {
                if (node is XSLLocalParam lp)
                {
                    if (name == lp.SourceBinding.VariableQName)
                    {
                        CompileError("The name of the parameter (" + name + ") is not unique", "XTSE0580");
                    }
                    if (isFunction && IsRequiredParam && !lp.IsRequiredParam)
                    {
                        CompileError("Parameter " + name + " is required, but an earlier parameter "
                                     + lp.SourceBinding.VariableQName + " is optional", "XTSE0761");
                        lp.SourceBinding.SetProperty(SourceBinding.BindingProperty.Required, true);
                    }
                }
                else if (node is StyleElement se && se.Fingerprint != StandardNames.XslContextItem)
                {
                    CompileError("xsl:param must not be preceded by other instructions", "XTSE0010");
                }
                else if (!Whitespace.IsAllWhite(node.UnicodeStringValue))
                {
                    CompileError("xsl:param must not be preceded by text", "XTSE0010");
                }
            }
        }
        var p = ContainingSlotManager;
        if (p is null)
        {
            CompileError("Local variable must be declared within a template or function", "XTSE0010");
        }
        else
        {
            SlotNumber = p.AllocateSlotNumber(name, null);
        }
        if (SourceBinding.HasProperty(SourceBinding.BindingProperty.Required))
        {
            var errorCode = isFunction ? "XTSE0760" : "XTSE0010";
            if (SourceBinding.SelectExpression is not null)
            {
                CompileError("The select attribute must be omitted when required='yes'", errorCode);
            }
            if (HasChildNodes)
            {
                CompileError("A parameter specifying required='yes' must have empty content", errorCode);
            }
        }
        base.Validate(decl);
    }

    /// <summary>Whether this is a tunnel parameter.</summary>
    public bool IsTunnelParam => SourceBinding.HasProperty(SourceBinding.BindingProperty.Tunnel);

    /// <summary>Whether the parameter is required.</summary>
    public bool IsRequiredParam => SourceBinding.HasProperty(SourceBinding.BindingProperty.Required);

    /// <inheritdoc/>
    protected internal override bool SeesAvuncularVariables() => Parent is not XSLFunction;

    /// <inheritdoc/>
    public override void FixupReferences()
    {
        SourceBinding.FixupReferences(null);
        base.FixupReferences();
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        if (compilation is null)
        {
            throw new ArgumentNullException(nameof(compilation));
        }
        if (Parent is XSLFunction)
        {
            // Function parameters are compiled with the function (XSLT 4.0 defaults aren't ported)
            return null;
        }
        var declaredType = RequiredType;
        var name = SourceBinding.VariableQName;
        var slot = SlotNumber;
        if (declaredType is not null)
        {
            var pref = new SuppliedParameterReference(slot);
            pref.SetRetainedStaticContext(MakeRetainedStaticContext());
            pref.SetLocation(AllocateLocation());
            _conversion = compilation.Configuration.GetTypeChecker(false).StaticTypeCheck(
                pref,
                declaredType,
                () => new RoleDiagnostic(RoleDiagnostic.Param, name.DisplayName, 0, "XTTE0590"),
                MakeExpressionVisitor());
        }
        SourceBinding.HandleSequenceConstructor(compilation, decl);
        var binding = new LocalParam
        {
            SelectExpression = SourceBinding.SelectExpression,
            Conversion = _conversion,
            VariableQName = name,
            SlotNumber = slot,
            RequiredType = RequiredType,
            IsRequiredParam = SourceBinding.HasProperty(SourceBinding.BindingProperty.Required),
            IsImplicitlyRequiredParam = SourceBinding.HasProperty(SourceBinding.BindingProperty.ImplicitlyRequired),
            IsTunnelParam = SourceBinding.HasProperty(SourceBinding.BindingProperty.Tunnel),
        };
        binding.SetLocation(AllocateLocation());
        SourceBinding.FixupBinding(binding);
        return CompiledParam = binding;
    }

    /// <summary>The compiled parameter, once compiled.</summary>
    public LocalParam? CompiledParam { get; private set; }

    /// <summary>The parameter's declared type, or <c>item()*</c>.</summary>
    public SequenceType RequiredType => SourceBinding.DeclaredType ?? SequenceType.AnySequence;
}
