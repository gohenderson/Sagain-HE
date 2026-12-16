// Ported from net/sf/saxon/style/XSLGlobalParam.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Instruct;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>A global <c>xsl:param</c> declaration: a stylesheet parameter.</summary>
internal class XSLGlobalParam : XSLGlobalVariable
{
    /// <summary>Makes the element.</summary>
    public XSLGlobalParam()
    {
        SourceBinding.SetProperty(SourceBinding.BindingProperty.Param, true);
    }

    /// <inheritdoc/>
    protected override SourceBinding.BindingProperty PermittedAttributes =>
        SourceBinding.BindingProperty.Required | SourceBinding.BindingProperty.Select |
        SourceBinding.BindingProperty.As | SourceBinding.BindingProperty.Static;

    /// <summary>Public, unless the parameter is static, when it's private.</summary>
    public override Visibility Visibility
    {
        get
        {
            var statik = GetAttributeValue("static");
            if (statik is null)
            {
                return Visibility.Public;
            }
            return ProcessBooleanAttribute("static", statik) ? Visibility.Private : Visibility.Public;
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        if (SourceBinding.HasProperty(SourceBinding.BindingProperty.Required))
        {
            if (SourceBinding.SelectExpression is not null)
            {
                CompileError("The select attribute must be absent when required='yes'", "XTSE0010");
            }
            if (HasChildNodes)
            {
                CompileError("A parameter specifying required='yes' must have empty content", "XTSE0010");
            }
            var vis = Visibility;
            if (!SourceBinding.IsStatic &&
                !(vis == Visibility.Public || vis == Visibility.Final || vis == Visibility.Abstract))
            {
                CompileError("The visibility of a required non-static parameter must be public, final, or abstract", "XTSE3370");
            }
        }
        base.Validate(decl);
    }

    /// <inheritdoc/>
    public override void CompileDeclaration(Compilation compilation, ComponentDeclaration decl)
    {
        if (SourceBinding.IsStatic)
        {
            base.CompileDeclaration(compilation, decl);
        }
        else if (!IsRedundant)
        {
            SourceBinding.HandleSequenceConstructor(compilation, decl);
            var binding = (GlobalParam)(CompiledVariable ?? Actor!);
            binding.PackageData = Compilation.PackageData;
            binding.ObtainDeclaringComponent(this);
            var select = SourceBinding.SelectExpression;
            binding.Body = select;
            binding.VariableQName = SourceBinding.VariableQName;
            InitializeBinding(binding);
            if (select is not null && compilation.CompilerInfo.CodeInjector is { } injector)
            {
                injector.Process(binding);
            }
            binding.RequiredType = RequiredType;
            binding.IsRequiredParam = SourceBinding.HasProperty(SourceBinding.BindingProperty.Required);
            binding.IsImplicitlyRequiredParam = SourceBinding.HasProperty(SourceBinding.BindingProperty.ImplicitlyRequired);
            SourceBinding.FixupBinding(binding);
            var overridden = GetOverriddenComponent();
            if (overridden is not null)
            {
                CheckCompatibility(overridden);
            }
        }
    }

    /// <summary>The parameter's declared type, or <c>item()*</c>.</summary>
    public new SequenceType RequiredType => SourceBinding.DeclaredType ?? SequenceType.AnySequence;
}
