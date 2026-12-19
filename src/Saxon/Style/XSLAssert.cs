// Ported from net/sf/saxon/style/XSLAssert.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Functions;

namespace Sagain.Style;

/// <summary>An <c>xsl:assert</c> instruction.</summary>
internal sealed class XSLAssert : StyleElement
{
    private Expression? _test;
    private Expression? _select;
    private Expression? _errorCode;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? testAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var value = att.Value;
            switch (attName.DisplayName)
            {
                case "test":
                    testAtt = value;
                    _test = MakeExpression(testAtt, att);
                    break;
                case "select":
                    _select = MakeExpression(value, att);
                    break;
                case "error-code":
                    _errorCode = MakeAttributeValueTemplate(value, att);
                    break;
                default:
                    CheckUnknownAttribute(attName);
                    break;
            }
        }
        if (testAtt is null)
        {
            ReportAbsence("test");
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        _select = TypeCheck("select", _select);
        _test = TypeCheck("test", _test);
        _errorCode = _errorCode is null
            ? new StringLiteral("Q{http://www.w3.org/2005/xqt-errors}XTMM9001")
            : TypeCheck("error-code", _errorCode);
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        if (compilation is null)
        {
            throw new ArgumentNullException(nameof(compilation));
        }
        if (!compilation.CompilerInfo.IsAssertionsEnabled)
        {
            return Literal.MakeEmptySequence();
        }
        var b = CompileSequenceConstructor(compilation, decl, true);
        if (b is not null)
        {
            if (_select is null)
            {
                _select = b;
            }
            else
            {
                _select = Block.MakeBlock(_select, b)!;
                _select.SetLocation(AllocateLocation());
            }
        }
        _select ??= new StringLiteral("xsl:message (no content)");
        _errorCode = ExpandErrorCode(this, _errorCode!);
        var msg = new MessageInstr(_select, new StringLiteral("yes"), _errorCode);
        msg.SetIsAssert(true);
        if (_errorCode is not StringLiteral)
        {
            msg.SetRetainedStaticContext(MakeRetainedStaticContext());
        }
        var condition = SystemFunction.MakeCall("not", _test!.RetainedStaticContext, _test)!;
        return new Choose([condition], [msg]);
    }

    // A fixed lexical QName as an error code becomes an EQName, using the element's namespaces.
    // (Shared by xsl:message and xsl:assert, where the Java repeats it.)
    internal static Expression ExpandErrorCode(StyleElement element, Expression errorCode)
    {
        if (errorCode is StringLiteral sl)
        {
            var code = sl.StringValue.StringValue;
            if (code.IndexOf(':') >= 0 && !code.StartsWith("Q{", StringComparison.Ordinal))
            {
                var name = element.MakeQName(code, null, "error-code");
                return new StringLiteral(name.EQName);
            }
        }
        return errorCode;
    }
}
