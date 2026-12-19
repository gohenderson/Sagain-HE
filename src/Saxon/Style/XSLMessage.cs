// Ported from net/sf/saxon/style/XSLMessage.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:message</c> instruction.</summary>
internal sealed class XSLMessage : StyleElement
{
    private Expression? _terminate;
    private Expression? _select;
    private Expression? _errorCode;
    private Expression? _timer;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? terminateAtt = null;
        foreach (var att in Attributes())
        {
            var value = att.Value;
            var attName = att.NodeName;
            switch (attName.DisplayName)
            {
                case "terminate":
                    terminateAtt = Whitespace.Trim(value);
                    _terminate = MakeAttributeValueTemplate(terminateAtt, att);
                    break;
                case "select":
                    _select = MakeExpression(value, att);
                    break;
                case "error-code":
                    _errorCode = MakeAttributeValueTemplate(value, att);
                    break;
                default:
                    if (attName.HasUri(NamespaceUri.Saxon) && attName.LocalPart == "time")
                    {
                        IsExtensionAttributeAllowed(attName.DisplayName);
                        var timed = ProcessBooleanAttribute("saxon:time", value);
                        if (timed)
                        {
                            _timer = MakeExpression(
                                "format-dateTime(Q{http://saxon.sf.net/}timestamp(),'[Y0001]-[M01]-[D01]T[H01]:[m01]:[s01].[f,3-3] - ')", att);
                        }
                    }
                    else
                    {
                        CheckUnknownAttribute(attName);
                    }
                    break;
            }
        }
        if (terminateAtt is null)
        {
            terminateAtt = "no";
            _terminate = MakeAttributeValueTemplate(terminateAtt, null);
        }
        CheckAttributeValue("terminate", terminateAtt, true, [.. YesNo]);
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        _select = TypeCheck("select", _select);
        _terminate = TypeCheck("terminate", _terminate);
        _errorCode = _errorCode is null
            ? new StringLiteral("Q{http://www.w3.org/2005/xqt-errors}XTMM9000")
            : TypeCheck("error-code", _errorCode);
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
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
        if (_timer is not null)
        {
            _select = Block.MakeBlock(_timer, _select);
        }
        _select ??= new StringLiteral("xsl:message (no content)");
        _errorCode = XSLAssert.ExpandErrorCode(this, _errorCode!);
        var m = new MessageInstr(_select, _terminate!, _errorCode);
        m.SetLocation(SaveLocation());
        m.SetRetainedStaticContext(MakeRetainedStaticContext());
        return m;
    }
}
