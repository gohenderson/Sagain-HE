// Ported from net/sf/saxon/style/XSLIf.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:if</c> instruction.</summary>
internal class XSLIf : StyleElement
{
    private Expression? _test;
    private Expression? _thenExp;
    private Expression? _elseExp;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    protected internal override bool MarkTailCalls()
    {
        StackGuard.CheckStatic(StackGuard.StylesheetTooDeep, this);
        var last = GetLastChildInstruction();
        return last is not null && last.MarkTailCalls();
    }

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            switch (attName.DisplayName)
            {
                case "test":
                    _test = MakeExpression(att.Value, att);
                    break;
                case "then":
                    if (RequireXslt40Attribute("then"))
                    {
                        _thenExp = MakeExpression(att.Value, att);
                    }
                    break;
                case "else":
                    if (RequireXslt40Attribute("else"))
                    {
                        _elseExp = MakeExpression(att.Value, att);
                    }
                    break;
                default:
                    CheckUnknownAttribute(attName);
                    break;
            }
        }
        if (_test is null)
        {
            ReportAbsence("test");
        }
    }

    /// <summary>Reads an element's <c>test</c> attribute, rejecting any other.</summary>
    /// <param name="se">The element.</param>
    /// <returns>The test expression, or null if there's none.</returns>
    public static Expression? PrepareTestAttribute(StyleElement se)
    {
        if (se is null)
        {
            throw new ArgumentNullException(nameof(se));
        }
        AttributeInfo? testAtt = null;
        foreach (var att in se.Attributes())
        {
            var attName = att.NodeName;
            if (attName.DisplayName == "test")
            {
                testAtt = att;
            }
            else
            {
                se.CheckUnknownAttribute(attName);
            }
        }
        return testAtt is null ? null : se.MakeExpression(testAtt.Value, testAtt);
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        _test = TypeCheck("test", _test);
        _thenExp = TypeCheck("then", _thenExp);
        _elseExp = TypeCheck("else", _elseExp);
        if (_thenExp is not null && HasChildNodes)
        {
            CompileError("xsl:if element must be empty if @then is present", "XTSE0010");
        }
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        if (_test is Literal lit)
        {
            try
            {
                return lit.GroundedValue.EffectiveBooleanValue() ? CompileSequenceConstructor(compilation, decl, true) : null;
            }
            catch (XPathException e) when (e is not XPathException.StackOverflow)
            {
                // fall through to a run-time error. (Not for a nearly full stack: compiling
                // the body again at every level of nested xsl:if takes exponential time.)
            }
        }
        var action = CompileSequenceConstructor(compilation, decl, true);
        Expression[] conditions;
        Expression[] actions;
        if (_elseExp is null)
        {
            conditions = [_test!];
            actions = [action];
        }
        else
        {
            conditions = [_test!, Literal.MakeLiteral(BooleanValue.True)];
            actions = [action, _elseExp];
        }
        var choose = new Choose(conditions, actions);
        choose.SetInstruction(true);
        choose.SetLocation(SaveLocation());
        return choose;
    }

    /// <summary>The content, or the <c>then</c> expression (XSLT 4.0) if there is one.</summary>
    public override Expression CompileSequenceConstructor(Compilation compilation, ComponentDeclaration decl, bool includeParams) =>
        _thenExp ?? base.CompileSequenceConstructor(compilation, decl, includeParams);
}
