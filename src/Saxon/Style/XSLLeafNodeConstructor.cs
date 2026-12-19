// Ported from net/sf/saxon/style/XSLLeafNodeConstructor.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>
/// The common part of the instructions that make leaf nodes, whose content is a string:
/// <c>xsl:comment</c>, <c>xsl:processing-instruction</c>, <c>xsl:namespace</c>, <c>xsl:text</c>,
/// <c>xsl:value-of</c> and <c>xsl:attribute</c>.
/// </summary>
internal abstract class XSLLeafNodeConstructor : StyleElement
{
    /// <summary>The <c>select</c> attribute, or the content once compiled.</summary>
    protected Expression? SelectExpression { get; set; }

    /// <summary>Reads the <c>name</c> and <c>select</c> attributes, rejecting any other.</summary>
    /// <returns>The <c>name</c> attribute as an attribute value template, or null if it is absent (reported).</returns>
    protected Expression? PrepareAttributesNameAndSelect()
    {
        Expression? name = null;
        string? nameAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var f = attName.DisplayName;
            var value = att.Value;
            if (f == "name")
            {
                nameAtt = Whitespace.Trim(value);
                name = MakeAttributeValueTemplate(nameAtt, att);
            }
            else if (f == "select")
            {
                SelectExpression = MakeExpression(value, att);
            }
            else
            {
                CheckUnknownAttribute(attName);
            }
        }
        if (nameAtt is null)
        {
            ReportAbsence("name");
        }
        return name;
    }

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        if (SelectExpression is not null && HasChildNodes)
        {
            var errorCode = ErrorCodeForSelectPlusContent;
            CompileError("An " + DisplayName + " element with a select attribute must be empty", errorCode);
        }
        using var kids = IterateChildAxis(AnyGNode.Instance);
        var first = (INodeInfo?)kids.Next();
        if (SelectExpression is null)
        {
            if (first is null)
            {
                SelectExpression = new StringLiteral(Sagain.Value.StringValue.EmptyString);
                SelectExpression.SetRetainedStaticContext(MakeRetainedStaticContext());
            }
            else if (kids.Next() is null && !IsExpandingText && first.NodeKind == SaxonType.Text)
            {
                SelectExpression = new StringLiteral(first.UnicodeStringValue);
                SelectExpression.SetRetainedStaticContext(MakeRetainedStaticContext());
            }
        }
    }

    /// <summary>The error code for an element with both a <c>select</c> attribute and content.</summary>
    protected abstract string ErrorCodeForSelectPlusContent { get; }

    /// <summary>Compiles the content into the instruction's <c>select</c> operand.</summary>
    /// <param name="exec">The compilation.</param>
    /// <param name="decl">The containing declaration.</param>
    /// <param name="inst">The instruction.</param>
    /// <param name="separator">The separator for the items, or null for a single space.</param>
    protected void CompileContent(Compilation exec, ComponentDeclaration decl, SimpleNodeConstructor inst, Expression? separator)
    {
        if (inst is null)
        {
            throw new ArgumentNullException(nameof(inst));
        }
        separator ??= new StringLiteral(Sagain.Value.StringValue.SingleSpace);
        try
        {
            SelectExpression ??= CompileSequenceConstructor(exec, decl, true);
            SelectExpression = MakeSimpleContentConstructor(SelectExpression, separator, StaticContext);
            inst.Select = SelectExpression;
        }
        catch (XPathException err)
        {
            CompileError(err);
        }
    }

    /// <summary>
    /// Makes the expression that turns a sequence into the string value of a leaf node: adjacent
    /// text nodes are merged, the result atomized, converted to strings and joined with the separator.
    /// </summary>
    /// <param name="select">The content.</param>
    /// <param name="separator">The separator.</param>
    /// <param name="env">The static context.</param>
    public static Expression MakeSimpleContentConstructor(Expression select, Expression separator, IStaticContext env)
    {
        if (select is null)
        {
            throw new ArgumentNullException(nameof(select));
        }
        if (env is null)
        {
            throw new ArgumentNullException(nameof(env));
        }
        var rsc = select.LocalRetainedStaticContext ?? env.MakeRetainedStaticContext();
        select = AdjacentTextNodeMerger.MakeAdjacentTextNodeMerger(select);
        select = Atomizer.MakeAtomizer(select, null);
        var converter = new AtomicSequenceConverter(select, BuiltInAtomicType.String);
        converter.SetRetainedStaticContext(rsc);
        converter.AllocateConverterStatically(env.Configuration, false);
        select = converter;
        if (select.Cardinality != StaticProperty.ExactlyOne)
        {
            select = SystemFunction.MakeCall("string-join", rsc, select, separator);
        }
        return select;
    }
}
