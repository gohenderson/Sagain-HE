// Ported from net/sf/saxon/style/XSLNamespace.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:namespace</c> instruction.</summary>
internal class XSLNamespace : XSLLeafNodeConstructor
{
    private Expression? _name;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes() => _name = PrepareAttributesNameAndSelect();

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        _name = TypeCheck("name", _name);
        SelectExpression = TypeCheck("select", SelectExpression);
        var countChildren = 0;
        INodeInfo? firstChild = null;
        foreach (var child in Children())
        {
            if (child is XSLFallback)
            {
                continue;
            }
            if (SelectExpression is not null)
            {
                CompileError("An " + DisplayName + " element with a select attribute must be empty", ErrorCodeForSelectPlusContent);
            }
            countChildren++;
            if (firstChild is null)
            {
                firstChild = child;
            }
            else
            {
                break;
            }
        }
        if (SelectExpression is null)
        {
            if (countChildren == 0)
            {
                SelectExpression = new StringLiteral(Sagain.Value.StringValue.EmptyString);
                SelectExpression.SetRetainedStaticContext(MakeRetainedStaticContext());
            }
            else if (countChildren == 1 && firstChild!.NodeKind == SaxonType.Text)
            {
                SelectExpression = new StringLiteral(firstChild.UnicodeStringValue);
                SelectExpression.SetRetainedStaticContext(MakeRetainedStaticContext());
            }
        }
    }

    /// <inheritdoc/>
    protected override string ErrorCodeForSelectPlusContent => "XTSE0910";

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        var inst = new NamespaceConstructor(_name!);
        CompileContent(compilation, decl, inst, new StringLiteral(Sagain.Value.StringValue.SingleSpace));
        return inst.WithLocation(SaveLocation());
    }
}
