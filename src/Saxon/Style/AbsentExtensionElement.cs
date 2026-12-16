// Ported from net/sf/saxon/style/AbsentExtensionElement.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Functions.Registry;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>
/// An element that the compiler doesn't recognize as an instruction: an extension instruction
/// that isn't available, or an unknown element in the XSLT namespace. It is reported as an
/// error, or its <c>xsl:fallback</c> children are evaluated instead. (Java
/// <c>AbsentExtensionElement</c>.)
/// </summary>
/// <remarks>
/// In XSLT 4.0, an element outside the XSLT namespace that has the name of a named template is a
/// call of that template, with its attributes as the parameters.
/// </remarks>
internal class AbsentExtensionElement : StyleElement
{
    private CallTemplate? _instruction;

    /// <summary>
    /// Whether the element is an XSLT element the port hasn't got yet (new in the port): it is
    /// reported with <see cref="StyleNodeFactory.NotPortedErrorCode"/>, not as misplaced.
    /// </summary>
    public bool IsNotPorted { get; set; }

    /// <summary>Whether the element is in the XSLT namespace.</summary>
    public override bool IsInXsltNamespace => NodeName!.HasUri(NamespaceUri.Xslt);

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <summary>Reports the element's error if it is always reported; then processes the attributes of its children.</summary>
    public override void ProcessAllAttributes()
    {
        if (ReportingCircumstances == OnFailure.IgnoredInstruction)
        {
            return;
        }
        if (ReportingCircumstances == OnFailure.ReportAlways)
        {
            CompileError(ValidationError!);
        }
        if (EffectiveVersion >= 40 && !IsInXsltNamespace)
        {
            var template = PrincipalStylesheetModule.GetNamedTemplate(NodeName!.StructuredQName);
            if (template is not null)
            {
                MakeCallTemplate(template);
            }
        }
        if (!(IsTopLevel && ForwardsCompatibleModeIsEnabled()))
        {
            base.ProcessAllAttributes();
        }
    }

    // XSLT 4.0: the element calls the named template, each attribute (outside the XSLT and XML
    // namespaces) that names one of its parameters giving that parameter's value.
    private void MakeCallTemplate(NamedTemplate template)
    {
        var insn = new CallTemplate(template, template.TemplateName, false, ((StyleElement)Parent!).IsWithinDeclaredStreamableConstruct());
        var declaredParams = template.LocalParamDetails;

        // Checks that all the required parameters are supplied.
        foreach (var param in declaredParams)
        {
            if (param.IsRequired && !param.IsTunnel && Attributes().Get(param.Name.NamespaceUri, param.Name.LocalPart) is null)
            {
                CompileError("No value supplied for required parameter " +
                             Err.Wrap(param.Name.DisplayName, Err.Variable), "XTSE0690");
            }
        }

        // Checks that all supplied parameters are declared, and handles the parameter type.
        var parameters = new List<WithParam>();
        foreach (var att in Attributes())
        {
            var name = att.NodeName.StructuredQName;
            if (name.HasUri(NamespaceUri.Xslt) || name.HasUri(NamespaceUri.Xml))
            {
                continue;
            }
            foreach (var param in declaredParams)
            {
                if (!param.Name.Equals(name) || param.IsTunnel)
                {
                    continue;
                }
                var required = param.RequiredType;
                var withParam = new WithParam { VariableQName = name, RequiredType = SequenceType.AnySequence };
                if (required.Cardinality == StaticProperty.ExactlyOne && required.PrimaryType.IsPlainType)
                {
                    var avt = MakeAttributeValueTemplate(att.Value, att);
                    if (ReferenceEquals(required.PrimaryType, BuiltInAtomicType.Boolean))
                    {
                        var toBool = VendorFunctionSetHE.Instance.MakeFunction("yes-no-boolean", 1).MakeFunctionCall(avt);
                        withParam.SetSelectExpression(insn, toBool);
                    }
                    else
                    {
                        if (!ReferenceEquals(required.PrimaryType, BuiltInAtomicType.String))
                        {
                            avt = new AtomicSequenceConverter(avt, BuiltInAtomicType.UntypedAtomic);
                        }
                        withParam.SetSelectExpression(insn, avt);
                    }
                }
                else
                {
                    withParam.SetSelectExpression(insn, MakeExpression(att.Value, att));
                }
                parameters.Add(withParam);
            }
        }
        insn.SetActualParameters(parameters, WithParam.EmptyArray);
        _instruction = insn;
    }

    /// <summary>Does nothing: the element's attributes are not checked.</summary>
    protected internal override void PrepareAttributes()
    {
    }

    /// <inheritdoc/>
    protected internal override bool MarkTailCalls()
    {
        if (_instruction is not null)
        {
            _instruction.UsesTailRecursion = true;
        }
        return true;
    }

    /// <inheritdoc/>
    public override void ValidateSubtree(ComponentDeclaration? decl, bool excludeStylesheet)
    {
        if (ReportingCircumstances == OnFailure.IgnoredInstruction || (IsTopLevel && ForwardsCompatibleModeIsEnabled()))
        {
            return;
        }
        base.ValidateSubtree(decl, excludeStylesheet);
    }

    /// <summary>Does nothing.</summary>
    public override void Validate(ComponentDeclaration? decl)
    {
    }

    /// <summary>Compiles to the <c>xsl:fallback</c> children, or to an error raised when evaluated.</summary>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        if (_instruction is not null)
        {
            return _instruction;
        }
        if (IsTopLevel || ReportingCircumstances == OnFailure.IgnoredInstruction)
        {
            return null;
        }
        ValidationError ??= new XmlProcessingIncident("Unknown instruction");
        return FallbackProcessing(compilation, decl, this);
    }
}
