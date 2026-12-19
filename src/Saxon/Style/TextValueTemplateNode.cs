// Ported from net/sf/saxon/style/TextValueTemplateNode.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Tree.Linked;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>A text node in a stylesheet where <c>expand-text</c> is on: a text value template.</summary>
internal class TextValueTemplateNode : TextImpl
{
    private TextValueTemplateContext? _staticContext;

    /// <summary>Makes the node.</summary>
    /// <param name="value">Its text.</param>
    public TextValueTemplateNode(UnicodeString value)
        : base(value)
    {
    }

    /// <summary>The compiled template, once parsed.</summary>
    public Expression? ContentExpression { get; private set; }

    /// <summary>The static context for the expressions in the template.</summary>
    public TextValueTemplateContext StaticContext => _staticContext ??= new TextValueTemplateContext((StyleElement)Parent!, this);

    /// <summary>Compiles the template (into an instruction that makes a text node).</summary>
    /// <exception cref="XPathException">A static error.</exception>
    public void Parse()
    {
        var disable = false;
        var parent = (StyleElement)Parent!;
        if (parent is XSLText && StyleElement.IsYes(Whitespace.Trim(parent.GetAttributeValue(NamespaceUri.Null, "disable-output-escaping") ?? "")))
        {
            disable = true;
        }
        try
        {
            ContentExpression = AttributeValueTemplate.Make(UnicodeStringValue.ToString(), StaticContext);
        }
        catch (XPathException e)
        {
            parent.CompileError(e.WithLocation(this));
            ContentExpression = new StringLiteral(StringValue);
        }
        ContentExpression = new ValueOf(ContentExpression, disable, false);
        ContentExpression.SetRetainedStaticContext(parent.MakeRetainedStaticContext());
    }

    /// <summary>Type-checks the compiled template.</summary>
    /// <exception cref="XPathException">A type error.</exception>
    public void Validate() => ContentExpression = ((StyleElement)Parent!).TypeCheck("tvt", ContentExpression);
}
