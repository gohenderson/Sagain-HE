// Ported from net/sf/saxon/style/XSLAnalyzeString.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Regex;
using Sagain.Str;
using Sagain.Trans;

namespace Sagain.Style;

/// <summary>An <c>xsl:analyze-string</c> instruction.</summary>
internal sealed class XSLAnalyzeString : StyleElement
{
    private Expression? _select;
    private Expression? _regex;
    private Expression? _flags;
    private XSLMatchingSubstring? _matching;
    private XSLMatchingSubstring? _nonMatching;
    private IRegularExpression? _pattern;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override bool MayContainFallback() => true;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        string? selectAtt = null;
        string? regexAtt = null;
        string? flagsAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var value = att.Value;
            switch (attName.DisplayName)
            {
                case "regex":
                    regexAtt = value;
                    _regex = MakeAttributeValueTemplate(regexAtt, att);
                    break;
                case "select":
                    selectAtt = value;
                    _select = MakeExpression(selectAtt, att);
                    break;
                case "flags":
                    flagsAtt = value; // not trimmed, see bugzilla 4315
                    _flags = MakeAttributeValueTemplate(flagsAtt, att);
                    break;
                default:
                    CheckUnknownAttribute(attName);
                    break;
            }
        }
        if (selectAtt is null)
        {
            ReportAbsence("select");
            _select = MakeExpression(".", null); // for error recovery
        }
        if (regexAtt is null)
        {
            ReportAbsence("regex");
            _regex = MakeAttributeValueTemplate("xxx", null); // for error recovery
        }
        if (flagsAtt is null)
        {
            _flags = MakeAttributeValueTemplate("", null);
        }
        if (_regex is StringLiteral regexLiteral && _flags is StringLiteral flagsLiteral)
        {
            try
            {
                var regex = regexLiteral.UnicodeString;
                var flagstr = flagsLiteral.Stringify();
                var regexDialect = EffectiveVersion >= 30 ? "XP31" : "XP20";
                if (Compilation.CompilerInfo.XsltVersion >= 40)
                {
                    regexDialect = "XP40";
                }
                var warnings = new List<string>();
                _pattern = Configuration.CompileRegularExpression(regex, flagstr, regexDialect, warnings);
                foreach (var w in warnings)
                {
                    IssueWarning(w, SaxonErrorCode.SXWN9022);
                }
            }
            catch (XPathException err)
            {
                if (err.HasErrorCode("FORX0001"))
                {
                    InvalidFlags("Error in regular expression flags: " + err.Message);
                }
                else
                {
                    InvalidRegex("Error in regular expression: " + err.Message);
                }
            }
        }
    }

    private void InvalidRegex(string message)
    {
        CompileErrorInAttribute(message, "XTDE1140", "regex");
        SetDummyRegex();
    }

    private void InvalidFlags(string message)
    {
        CompileErrorInAttribute(message, "XTDE1145", "flags");
        SetDummyRegex();
    }

    private void SetDummyRegex()
    {
        try
        {
            _pattern = Configuration.CompileRegularExpression(new UnicodeChar('x'), "", "XP20", null);
        }
        catch (XPathException e)
        {
            throw new InvalidOperationException("Can't compile the dummy regular expression", e);
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        var foundFallback = false;
        foreach (var curr in Children())
        {
            if (curr is XSLFallback)
            {
                foundFallback = true;
            }
            else if (curr is XSLMatchingSubstring ms)
            {
                if (ms.LocalPart == "matching-substring")
                {
                    if (_matching is not null || _nonMatching is not null || foundFallback)
                    {
                        CompileError("xsl:matching-substring element must come first", "XTSE0010");
                    }
                    _matching = ms;
                }
                else
                {
                    if (_nonMatching is not null || foundFallback)
                    {
                        CompileError("xsl:non-matching-substring cannot appear here", "XTSE0010");
                    }
                    _nonMatching = ms;
                }
            }
            else
            {
                CompileError("Only xsl:matching-substring and xsl:non-matching-substring are allowed here", "XTSE0010");
            }
        }
        if (_matching is null && _nonMatching is null)
        {
            CompileError("At least one xsl:matching-substring or xsl:non-matching-substring element must be present",
                         "XTSE1130");
        }
        _select = TypeCheck("select", _select);
        _regex = TypeCheck("regex", _regex);
        _flags = TypeCheck("flags", _flags);
    }

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        var matchingBlock = _matching is null
            ? null
            : _matching.SelectExpression ?? _matching.CompileSequenceConstructor(compilation, decl, false);
        var nonMatchingBlock = _nonMatching is null
            ? null
            : _nonMatching.SelectExpression ?? _nonMatching.CompileSequenceConstructor(compilation, decl, false);
        try
        {
            var instr = new AnalyzeString(_select!, _regex!, _flags!, matchingBlock?.Simplify(),
                                          nonMatchingBlock?.Simplify(), _pattern);
            instr.SetLocation(AllocateLocation());
            return instr;
        }
        catch (XPathException e)
        {
            CompileError(e);
            return null;
        }
    }
}
