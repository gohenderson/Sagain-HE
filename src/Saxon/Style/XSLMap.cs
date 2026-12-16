// Ported from net/sf/saxon/style/XSLMap.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:map</c> instruction.</summary>
/// <remarks>
/// The Java marks it as an <c>AutoDocumentInhibitor</c> for XSLT 4.0 variables, which isn't
/// ported yet (see <see cref="SourceBinding"/>). Without streaming, Saxon's strict
/// streamability rules never apply, so the result is never wrapped in a
/// <see cref="SequenceInstr"/>.
/// </remarks>
internal class XSLMap : StyleElement
{
    private Expression? _select;
    private Expression? _onDuplicates;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var f = attName.DisplayName;
            var value = att.Value;
            if (f == "select")
            {
                if (RequireXslt40Attribute("select"))
                {
                    _select = MakeExpression(value, att);
                }
            }
            else if (f == "duplicates")
            {
                if (RequireXslt40Attribute("duplicates"))
                {
                    _onDuplicates = MakeExpression(value, att);
                }
            }
            else if (attName.LocalPart == "on-duplicates" &&
                     (attName.HasUri(NamespaceUri.Null) || attName.HasUri(NamespaceUri.Saxon)))
            {
                CompileErrorInAttribute(f + " is dropped in Saxon 13, use the new 4.0 attribute 'duplicates' instead", "XTSE0010", f);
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
        _select = TypeCheck("select", _select);
        if (_select is not null)
        {
            foreach (var kid in Children())
            {
                if (kid is not XSLFallback)
                {
                    CompileError("An xsl:map element with a select attribute must be empty", "XTSE3185");
                    return;
                }
            }
        }
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        if (compilation is null)
        {
            throw new ArgumentNullException(nameof(compilation));
        }
        _select ??= CompileSequenceConstructor(compilation, decl, false) ?? Literal.MakeEmptySequence();
        _select = _select.Simplify();
        var tc = Configuration.GetTypeChecker(false);
        _select = tc.StaticTypeCheck(
            _select,
            SequenceType.MakeSequenceType(MapType.AnyMapType, StaticProperty.AllowsZeroOrMore),
            () => new RoleDiagnostic(RoleDiagnostic.Misc, "xsl:map sequence constructor", 0, "XTTE3375"),
            MakeExpressionVisitor());
        Expression optionsExp;
        if (_onDuplicates is not null)
        {
            optionsExp = MapFunctionSet.GetInstance(31).MakeFunction("entry", 2).MakeFunctionCall(
                new StringLiteral("duplicates"), _onDuplicates);
        }
        else
        {
            var optionsBuilder = AbstractFixedMap.GetBuilder(compilation.CompilerInfo.XsltVersion);
            optionsBuilder.Put(new StringValue("duplicates"), MapItem.XslMapDuplicatesAction);
            optionsBuilder.Put(new QNameValue("", NamespaceUri.Saxon, "allow-streaming"), BooleanValue.True);
            optionsExp = Literal.MakeLiteral(optionsBuilder.GetCompletedMap());
        }
        var exp = MapFunctionSet.GetInstance(40).MakeFunction("merge", 2).MakeFunctionCall(_select, optionsExp);
        exp.SetRetainedStaticContext(MakeRetainedStaticContext());
        return exp;
    }
}
