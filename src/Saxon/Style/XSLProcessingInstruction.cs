// Ported from net/sf/saxon/style/XSLProcessingInstruction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Expr.Instruct;
using Saxon.Value;

namespace Saxon.Style;

/// <summary>An <c>xsl:processing-instruction</c> instruction.</summary>
public class XSLProcessingInstruction : XSLLeafNodeConstructor
{
    private Expression? _name;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes() => _name = PrepareAttributesNameAndSelect();

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        _name = TypeCheck("name", _name);
        SelectExpression = TypeCheck("select", SelectExpression);
        base.Validate(decl);
    }

    /// <inheritdoc/>
    protected override string ErrorCodeForSelectPlusContent => "XTSE0880";

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        var inst = new ProcessingInstruction(_name!);
        CompileContent(compilation, decl, inst, new StringLiteral(Saxon.Value.StringValue.SingleSpace));
        return inst.WithLocation(SaveLocation());
    }
}
