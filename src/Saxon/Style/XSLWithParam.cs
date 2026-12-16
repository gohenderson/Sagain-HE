// Ported from net/sf/saxon/style/XSLWithParam.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Pattern.NodeTest;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:with-param</c> element.</summary>
internal class XSLWithParam : XSLGeneralVariable
{
    private const SourceBinding.BindingProperty AllowedAttributes =
        SourceBinding.BindingProperty.Select | SourceBinding.BindingProperty.As | SourceBinding.BindingProperty.Tunnel;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes() => SourceBinding.PrepareAttributes(AllowedAttributes);

    /// <summary>Whether this is a tunnel parameter.</summary>
    public bool IsTunnelParam => SourceBinding.HasProperty(SourceBinding.BindingProperty.Tunnel);

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        base.Validate(decl);
        using var iter = IteratePrecedingSiblingAxis(AnyGNode.Instance);
        while (iter.Next() is { } prev)
        {
            if (prev is XSLWithParam wp && SourceBinding.VariableQName == wp.SourceBinding.VariableQName)
            {
                CompileError("Duplicate parameter name", "XTSE0670");
            }
        }
    }

    /// <summary>Checks the value against the type the called template or function requires.</summary>
    /// <param name="required">The required type.</param>
    public void CheckAgainstRequiredType(SequenceType? required) => SourceBinding.CheckAgainstRequiredType(required);

    /// <summary>Compiles the parameter.</summary>
    /// <param name="parent">The instruction that passes the parameter.</param>
    /// <param name="exec">The compilation.</param>
    /// <param name="decl">The containing declaration.</param>
    public WithParam CompileWithParam(Expression parent, Compilation exec, ComponentDeclaration decl)
    {
        SourceBinding.HandleSequenceConstructor(exec, decl);
        var inst = new WithParam();
        inst.SetSelectExpression(parent, SourceBinding.SelectExpression!);
        inst.VariableQName = SourceBinding.VariableQName;
        inst.RequiredType = SourceBinding.GetInferredType(true)!;
        return inst;
    }
}
