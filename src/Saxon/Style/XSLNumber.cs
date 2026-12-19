// Ported from net/sf/saxon/style/XSLNumber.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Number;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:number</c> element in the stylesheet.</summary>
internal sealed class XSLNumber : StyleElement
{
    // Java's String.matches("-?[0-9]+(\\s+-?[0-9]+)*"): the whole string, with Java's ASCII \s.
    private static readonly System.Text.RegularExpressions.Regex StartAtFormat =
        new(@"\A-?[0-9]+([ \t\n\x0B\f\r]+-?[0-9]+)*\z", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private int _level;
    private MatchPattern? _count;
    private MatchPattern? _from;
    private Expression? _select;
    private Expression? _value;
    private Expression? _format;
    private Expression? _groupSize;
    private Expression? _groupSeparator;
    private Expression? _letterValue;
    private Expression? _lang;
    private Expression? _ordinal;
    private Expression? _startAt;
    private NumberFormatter? _formatter;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? selectAtt = null;
        string? valueAtt = null;
        string? countAtt = null;
        string? fromAtt = null;
        string? levelAtt = null;
        string? formatAtt = null;
        AttributeInfo? gsizeAtt = null;
        AttributeInfo? gsepAtt = null;
        string? startAtAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var attValue = att.Value;
            switch (attName.DisplayName)
            {
                case "select":
                    selectAtt = attValue;
                    _select = MakeExpression(selectAtt, att);
                    break;
                case "value":
                    valueAtt = attValue;
                    _value = MakeExpression(valueAtt, att);
                    break;
                case "count":
                    countAtt = attValue;
                    break;
                case "from":
                    fromAtt = attValue;
                    break;
                case "level":
                    levelAtt = Whitespace.Trim(attValue);
                    break;
                case "format":
                    formatAtt = attValue;
                    _format = MakeAttributeValueTemplate(formatAtt, att);
                    break;
                case "lang":
                    _lang = MakeAttributeValueTemplate(attValue, att);
                    break;
                case "letter-value":
                    _letterValue = MakeAttributeValueTemplate(Whitespace.Trim(attValue), att);
                    break;
                case "grouping-size":
                    gsizeAtt = att;
                    break;
                case "grouping-separator":
                    gsepAtt = att;
                    break;
                case "ordinal":
                    _ordinal = MakeAttributeValueTemplate(attValue, att);
                    break;
                case "start-at":
                    startAtAtt = attValue;
                    _startAt = MakeAttributeValueTemplate(startAtAtt, att);
                    break;
                default:
                    CheckUnknownAttribute(attName);
                    break;
            }
        }

        if (valueAtt is not null)
        {
            if (selectAtt is not null)
            {
                CompileError("The select attribute and value attribute must not both be present", "XTSE0975");
            }
            if (countAtt is not null)
            {
                CompileError("The count attribute and value attribute must not both be present", "XTSE0975");
            }
            if (fromAtt is not null)
            {
                CompileError("The from attribute and value attribute must not both be present", "XTSE0975");
            }
            if (levelAtt is not null)
            {
                CompileError("The level attribute and value attribute must not both be present", "XTSE0975");
            }
        }

        if (countAtt is not null)
        {
            _count = MakePattern(countAtt, "count");
        }
        if (fromAtt is not null)
        {
            _from = MakePattern(fromAtt, "from");
        }

        switch (levelAtt)
        {
            case null:
            case "single":
                _level = NumberInstruction.SingleLevel;
                break;
            case "multiple":
                _level = NumberInstruction.MultiLevel;
                break;
            case "any":
                _level = NumberInstruction.AnyLevel;
                break;
            default:
                InvalidAttribute("level", "single|any|multiple");
                break;
        }
        if (_level == NumberInstruction.SingleLevel && _from is null && _count is null)
        {
            _level = NumberInstruction.SimpleLevel;
        }

        if (formatAtt is not null)
        {
            if (_format is StringLiteral formatLiteral)
            {
                _formatter = new NumberFormatter();
                _formatter.Prepare(formatLiteral.Stringify());
            }
        }
        else
        {
            _formatter = new NumberFormatter();
            _formatter.Prepare("1");
        }

        if (gsepAtt is not null && gsizeAtt is not null)
        {
            // the spec says that if only one is specified, it is ignored
            _groupSize = MakeAttributeValueTemplate(gsizeAtt.Value, gsizeAtt);
            _groupSeparator = MakeAttributeValueTemplate(gsepAtt.Value, gsepAtt);
        }

        if (startAtAtt is not null)
        {
            if (startAtAtt.IndexOf('{') < 0 && !StartAtFormat.IsMatch(startAtAtt))
            {
                CompileErrorInAttribute("Invalid format for start-at attribute", "XTSE0020", "start-at");
            }
        }
        else
        {
            _startAt = new StringLiteral("1");
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        CheckEmpty();
        _select = TypeCheck("select", _select);
        _value = TypeCheck("value", _value);
        _format = TypeCheck("format", _format);
        _groupSize = TypeCheck("group-size", _groupSize);
        _groupSeparator = TypeCheck("group-separator", _groupSeparator);
        _letterValue = TypeCheck("letter-value", _letterValue);
        _ordinal = TypeCheck("ordinal", _ordinal);
        _lang = TypeCheck("lang", _lang);
        _from = TypeCheck("from", _from);
        _count = TypeCheck("count", _count);
        _startAt = TypeCheck("start-at", _startAt);

        var errorCode = "XTTE1000";
        if (_value is null && _select is null)
        {
            errorCode = "XTTE0990";
            var implicitSelect = new ContextItemExpression();
            implicitSelect.SetLocation(AllocateLocation());
            implicitSelect.SetErrorCodeForUndefinedContext(errorCode, false);
            _select = implicitSelect;
        }

        if (_select is not null)
        {
            try
            {
                _select = Configuration.GetTypeChecker(false).StaticTypeCheck(_select, SequenceType.SingleNode,
                    () => new RoleDiagnostic(RoleDiagnostic.Instruction, "xsl:number/select", 0, errorCode),
                    MakeExpressionVisitor());
            }
            catch (XPathException err)
            {
                CompileError(err);
            }
        }
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        var valueSpecified = _value is not null;
        if (_value is null)
        {
            _value = new NumberInstruction(_select!, _level, _count, _from);
            _value.SetLocation(AllocateLocation());
        }
        var numFormatter = new NumberSequenceFormatter(_value, _format, _groupSize, _groupSeparator, _letterValue,
                                                       _ordinal, _startAt!, _lang, _formatter,
                                                       XPath10ModeIsEnabled() && valueSpecified);
        numFormatter.SetLocation(AllocateLocation());
        var inst = new ValueOf(numFormatter, false, false);
        inst.SetLocation(AllocateLocation());
        inst.SetIsNumberingInstruction();
        return inst;
    }
}
