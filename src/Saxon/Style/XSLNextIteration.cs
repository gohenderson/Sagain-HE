// Ported from net/sf/saxon/style/XSLNextIteration.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:next-iteration</c> instruction.</summary>
internal sealed class XSLNextIteration : XSLBreakOrContinue
{
    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        ValidatePosition();
        if (XslIterate is null)
        {
            CompileError("xsl:next-iteration must be a descendant of an xsl:iterate instruction");
        }
        foreach (var child in Children())
        {
            if (child is XSLWithParam withParam)
            {
                if (withParam.IsTunnelParam)
                {
                    CompileError("An xsl:with-param element within xsl:iterate must not specify tunnel='yes'", "XTSE0020");
                }
            }
            else if (child.NodeKind == SaxonType.Text)
            {
                if (!Whitespace.IsAllWhite(child.UnicodeStringValue))
                {
                    CompileError("No character data is allowed within xsl:next-iteration", "XTSE0010");
                }
            }
            else
            {
                CompileError("Child element " + Err.Wrap(child.DisplayName, Err.Element) +
                             " is not allowed as a child of xsl:next-iteration", "XTSE0010");
            }
        }
    }

    /// <inheritdoc/>
    public override void PostValidate()
    {
        if (XslIterate is null)
        {
            return; // previous error already reported
        }
        foreach (var childNode in Children())
        {
            if (childNode is not XSLWithParam withParam)
            {
                continue;
            }
            var ok = false;
            foreach (var param in XslIterate.Children())
            {
                if (param is XSLLocalParam localParam && localParam.VariableQName.Equals(withParam.VariableQName))
                {
                    ok = true;
                    withParam.CheckAgainstRequiredType(localParam.RequiredType);
                    break;
                }
            }
            if (!ok)
            {
                CompileError("Parameter " + withParam.VariableQName.DisplayName +
                             " is not declared in the containing xsl:iterate instruction", "XTSE3130");
            }
        }
    }

    /// <summary>The declared type of the enclosing <c>xsl:iterate</c>'s parameter, or null if there is none.</summary>
    /// <param name="name">The parameter's name.</param>
    public SequenceType? GetDeclaredParamType(StructuredQName name)
    {
        foreach (var childNode in XslIterate!.Children())
        {
            if (childNode is not XSLLocalParam param)
            {
                continue;
            }
            if (param.VariableQName.Equals(name))
            {
                return param.RequiredType;
            }
        }
        return null;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The Java goes on to make a <c>xsl:with-param</c> for each parameter that isn't given one,
    /// but builds its new array after the instruction's parameters are set, so it is never used
    /// (a parameter that isn't given keeps its value in its slot); that dead code isn't ported.
    /// </remarks>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        var call = new NextIteration();
        call.SetRetainedStaticContext(MakeRetainedStaticContext());
        var actualParams = GetWithParamInstructions(call, compilation, decl, false);
        call.Parameters = actualParams;
        call.SetLocation(SaveLocation());
        if (XslIterate is not null)
        {
            foreach (var childNode in XslIterate.Children())
            {
                if (childNode is not XSLLocalParam param)
                {
                    continue;
                }
                var paramName = param.VariableQName;
                var lp = param.CompiledParam!;
                foreach (var actualParam in actualParams)
                {
                    if (paramName.Equals(actualParam.VariableQName))
                    {
                        actualParam.SlotNumber = lp.SlotNumber;
                        break;
                    }
                }
            }
        }
        return call;
    }
}
