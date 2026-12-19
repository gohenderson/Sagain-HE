// Ported from net/sf/saxon/style/XSLSequence.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:sequence</c> instruction.</summary>
/// <remarks>
/// The Java wraps the result in a <c>SequenceInstr</c> when strict streamability is asked for;
/// streaming isn't available in HE, so the port never does.
/// </remarks>
internal class XSLSequence : StyleElement
{
    private SequenceType? _requiredType;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    protected internal override bool MayContainFallback() => true;

    /// <summary>The <c>select</c> expression, or the compiled content.</summary>
    public Expression? SelectExpression { get; set; }

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var value = att.Value;
            var f = attName.DisplayName;
            if (f == "select")
            {
                SelectExpression = MakeExpression(value, att);
            }
            else if (f == "as")
            {
                if (RequireXslt40Attribute("as"))
                {
                    try
                    {
                        _requiredType = MakeSequenceType(value);
                    }
                    catch (XPathException e)
                    {
                        CompileErrorInAttribute(e, "as");
                    }
                }
            }
            else
            {
                CheckUnknownAttribute(attName);
            }
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        CheckSelectXorContent(true);
        SelectExpression = TypeCheck("select", SelectExpression);
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        var container = SelectExpression is null ? "xsl:sequence/#content" : "xsl:sequence/select";
        SelectExpression ??= CompileSequenceConstructor(compilation, decl, false);
        if (_requiredType is not null)
        {
            SelectExpression = Configuration.GetTypeChecker(false).StaticTypeCheck(
                SelectExpression, _requiredType,
                () => new RoleDiagnostic(RoleDiagnostic.Instruction, container, 0, "XPTY0004"),
                MakeExpressionVisitor());
        }
        return SelectExpression;
    }
}
