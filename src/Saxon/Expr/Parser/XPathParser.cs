// Ported from net/sf/saxon/expr/parser/XPathParser.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Api;
using Sagain.Expr.Instruct;
using Sagain.Expr.Sort;
using Sagain.Functions;
using Sagain.Functions.Hof;
using Sagain.Functions.Registry;
using Sagain.Lib;
using Sagain.Ma.Arrays;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Pattern.NodeTest;
using Sagain.Pattern.QName;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;
using NamespaceConstant = Sagain.Lib.NamespaceConstant;

namespace Sagain.Expr.Parser;

/// <summary>
/// The XPath parser: turns the text of an XPath expression into an expression tree, using a
/// <see cref="Tokenizer"/> for the lexical analysis.
/// </summary>
/// <remarks>
/// <para>Ported: the XPath 3.1 grammar, which <see cref="Query.XQueryParser"/> and
/// <see cref="Pattern.PatternParser"/> extend, and the code injector used for tracing.</para>
/// <para>XPath 4.0 syntax needs Saxon-PE, so in Saxon-HE asking for it throws a
/// <see cref="LicenseException"/>, as the Java does. The 4.0 branches of the parser aren't
/// ported for that reason (<c>parseRecordType</c>, <c>parseEnumType</c>, <c>parseJNodeType</c>,
/// <c>parseStringTemplate</c>, <c>parseMethodCall</c>, <c>parseMappingArrowPostfix</c>,
/// <c>parseFilterExprAM</c>, <c>parseFocusFunction</c>, <c>parseUnionNodeTest</c>,
/// <c>parseBracedActions</c>, <c>parseDeepUpdateExpression</c>, <c>makeOtherwiseExpression</c>,
/// <c>isAllowArgumentKeywords</c>); the few places that could reach one throw
/// <see cref="NotSupportedException"/>.</para>
/// <para>Saxon-HE's <c>ParserExtension</c> is folded into the parser, so it can't be replaced
/// (<c>setParserExtension</c>, <c>handleExternalFunctionDeclaration</c>). Not ported: the
/// accelerator (<c>Accelerator</c>, <c>setAccelerator</c>), the diagnostics for calls to Java and .NET methods
/// (<c>diagnoseCallToJavaMethod</c>, <c>diagnoseCallToCliMethod</c>), which need reflexive
/// extension functions, and <c>setRangeVariableStack</c>, which nothing in Saxon-HE calls.
/// <c>isNamespaceTestAllowed</c> isn't needed, as XPath 2.0 isn't supported.
/// <c>parseConstant</c> is in <see cref="Query.XQueryParser"/>, its only user.</para>
/// </remarks>
internal class XPathParser
{
    /// <summary>The language being parsed, for diagnostics.</summary>
    public enum ParsedLanguage
    {
        /// <summary>XPath.</summary>
        XPath,

        /// <summary>An XSLT pattern.</summary>
        XsltPattern,

        /// <summary>A sequence type.</summary>
        SequenceType,

        /// <summary>XQuery.</summary>
        XQuery,

        /// <summary>An extended item type.</summary>
        ExtendedItemType,
    }

    private static readonly string[] NotAllowedAsNodeTest = ["array", "enum", "item", "map", "record"];

    private Tokenizer? _t;
    private IStaticContext _env;

    /// <summary>What adds tracing code, or null for none.</summary>
    public ICodeInjector? CodeInjector { get; set; }
    private List<ILocalBinding> _rangeVariables = [];
    private QNameParser? _qNameParser;
    private Token _previousToken = Token.Unknown;
    private ILocation _mostRecentLocation = Loc.None;

    /// <summary>Creates a parser.</summary>
    /// <param name="env">The static context.</param>
    public XPathParser(IStaticContext env)
    {
        _env = env ?? throw new ArgumentNullException(nameof(env));
    }

    /// <summary>The tokenizer, once parsing has started.</summary>
    public Tokenizer Tokenizer => _t ?? throw new InvalidOperationException("Parsing hasn't started");

    private Tokenizer T => Tokenizer;

    /// <summary>The static context.</summary>
    public IStaticContext StaticContext => _env;

    /// <summary>Sets the static context (for a parser of a whole query module, before parsing starts).</summary>
    /// <param name="env">The static context.</param>
    protected void SetStaticContext(IStaticContext env) => _env = env ?? throw new ArgumentNullException(nameof(env));

    /// <summary>Sets the tokenizer (for a parser that tokenizes the text itself).</summary>
    /// <param name="t">The tokenizer.</param>
    protected void SetTokenizer(Tokenizer t) => _t = t ?? throw new ArgumentNullException(nameof(t));

    /// <summary>Whether a namespace is reserved in queries: functions and variables can't be declared in it.</summary>
    /// <param name="uri">The namespace.</param>
    protected virtual bool IsReservedInQuery(NamespaceUri uri) => NamespaceUri.IsReservedInQuery31(uri);

    /// <summary>The language being parsed.</summary>
    protected ParsedLanguage Language { get; set; } = ParsedLanguage.XPath;

    /// <summary>The XPath language level, such as 20, 30 or 31 (XQuery 1.0 is 10).</summary>
    protected int LanguageVersion { get; set; } = 20;

    // Whether XSLT 3.0's extensions to XPath 3.0 (maps) are allowed (version 305).
    private bool _allowXPath30XsltExtensions;

    /// <summary>
    /// How deeply nested in <c>catch</c> clauses the parser is; inside one, the error variables
    /// such as <c>$err:code</c> are in scope. (Java <c>setCatchDepth()</c>.)
    /// </summary>
    public int CatchDepth { get; set; }

    /// <summary>Whether XPath 3.1 syntax is allowed.</summary>
    public bool IsAllowXPath31Syntax => LanguageVersion >= 31;

    /// <summary>Whether XPath 4.0 syntax is allowed (never, in Saxon-HE).</summary>
    public bool IsAllowXPath40Syntax => LanguageVersion >= 40;

    /// <summary>Whether an expression consisting only of whitespace and comments is allowed, meaning <c>()</c>.</summary>
    public bool IsAllowAbsentExpression { get; set; }

    /// <summary>
    /// Whether the parser is only finding where an expression ends (XQuery attribute content in a
    /// direct constructor, read before the namespaces the start tag declares are known): names
    /// aren't resolved, and calls and variable references give dummy values.
    /// </summary>
    public bool ScanOnly { get; set; }

    /// <summary>The QName parser, made when parsing starts if not set.</summary>
    public QNameParser? QNameParser
    {
        get => _qNameParser;
        set => _qNameParser = value;
    }

    private QNameParser QNames => _qNameParser ?? throw new InvalidOperationException("Parsing hasn't started");

    /// <summary>The range variables in scope, innermost last.</summary>
    public IList<ILocalBinding> RangeVariables
    {
        get => _rangeVariables;
        set => _rangeVariables = new List<ILocalBinding>(value ?? throw new ArgumentNullException(nameof(value)));
    }

    /// <summary>Reads the next token, reporting a lexical error as a syntax error.</summary>
    /// <exception cref="XPathException">A lexical error.</exception>
    public void NextToken()
    {
        try
        {
            _previousToken = T.CurrentToken;
            T.Next();
        }
        catch (XPathException e)
        {
            Grumble(e.Message);
        }
    }

    /// <summary>Checks that the current token is the one expected.</summary>
    /// <param name="token">The expected token.</param>
    /// <exception cref="XPathException">It isn't.</exception>
    public void Expect(Token token)
    {
        if (T.CurrentToken != token)
        {
            Grumble((_previousToken == Token.Unknown ? "" : "After " + _previousToken + " ") +
                    "expected " + token + ", found " + T.CurrentToken);
        }
    }

    /// <summary>Checks the current token and moves past it.</summary>
    /// <param name="token">The expected token.</param>
    /// <exception cref="XPathException">It isn't the current token.</exception>
    public void ReadToken(Token token)
    {
        Expect(token);
        NextToken();
    }

    /// <summary>The value of the current token, which must be a string literal.</summary>
    /// <exception cref="XPathException">It isn't a string literal.</exception>
    public string ExpectStringLiteral()
    {
        if (T.CurrentToken is StringLiteralToken s)
        {
            return s.Value;
        }
        Grumble((_previousToken == Token.Unknown ? "" : "After " + _previousToken + ", ") +
                "expected string literal, found " + T.CurrentToken);
        return "";
    }

    /// <summary>The current token, which must be a name.</summary>
    /// <exception cref="XPathException">It isn't a name.</exception>
    public string ExpectName()
    {
        if (T.CurrentToken is not NameToken)
        {
            Grumble((_previousToken == Token.Unknown ? "" : "After " + _previousToken + ", ") +
                    "expected a name, found " + T.CurrentToken);
        }
        return T.CurrentName();
    }

    /// <summary>Reads a name and moves past it.</summary>
    /// <exception cref="XPathException">The current token isn't a name.</exception>
    public string ReadName()
    {
        var name = ExpectName();
        NextToken();
        return name;
    }

    /// <summary>Checks that the current token is a keyword.</summary>
    /// <param name="keyword">The keyword.</param>
    /// <exception cref="XPathException">It isn't.</exception>
    public void ExpectKeyword(string keyword)
    {
        if (!IsKeyword(keyword))
        {
            Grumble("expected '" + keyword + "', found " + T.CurrentToken);
        }
    }

    /// <summary>Checks that the current token is a keyword and moves past it.</summary>
    /// <param name="keyword">The keyword.</param>
    /// <exception cref="XPathException">It isn't.</exception>
    public void ReadKeyword(string keyword)
    {
        ExpectKeyword(keyword);
        NextToken();
    }

    /// <summary>Reports a syntax error (<c>XPST0003</c>, or <c>XTSE0340</c> in a pattern).</summary>
    /// <param name="message">The message.</param>
    /// <exception cref="XPathException">Always.</exception>
    public void Grumble(string message) =>
        Grumble(message, Language == ParsedLanguage.XsltPattern ? "XTSE0340" : "XPST0003");

    /// <summary>Reports a static error.</summary>
    /// <param name="message">The message.</param>
    /// <param name="errorCode">The error code's local name, in the standard error namespace.</param>
    /// <exception cref="XPathException">Always.</exception>
    public void Grumble(string message, string errorCode) =>
        Grumble(message, new StructuredQName("", NamespaceUri.Err, errorCode), _t is null ? -1 : _t.InputOffset);

    /// <summary>Reports a static error at an offset in the expression.</summary>
    /// <param name="message">The message.</param>
    /// <param name="errorCode">The error code's local name, in the standard error namespace.</param>
    /// <param name="offset">The offset, or -1 for the current token.</param>
    /// <exception cref="XPathException">Always.</exception>
    public void Grumble(string message, string errorCode, int offset) =>
        Grumble(message, new StructuredQName("", NamespaceUri.Err, errorCode), offset);

    /// <summary>Reports a static error.</summary>
    /// <param name="message">The message.</param>
    /// <param name="errorCode">The error code, or null for <c>XPST0003</c>.</param>
    /// <exception cref="XPathException">Always.</exception>
    protected void Grumble(string message, StructuredQName? errorCode) => Grumble(message, errorCode, -1);

    /// <summary>Reports a static error at an offset in the expression.</summary>
    /// <param name="message">The message.</param>
    /// <param name="errorCode">The error code, or null for <c>XPST0003</c>.</param>
    /// <param name="offset">The offset, or -1 for the current token.</param>
    /// <exception cref="XPathException">Always.</exception>
    protected void Grumble(string message, StructuredQName? errorCode, int offset)
    {
        errorCode ??= new StructuredQName("err", NamespaceUri.Err, "XPST0003");
        string? nearbyText = null;
        var line = -1;
        var column = -1;
        if (_t is not null)
        {
            nearbyText = _t.RecentText(-1);
            if (offset == -1)
            {
                line = _t.LineNumber;
                column = _t.ColumnNumber;
            }
            else
            {
                line = _t.GetLineNumber(offset);
                column = _t.GetColumnNumber(offset);
            }
        }
        var loc = MakeNestedLocation(_env.ContainingLocation, line, column, nearbyText);
        var err = new XPathException(message)
            .WithLocation(loc)
            .AsStaticError()
            .WithErrorCode(errorCode);
        err.IsSyntaxError = errorCode.LocalPart == "XPST0003";
        err.HostLanguage = LanguageName;
        throw err;
    }

    /// <summary>Reports a warning through the static context.</summary>
    /// <param name="message">The message.</param>
    /// <param name="errorCode">The warning code.</param>
    protected void Warning(string message, string errorCode)
    {
        if (message is null)
        {
            throw new ArgumentNullException(nameof(message));
        }
        if (!_env.Configuration.GetBooleanProperty(Lib.Feature.SuppressXpathWarnings))
        {
            var s = T.RecentText(-1);
            var prefix = (message.StartsWith("...", StringComparison.Ordinal) ? "near" : "in") + ' ' + Err.Wrap(s) + ":\n    ";
            _env.IssueWarning(prefix + message, errorCode, MakeLocation());
        }
    }

    /// <summary>Sets the language and its version.</summary>
    /// <param name="language">The language.</param>
    /// <param name="version">The version, such as 30; 0 means 30, and 305 means 3.0 with XSLT 3.0's extensions.</param>
    /// <exception cref="ArgumentException">An unsupported version.</exception>
    /// <exception cref="LicenseException">Version 40, which needs Saxon-PE.</exception>
    protected void SetLanguage(ParsedLanguage language, int version)
    {
        if (version == 0)
        {
            version = 30;
        }
        if (version == 305)
        {
            version = 30;
            _allowXPath30XsltExtensions = true;
        }
        if (version == 40)
        {
            _env.Configuration.CheckLicensedFeature(Configuration.LicenseFeature.ProfessionalEdition, "XPath 4.0 Syntax", -1);
        }
        switch (language)
        {
            case ParsedLanguage.XPath:
            case ParsedLanguage.XsltPattern:
            case ParsedLanguage.SequenceType:
                if (version is not (20 or 30 or 31 or 40))
                {
                    throw new ArgumentException("Unsupported language version " + version, nameof(version));
                }
                break;
            case ParsedLanguage.XQuery:
                if (version is not (10 or 30 or 31 or 40))
                {
                    throw new ArgumentException("Unsupported language version " + version, nameof(version));
                }
                break;
            default:
                throw new ArgumentException("Unknown language " + language, nameof(language));
        }
        Language = language;
        LanguageVersion = version;
    }

    /// <summary>The language's name, for diagnostics.</summary>
    protected string LanguageName => Language switch
    {
        ParsedLanguage.XsltPattern => "XSLT Pattern",
        ParsedLanguage.SequenceType => "SequenceType",
        ParsedLanguage.XQuery => "XQuery",
        _ => "XPath",
    };

    /// <summary>The current token as text, for diagnostics.</summary>
    protected virtual string CurrentTokenDisplay() => T.CurrentToken.ToString();

    /// <summary>Parses an expression.</summary>
    /// <param name="expression">The text containing the expression.</param>
    /// <param name="start">The offset where the expression starts.</param>
    /// <param name="finished">When the expression ends, such as <see cref="Tokenizer.EndOfInput"/>.</param>
    /// <param name="env">The static context.</param>
    /// <returns>The expression tree.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    public Expression Parse(string expression, int start, Func<Tokenizer, bool> finished, IStaticContext env)
    {
        _env = env ?? throw new ArgumentNullException(nameof(env));
        var languageVersion = env.XPathVersion;
        if (languageVersion == 20 && Language == ParsedLanguage.XQuery)
        {
            languageVersion = 10;
        }
        SetLanguage(Language, languageVersion);
        _t = new Tokenizer
        {
            LanguageLevel = env.XPathVersion,
            // The Java also allows them when the ALLOW_SYNTAX_EXTENSIONS feature is set, which isn't ported.
            AllowSaxonExtensions = env.XPathVersion == 40,
        };
        _t.SetFinishCondition(finished);
        var offset = _t.CurrentTokenStartOffset;
        CustomizeTokenizer(_t);
        try
        {
            _t.Tokenize(expression, start, -1);
        }
        catch (XPathException err)
        {
            Grumble(err.Message);
        }
        if (_t.CurrentToken == Token.Eof)
        {
            if (IsAllowAbsentExpression)
            {
                Expression result = Literal.MakeEmptySequence();
                result.SetRetainedStaticContext(env.MakeRetainedStaticContext());
                SetLocation(result);
                return result;
            }
            Grumble("The expression is empty");
        }
        var exp = ParseExpression();
        if (_t.CurrentToken != Token.Eof)
        {
            Grumble("Unexpected token " + CurrentTokenDisplay() + ": no further input expected");
        }
        SetLocation(exp, offset);
        exp.SetRetainedStaticContextThoroughly(env.MakeRetainedStaticContext());
        return exp;
    }

    /// <summary>Lets a subclass adjust the tokenizer before parsing starts.</summary>
    /// <param name="t">The tokenizer.</param>
    protected virtual void CustomizeTokenizer(Tokenizer t)
    {
    }

    /// <summary>The offset of the token after the expression, once it's parsed.</summary>
    public int OffsetAfterParsing => T.CurrentTokenStartOffset;

    /// <summary>Makes the parser for lexical QNames, if there isn't one yet.</summary>
    protected void EnsureQNameParser() =>
        _qNameParser ??= new QNameParser(_env.NamespaceResolver)
            .WithAcceptEQName(LanguageVersion >= 30, LanguageVersion)
            .WithErrorOnBadSyntax(Language == ParsedLanguage.XsltPattern ? "XTSE0340" : "XPST0003")
            .WithErrorOnUnresolvedPrefix("XPST0081");

    /// <summary>Parses an expression: <c>ExprSingle ( ',' ExprSingle )*</c>.</summary>
    /// <returns>The expression.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    public virtual Expression ParseExpression()
    {
        var offset = T.CurrentTokenStartOffset;
        EnsureQNameParser();
        var exp = ParseExprSingle();
        List<Expression>? list = null;
        while (T.CurrentToken == Token.Comma)
        {
            list ??= new List<Expression>(10) { exp };
            NextToken();
            var next = ParseExprSingle();
            SetLocation(next);
            list.Add(next);
        }
        if (list is not null)
        {
            exp = Block.MakeBlock(list);
            SetLocation(exp, offset);
        }
        return exp;
    }

    /// <summary>Parses an <c>ExprSingle</c>: a <c>for</c>, <c>let</c>, quantified or <c>if</c> expression, or an <c>OrExpr</c>.</summary>
    /// <returns>The expression.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    public Expression ParseExprSingle()
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep, MakeLocation());
        var peek = T.PeekAhead();
        if (peek == Token.Eof || peek == Token.Comma || peek == Token.RParen || peek == Token.RSqB)
        {
            var tok = T.CurrentToken;
            if (tok is StringLiteralToken)
            {
                return ParseStringLiteral(true);
            }
            if (tok is NumericLiteralToken)
            {
                return ParseNumericLiteral(true);
            }
            if (tok is NameToken)
            {
                return ParseBasicStep(true);
            }
            if (tok == Token.Dot)
            {
                NextToken();
                Expression cie = new ContextItemExpression();
                SetLocation(cie);
                return cie;
            }
            if (tok == Token.DotDot)
            {
                NextToken();
                Expression pne = new AxisExpression(AxisInfo.Parent, null);
                SetLocation(pne);
                return pne;
            }
        }
        if (T.CurrentToken is NameToken)
        {
            var afterName = T.PeekAhead();
            if (afterName == Token.Dollar)
            {
                switch (T.CurrentName())
                {
                    case "for":
                    case "let":
                        return ParseFLWORExpression();
                    case "some":
                    case "every":
                        return ParseQuantifiedExpression();
                }
            }
            else if (afterName is NameToken)
            {
                if (IsKeyword("for"))
                {
                    return ParseFLWORExpression();
                }
                if (IsKeyword("switch") && IsKeyword(afterName, "case"))
                {
                    return ParseSwitchExpression();
                }
            }
            else if (afterName == Token.LCurly)
            {
                if (IsKeyword("switch"))
                {
                    return ParseSwitchExpression();
                }
                if (IsKeyword("try"))
                {
                    return ParseTryCatchExpression();
                }
            }
            else if (afterName == Token.LParen)
            {
                if (IsKeyword("if"))
                {
                    return ParseIfExpression();
                }
                if (IsKeyword("switch"))
                {
                    return ParseSwitchExpression();
                }
                if (IsKeyword("typeswitch"))
                {
                    return ParseTypeswitchExpression();
                }
            }
        }
        return ParseBinaryExpression(ParseUnaryExpression(), 4);
    }

    /// <summary>Parses binary operators by precedence climbing.</summary>
    /// <param name="lhs">The left operand, already parsed.</param>
    /// <param name="minPrecedence">The lowest operator precedence to take.</param>
    /// <returns>The expression.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    public Expression ParseBinaryExpression(Expression lhs, int minPrecedence)
    {
        while (true)
        {
            var op = GetCurrentOperatorSymbol();
            if (op == OperatorSymbol.NotAnOperator)
            {
                break;
            }
            var offset = T.CurrentTokenStartOffset;
            var prec = OperatorInfo.OperatorPrecedence(op);
            if (prec < minPrecedence)
            {
                break;
            }
            switch (op)
            {
                case OperatorSymbol.InstanceOf:
                case OperatorSymbol.TreatAs:
                    {
                        NextToken();
                        NextToken();
                        var seq = ParseSequenceType();
                        lhs = MakeSequenceTypeExpression(lhs, op, seq);
                        SetLocation(lhs, offset);
                        break;
                    }
                case OperatorSymbol.CastAs:
                case OperatorSymbol.CastableAs:
                    {
                        NextToken();
                        NextToken();
                        var name = ExpectName();
                        var at = GetSimpleType(name);
                        NextToken();
                        if (at == BuiltInAtomicType.AnyAtomic)
                        {
                            Grumble("No value is castable to xs:anyAtomicType", "XPST0080");
                        }
                        if (at == BuiltInAtomicType.Notation)
                        {
                            Grumble("No value is castable to xs:NOTATION", "XPST0080");
                        }
                        var allowEmpty = T.CurrentToken == Token.QMark;
                        if (allowEmpty)
                        {
                            NextToken();
                        }
                        lhs = MakeSingleTypeExpression(lhs, op, at, allowEmpty);
                        SetLocation(lhs, offset);
                        if (GetCurrentOperatorPrecedence() >= prec)
                        {
                            Grumble("Left operand of '" + T.CurrentToken + "' needs parentheses");
                        }
                        break;
                    }
                case OperatorSymbol.FatArrow:
                    lhs = ParseArrowPostfix(lhs);
                    break;
                case OperatorSymbol.MappingArrow:
                case OperatorSymbol.MethodCall:
                    // The mapping arrow =!> is XPath 4.0 (Saxon-PE).
                    CheckLanguageVersion40("the mapping arrow =!>");
                    throw new InvalidOperationException();
                default:
                    {
                        NextToken();
                        var rhs = ParseUnaryExpression();
                        while (true)
                        {
                            var op2 = GetCurrentOperatorSymbol();
                            if (op2 == OperatorSymbol.NotAnOperator)
                            {
                                break;
                            }
                            var prec2 = OperatorInfo.OperatorPrecedence(op2);
                            if (prec2 <= prec)
                            {
                                break;
                            }
                            rhs = ParseBinaryExpression(rhs, prec2);
                        }
                        if (GetCurrentOperatorPrecedence() == prec && !AllowMultipleOperators(op))
                        {
                            var tok = T.CurrentToken.ToString();
                            var message = "Left operand of " + tok + " needs parentheses";
                            if (tok is "<" or ">")
                            {
                                message += ". Or perhaps an XQuery element constructor appears where it is not allowed";
                            }
                            Grumble(message);
                        }
                        lhs = MakeBinaryExpression(lhs, op, rhs);
                        SetLocation(lhs, offset);
                        break;
                    }
            }
        }
        return lhs;
    }

    private int GetCurrentOperatorPrecedence() => OperatorInfo.OperatorPrecedence(GetCurrentOperatorSymbol());

    private OperatorSymbol GetCurrentOperatorSymbol()
    {
        var op = T.CurrentToken.OperatorSymbol;
        if (LanguageVersion < 40 && T.CurrentToken is NameToken nt &&
            nt.Value is "precedes" or "follows" or "is-not")
        {
            Grumble("Operator '" + T.CurrentToken + "' requires 4.0 to be enabled");
        }
        if (op != OperatorSymbol.NotAnOperator)
        {
            return op;
        }
        if (IsKeywordPair("instance", "of"))
        {
            return OperatorSymbol.InstanceOf;
        }
        if (IsKeywordPair("cast", "as"))
        {
            return OperatorSymbol.CastAs;
        }
        if (IsKeywordPair("castable", "as"))
        {
            return OperatorSymbol.CastableAs;
        }
        if (IsKeywordPair("treat", "as"))
        {
            return OperatorSymbol.TreatAs;
        }
        return OperatorSymbol.NotAnOperator;
    }

    private static bool AllowMultipleOperators(OperatorSymbol op) => op switch
    {
        OperatorSymbol.FEQ or OperatorSymbol.FNE or OperatorSymbol.FLE or OperatorSymbol.FLT or OperatorSymbol.FGE
            or OperatorSymbol.FGT or OperatorSymbol.EqualsSymbol or OperatorSymbol.NE or OperatorSymbol.LE
            or OperatorSymbol.LT or OperatorSymbol.GE or OperatorSymbol.GT or OperatorSymbol.Is or OperatorSymbol.IsNot
            or OperatorSymbol.Precedes or OperatorSymbol.Follows or OperatorSymbol.PrecedesOrIs
            or OperatorSymbol.FollowsOrIs or OperatorSymbol.To => false,
        _ => true,
    };

    private Expression MakeBinaryExpression(Expression lhs, OperatorSymbol op, Expression rhs)
    {
        switch (op)
        {
            case OperatorSymbol.Or:
                return new OrExpression(lhs, rhs);
            case OperatorSymbol.And:
                return new AndExpression(lhs, rhs);
            case OperatorSymbol.FEQ:
            case OperatorSymbol.FNE:
            case OperatorSymbol.FLE:
            case OperatorSymbol.FLT:
            case OperatorSymbol.FGE:
            case OperatorSymbol.FGT:
                return new ValueComparison(lhs, op, rhs);
            case OperatorSymbol.EqualsSymbol:
            case OperatorSymbol.NE:
            case OperatorSymbol.LE:
            case OperatorSymbol.LT:
            case OperatorSymbol.GE:
            case OperatorSymbol.GT:
                return _env.Configuration.GetTypeChecker(_env.IsInBackwardsCompatibleMode).MakeGeneralComparison(lhs, op, rhs);
            case OperatorSymbol.Is:
            case OperatorSymbol.Precedes:
            case OperatorSymbol.Follows:
                return new IdentityComparison(lhs, op, rhs);
            case OperatorSymbol.IsNot:
            case OperatorSymbol.PrecedesOrIs:
            case OperatorSymbol.FollowsOrIs:
                CheckLanguageVersion40();
                return new IdentityComparison(lhs, op, rhs);
            case OperatorSymbol.To:
                return new RangeExpression(lhs, rhs);
            case OperatorSymbol.Concat:
                if (LanguageVersion < 30)
                {
                    Grumble("Concatenation operator ('||') requires XPath 3.0 to be enabled");
                }
                {
                    // The Java appends to the left operand if it's already a call on the XPath 4.0
                    // fn:concat (a || b || c); in XPath 3.1 it never is, so concat#2 is always used.
                    var rsc = new RetainedStaticContext(_env);
                    var concat = _env.Configuration.GetXPathFunctionSet(_env.XPathVersion).MakeFunction("concat", 2);
                    concat.RetainedStaticContext = rsc;
                    return concat.MakeFunctionCall(lhs, rhs);
                }
            case OperatorSymbol.Plus:
            case OperatorSymbol.Minus:
            case OperatorSymbol.Times:
            case OperatorSymbol.Div:
            case OperatorSymbol.IDiv:
            case OperatorSymbol.Mod:
                return _env.Configuration.GetTypeChecker(_env.IsInBackwardsCompatibleMode).MakeArithmeticExpression(lhs, op, rhs);
            case OperatorSymbol.Otherwise:
                CheckLanguageVersion40("the `otherwise` operator");
                throw new NotSupportedException("The 'otherwise' operator isn't ported yet");
            case OperatorSymbol.Union:
            case OperatorSymbol.Intersect:
            case OperatorSymbol.Except:
                return new VennExpression(lhs, op, rhs);
            case OperatorSymbol.ThinArrow:
                throw new NotSupportedException("The '->' operator isn't ported yet");
            default:
                throw new ArgumentException(op.ToString(), nameof(op));
        }
    }

    private static Expression MakeSequenceTypeExpression(Expression lhs, OperatorSymbol op, SequenceType type) =>
        op switch
        {
            OperatorSymbol.InstanceOf => new InstanceOfExpression(lhs, type),
            OperatorSymbol.TreatAs => TreatExpression.Make(lhs, type),
            _ => throw new ArgumentException(op.ToString(), nameof(op)),
        };

    private Expression MakeSingleTypeExpression(Expression lhs, OperatorSymbol op, ICastingTarget type, bool allowEmpty)
    {
        if (type is IAtomicType atomic && type != ErrorType.Instance)
        {
            switch (op)
            {
                case OperatorSymbol.CastableAs:
                    return new CastableExpression(lhs, atomic, allowEmpty) { IsOperandIsStringLiteral = lhs is StringLiteral };
                case OperatorSymbol.CastAs:
                    return new CastExpression(lhs, atomic, allowEmpty) { IsOperandIsStringLiteral = lhs is StringLiteral };
                default:
                    throw new ArgumentException(op.ToString(), nameof(op));
            }
        }
        if (LanguageVersion >= 30)
        {
            switch (op)
            {
                case OperatorSymbol.CastableAs:
                    if (type is IUnionType castableUnion)
                    {
                        var ucf = new UnionCastableFunction(castableUnion, _env.NamespaceResolver, allowEmpty);
                        return new StaticFunctionCall(ucf, [lhs]);
                    }
                    if (type is IListType castableList)
                    {
                        var lcf = new ListCastableFunction(castableList, _env.NamespaceResolver, allowEmpty);
                        return new StaticFunctionCall(lcf, [lhs]);
                    }
                    break;
                case OperatorSymbol.CastAs:
                    if (type is IUnionType castUnion)
                    {
                        var ucf = new UnionConstructorFunction(castUnion, _env.NamespaceResolver, allowEmpty);
                        return new StaticFunctionCall(ucf, [lhs]);
                    }
                    if (type is IListType castList)
                    {
                        var lcf = new ListConstructorFunction(castList, _env.NamespaceResolver, allowEmpty);
                        return new StaticFunctionCall(lcf, [lhs]);
                    }
                    break;
                default:
                    throw new ArgumentException(op.ToString(), nameof(op));
            }
            throw new XPathException("Cannot cast to " + type.GetType(), "XPST0051");
        }
        throw new XPathException("Casting to list or union types requires XPath 3.0 to be enabled", "XPST0051");
    }

    /// <summary>Parses a <c>typeswitch</c> expression, which XPath doesn't allow.</summary>
    /// <returns>Never returns in XPath.</returns>
    /// <exception cref="XPathException">Always, in XPath.</exception>
    protected virtual Expression ParseTypeswitchExpression()
    {
        Grumble("typeswitch is not allowed in XPath");
        return new ErrorExpression();
    }

    /// <summary>Parses a <c>switch</c> expression, which XPath doesn't allow.</summary>
    /// <returns>Never returns in XPath.</returns>
    /// <exception cref="XPathException">Always, in XPath.</exception>
    protected virtual Expression ParseSwitchExpression()
    {
        Grumble("switch is not allowed in XPath");
        return new ErrorExpression();
    }

    /// <summary>Parses a <c>validate</c> expression, which XPath doesn't allow.</summary>
    /// <returns>Never returns in XPath.</returns>
    /// <exception cref="XPathException">Always, in XPath.</exception>
    protected virtual Expression ParseValidateExpression()
    {
        Grumble("validate{} expressions are not allowed in XPath");
        return new ErrorExpression();
    }

    /// <summary>Parses an extension expression, which XPath doesn't allow.</summary>
    /// <returns>Never returns in XPath.</returns>
    /// <exception cref="XPathException">Always, in XPath.</exception>
    protected virtual Expression ParseExtensionExpression()
    {
        Grumble("extension expressions (#...#) are not allowed in XPath");
        return new ErrorExpression();
    }

    /// <summary>Parses a string constructor, which XPath doesn't allow.</summary>
    /// <returns>Never returns in XPath.</returns>
    /// <exception cref="XPathException">Always, in XPath.</exception>
    protected virtual Expression ParseStringConstructor()
    {
        Grumble("String constructor expressions are allowed only in XQuery, not in XPath");
        return new ErrorExpression();
    }

    /// <summary>Parses a <c>try</c>/<c>catch</c> expression, which XPath doesn't allow.</summary>
    /// <returns>Never returns in XPath.</returns>
    /// <exception cref="XPathException">Always, in XPath.</exception>
    protected virtual Expression ParseTryCatchExpression()
    {
        Grumble("try/catch expressions are not allowed in XPath");
        return new ErrorExpression();
    }

    /// <summary>Parses a <c>for</c> or <c>let</c> expression.</summary>
    /// <returns>The expression.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    protected virtual Expression ParseFLWORExpression()
    {
        if (IsKeyword("let") && LanguageVersion < 30)
        {
            Grumble("'let' is not permitted in XPath 2.0");
        }
        return IsKeyword("let") ? ParseLetExpression() : ParseForExpression();
    }

    // The Java's 4.0 branches (for member/key/value, positional variables, "as" clauses and
    // chained clauses without "return") aren't ported: XPath 4.0 needs Saxon-PE.
    private Expression ParseForExpression()
    {
        var second = T.PeekAhead();
        if (IsKeyword(second, "sliding") || IsKeyword(second, "tumbling"))
        {
            Grumble("sliding/tumbling windows can only be used in XQuery");
        }
        if (IsKeyword(second, "member") || IsKeyword(second, "key") || IsKeyword(second, "value"))
        {
            Grumble("'for member/key/value' requires XPath 4.0 to be enabled");
        }
        var clauses = 0;
        ForExpression? first = null;
        ForExpression? previous = null;
        do
        {
            var offset = T.CurrentTokenStartOffset;
            var result = new ForExpression();
            SetLocation(result, offset);
            NextToken();
            result.VariableQName = ReadVariableName();
            ReadKeyword("in");
            result.RequiredType = SequenceType.SingleItem;
            result.Sequence = ParseExprSingle();
            DeclareRangeVariable(result);
            clauses++;
            if (previous is null)
            {
                first = result;
            }
            else
            {
                previous.Action = MakeTracer(result, result.VariableQName);
            }
            previous = result;
        }
        while (T.CurrentToken == Token.Comma);
        if (!TryKeyword("return"))
        {
            Grumble("In 'for' expression, expected ',', 'for', 'let', or 'return', but found " + T.CurrentToken);
        }
        previous!.Action = ParseExprSingle();
        for (var i = 0; i < clauses; i++)
        {
            UndeclareRangeVariable();
        }
        return MakeTracer(first!, first!.VariableQName);
    }

    // The Java's 4.0 branches (destructuring, "as" clauses, chained "let" and "for") aren't ported.
    private Expression ParseLetExpression()
    {
        var clauses = 0;
        Assignation? first = null;
        Assignation? previous = null;
        do
        {
            var offset = T.CurrentTokenStartOffset;
            NextToken();
            ReadToken(Token.Dollar);
            var name = ReadName();
            var v = MakeStructuredQName(name, NamespaceUri.Null);
            var clause = new LetExpression { RequiredType = SequenceType.AnySequence };
            clauses++;
            SetLocation(clause, offset);
            clause.VariableQName = v;
            ReadToken(Token.ColonEquals);
            clause.Sequence = ParseExprSingle();
            DeclareRangeVariable(clause);
            if (previous is null)
            {
                first = clause;
            }
            else
            {
                previous.Action = clause;
            }
            previous = clause;
        }
        while (T.CurrentToken == Token.Comma);
        ReadKeyword("return");
        previous!.Action = ParseExprSingle();
        for (var i = 0; i < clauses; i++)
        {
            UndeclareRangeVariable();
        }
        return MakeTracer(first!, first!.VariableQName);
    }

    // "as" on a quantified variable is XQuery or 4.0, neither of which is ported.
    private Expression ParseQuantifiedExpression()
    {
        var clauses = 0;
        var isSome = IsKeyword("some");
        QuantifiedExpression? first = null;
        QuantifiedExpression? previous = null;
        do
        {
            var offset = T.CurrentTokenStartOffset;
            NextToken();
            var v = ReadVariableName();
            clauses++;
            var q = new QuantifiedExpression
            {
                VariableQName = v,
                RequiredType = SequenceType.SingleItem,
                Operator = isSome ? QuantifiedExpression.Qualifier.Some : QuantifiedExpression.Qualifier.Every,
            };
            SetLocation(q, offset);
            if (IsKeyword("as") && (Language == ParsedLanguage.XQuery || LanguageVersion >= 40))
            {
                // XQuery and XPath 4.0 allow an "as" clause
                NextToken();
                var type = ParseSequenceType();
                if (type.Cardinality != StaticProperty.ExactlyOne)
                {
                    Warning("Occurrence indicator on singleton range variable has no effect", "SXWN9039");
                    type = SequenceType.MakeSequenceType(type.PrimaryType, StaticProperty.ExactlyOne);
                }
                q.RequiredType = type;
            }
            ReadKeyword("in");
            q.Sequence = ParseExprSingle();
            DeclareRangeVariable(q);
            if (previous is not null)
            {
                previous.Action = q;
            }
            else
            {
                first = q;
            }
            previous = q;
        }
        while (T.CurrentToken == Token.Comma);
        ReadKeyword("satisfies");
        previous!.Action = ParseExprSingle();
        for (var i = 0; i < clauses; i++)
        {
            UndeclareRangeVariable();
        }
        return MakeTracer(first!, first!.VariableQName);
    }

    private Expression ParseIfExpression()
    {
        var ifoffset = T.CurrentTokenStartOffset;
        NextToken();
        ReadToken(Token.LParen);
        var condition = ParseExpression();
        ReadToken(Token.RParen);
        var thenoffset = T.CurrentTokenStartOffset;
        if (T.CurrentToken == Token.LCurly)
        {
            CheckLanguageVersion40("curly braces in an `if` expression");
        }
        ReadKeyword("then");
        var thenExp = MakeTracer(ParseExprSingle(), null);
        SetLocation(thenExp, thenoffset);
        var elseoffset = T.CurrentTokenStartOffset;
        ReadKeyword("else");
        var elseExp = MakeTracer(ParseExprSingle(), null);
        SetLocation(elseExp, elseoffset);
        var ifExp = Choose.MakeConditional(condition, thenExp, elseExp);
        SetLocation(ifExp, ifoffset);
        return MakeTracer(ifExp, null);
    }

    private void CheckAllowedType(BuiltInAtomicType type)
    {
        var s = WhyDisallowedType(type);
        if (s is not null)
        {
            Grumble(s, "XPST0080");
        }
    }

    /// <summary>Why a built-in type can't be used, or null if it can.</summary>
    /// <param name="type">The type.</param>
    /// <returns>The reason, or null.</returns>
    /// <remarks>
    /// The Java rejects XSD 1.1 types when the configuration is set to XSD 1.0. The port's
    /// configuration is always XSD 1.1 (the Java's default), so nothing is rejected.
    /// </remarks>
    public static string? WhyDisallowedType(BuiltInAtomicType type)
    {
        _ = type;
        return null;
    }

    private ICastingTarget GetSimpleType(string qname)
    {
        if (ScanOnly)
        {
            return BuiltInAtomicType.String;
        }
        StructuredQName sq;
        try
        {
            sq = QNames.Parse(qname, _env.DefaultElementNamespace);
        }
        catch (XPathException e)
        {
            Grumble(e.Message, e.ErrorCodeQName);
            throw;
        }
        var uri = sq.NamespaceUri;
        var local = sq.LocalPart;
        if (uri.Equals(NamespaceUri.Schema))
        {
            var target = SaxonType.GetBuiltInSimpleType(uri, local);
            if (target is null)
            {
                Grumble("Unknown simple type " + qname, LanguageVersion >= 30 ? "XQST0052" : "XPST0051");
            }
            else if (target is not ICastingTarget)
            {
                Grumble("Unsuitable type for cast: " + target.Description, "XPST0080");
            }
            var ct = (ICastingTarget)target!;
            if (ct is BuiltInAtomicType bat)
            {
                CheckAllowedType(bat);
            }
            return ct;
        }
        // Saxon-HE has no imported schema, so no other type names are known. (The Java also
        // recognizes .NET external object types here; extension types aren't ported.)
        Grumble("Unknown simple type " + qname, LanguageVersion >= 30 ? "XQST0052" : "XPST0051");
        return BuiltInAtomicType.AnyAtomic;
    }

    /// <summary>
    /// Parses a SequenceType: an item type and an occurrence indicator, or
    /// <c>empty-sequence()</c>.
    /// </summary>
    /// <returns>The sequence type.</returns>
    /// <exception cref="XPathException">A syntax or static error.</exception>
    public SequenceType ParseSequenceType()
    {
        if (IsKeyword("empty-sequence"))
        {
            NextToken();
            ReadToken(Token.LParen);
            ReadToken(Token.RParen);
            return SequenceType.EmptySequence;
        }
        var primaryType = ParseItemType();
        var occurrenceFlag = ParseOccurrenceIndicator();
        return SequenceType.MakeSequenceType(primaryType, occurrenceFlag);
    }

    /// <summary>
    /// Parses a SequenceType written on its own, such as an XSLT <c>as</c> attribute.
    /// (Java <c>parseSequenceType(String, StaticContext)</c>.)
    /// </summary>
    /// <param name="input">The text of the sequence type.</param>
    /// <param name="env">The static context.</param>
    /// <returns>The sequence type.</returns>
    /// <exception cref="XPathException">A syntax or static error.</exception>
    public SequenceType ParseSequenceType(string input, IStaticContext env)
    {
        _env = env ?? throw new ArgumentNullException(nameof(env));
        SetLanguage(ParsedLanguage.SequenceType, env.XPathVersion);
        if (_qNameParser is null)
        {
            _qNameParser = new QNameParser(env.NamespaceResolver);
            if (LanguageVersion >= 30)
            {
                _qNameParser = _qNameParser.WithAcceptEQName(true, LanguageVersion);
            }
        }
        _t = new Tokenizer
        {
            LanguageLevel = LanguageVersion,
            AllowSaxonExtensions = env.Configuration.AllowSyntaxExtensions || LanguageVersion == 40,
        };
        return ParseWholeSequenceType(input);
    }

    /// <summary>
    /// Parses a SequenceType that may use Saxon's extended item types, such as a
    /// <c>saxon:as</c> attribute. (Java <c>parseExtendedSequenceType</c>.)
    /// </summary>
    /// <param name="input">The text of the sequence type.</param>
    /// <param name="env">The static context.</param>
    /// <returns>The sequence type.</returns>
    /// <exception cref="XPathException">A syntax or static error.</exception>
    public SequenceType ParseExtendedSequenceType(string input, IStaticContext env)
    {
        _env = env ?? throw new ArgumentNullException(nameof(env));
        Language = ParsedLanguage.ExtendedItemType;
        LanguageVersion = 40;
        _t = new Tokenizer { LanguageLevel = 40, AllowSaxonExtensions = true };
        return ParseWholeSequenceType(input);
    }

    /// <summary>
    /// Parses an ItemType written on its own. (Java <c>parseItemType(String, StaticContext)</c>.)
    /// </summary>
    /// <param name="input">The text of the item type.</param>
    /// <param name="env">The static context.</param>
    /// <returns>The item type.</returns>
    /// <exception cref="XPathException">A syntax or static error.</exception>
    public IItemType ParseItemType(string input, IStaticContext env)
    {
        _env = env ?? throw new ArgumentNullException(nameof(env));
        _t = new Tokenizer();
        LanguageVersion = _t.LanguageLevel = env.XPathVersion;
        try
        {
            _t.Tokenize(input, 0, -1);
        }
        catch (XPathException err)
        {
            Grumble(err.Message);
        }
        var req = ParseItemType();
        if (_t.CurrentToken != Token.Eof)
        {
            Grumble("Unexpected token " + CurrentTokenDisplay() + " beyond end of ItemType");
        }
        return req;
    }

    private SequenceType ParseWholeSequenceType(string input)
    {
        try
        {
            _t!.Tokenize(input, 0, -1);
        }
        catch (XPathException err)
        {
            Grumble(err.Message);
        }
        var req = ParseSequenceType();
        if (_t!.CurrentToken != Token.Eof)
        {
            Grumble("Unexpected token " + CurrentTokenDisplay() + " beyond end of SequenceType");
        }
        return req;
    }

    /// <summary>Parses an optional occurrence indicator (<c>*</c>, <c>+</c> or <c>?</c>).</summary>
    /// <returns>The cardinality it stands for (exactly one if there is none).</returns>
    public int ParseOccurrenceIndicator()
    {
        int occurrenceFlag;
        var tok = T.CurrentToken;
        if (tok == Token.Star)
        {
            occurrenceFlag = StaticProperty.AllowsZeroOrMore;
            NextToken();
        }
        else if (tok == Token.Plus)
        {
            occurrenceFlag = StaticProperty.AllowsOneOrMore;
            NextToken();
        }
        else if (tok == Token.QMark)
        {
            occurrenceFlag = StaticProperty.AllowsZeroOrOne;
            NextToken();
        }
        else
        {
            occurrenceFlag = StaticProperty.ExactlyOne;
        }
        return occurrenceFlag;
    }

    /// <summary>Parses an ItemType.</summary>
    /// <returns>The item type.</returns>
    /// <exception cref="XPathException">A syntax or static error.</exception>
    /// <remarks>
    /// XPath 4.0's types (<c>gnode()</c>, <c>jnode()</c>, <c>fn()</c>, records, enumerations,
    /// choices and type aliases) need Saxon-PE, so they aren't ported.
    /// </remarks>
    public IItemType ParseItemType()
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep, MakeLocation());
        if (T.CurrentToken == Token.LParen)
        {
            return ParseParenthesizedItemType();
        }
        if (T.CurrentToken is NameToken)
        {
            var typeName = T.CurrentName();
            if (T.PeekAhead() == Token.LParen)
            {
                return ParseKeywordItemType();
            }
            var primaryType = GetPlainType(typeName);
            NextToken();
            return primaryType;
        }
        if (T.CurrentToken == Token.Percent)
        {
            // Annotation assertions (XQuery; XPath's parseAnnotationsList grumbles). The port
            // drops them: the only handler, XQuery's, says every function satisfies them.
            _ = ParseAnnotationsList();
            if ((IsKeyword("function") || IsKeyword("fn")) && T.PeekAhead() == Token.LParen)
            {
                return ParseFunctionItemType();
            }
            Grumble("Expected 'function(...)' to follow annotation assertions, found " + T.CurrentToken);
        }
        Grumble("Expected type name in ItemType, found " + T.CurrentToken);
        return BuiltInAtomicType.AnyAtomic;
    }

    /// <summary>Parses the annotations of a declaration, inline function or function type, which XPath doesn't allow.</summary>
    /// <returns>The annotations.</returns>
    /// <exception cref="XPathException">Always, in XPath.</exception>
    protected virtual Query.AnnotationList ParseAnnotationsList()
    {
        Grumble("Function annotations are not allowed in XPath");
        return Query.AnnotationList.Empty;
    }

    /// <summary>
    /// Parses a function type, <c>function(*)</c> or <c>function(A, B) as R</c>; the current
    /// token is <c>function</c>.
    /// </summary>
    /// <returns>The type.</returns>
    /// <exception cref="XPathException">A syntax error.</exception>
    /// <remarks>Not ported: annotation assertions (XPath has none) and XPath 4.0's parameter names.</remarks>
    protected IItemType ParseFunctionItemType()
    {
        NextToken();
        ReadToken(Token.LParen);
        var argTypes = new List<SequenceType>(3);
        if (T.CurrentToken == Token.Star)
        {
            NextToken();
            ReadToken(Token.RParen);
            return AnyFunctionType.Instance;
        }
        while (T.CurrentToken != Token.RParen)
        {
            var arg = ParseSequenceType();
            argTypes.Add(arg);
            if (T.CurrentToken == Token.RParen)
            {
                break;
            }
            if (T.CurrentToken == Token.Comma)
            {
                NextToken();
            }
            else
            {
                Grumble("Expected ',' or ')' after function argument type, found '" + T.CurrentToken + '\'');
            }
        }
        NextToken();
        if (TryKeyword("as"))
        {
            var resultType = ParseSequenceType();
            return new SpecificFunctionType(argTypes.ToArray(), resultType);
        }
        if (argTypes.Count > 0)
        {
            Grumble("Result type must be given if an argument type is given: expected 'as (type)'");
        }
        else
        {
            Grumble("function() is no longer allowed for a general function type: must be function(*)");
        }
        return AnyFunctionType.Instance;
    }

    private IItemType ParseKeywordItemType()
    {
        var kindName = ExpectName();
        switch (kindName)
        {
            case "item":
                NextToken();
                ReadToken(Token.LParen);
                ReadToken(Token.RParen);
                return AnyItemType.Instance;
            case "gnode":
                CheckLanguageVersion40("gnode() item type");
                throw new InvalidOperationException();
            case "node":
            case "element":
            case "attribute":
            case "text":
            case "comment":
            case "processing-instruction":
            case "document-node":
            case "namespace-node":
            case "schema-element":
            case "schema-attribute":
                return ParseKindTest(true);
            case "jnode":
                CheckLanguageVersion40("jnode() item type");
                throw new InvalidOperationException();
            case "map":
                return ParseMapItemType();
            case "array":
                return ParseArrayItemType();
            case "fn":
                CheckLanguageVersion40();
                throw new InvalidOperationException();
            case "function":
                CheckLanguageVersion30();
                return ParseFunctionItemType();
            case "record":
                CheckLanguageVersion40("a record type");
                throw new InvalidOperationException();
            case "enum":
                CheckLanguageVersion40("an enumeration type");
                throw new InvalidOperationException();
            default:
                Grumble("Unknown item kind " + kindName);
                throw new InvalidOperationException();
        }
    }

    private IItemType ParseParenthesizedItemType()
    {
        if (LanguageVersion < 30)
        {
            Grumble("Parenthesized item types require 3.0 to be enabled");
        }
        NextToken();
        var type = ParseItemType();
        // A choice of item types, "(A | B)", is XPath 4.0, which needs Saxon-PE.
        ReadToken(Token.RParen);
        return type;
    }

    /// <summary>The item type a name stands for in a SequenceType: an atomic or other plain type.</summary>
    /// <param name="qname">The lexical name.</param>
    /// <exception cref="XPathException">The name isn't a known plain type (XPST0051).</exception>
    private IItemType GetPlainType(string qname)
    {
        if (ScanOnly)
        {
            return BuiltInAtomicType.String;
        }
        StructuredQName sq;
        try
        {
            sq = QNames.Parse(qname, _env.DefaultElementNamespace);
        }
        catch (XPathException e)
        {
            Grumble(e.Message, e.ErrorCodeQName);
            throw;
        }
        return GetPlainType(sq);
    }

    /// <summary>The item type a name stands for in a SequenceType: an atomic or other plain type.</summary>
    /// <param name="sq">The name.</param>
    /// <exception cref="XPathException">The name isn't a known plain type (XPST0051).</exception>
    /// <remarks>
    /// Saxon-HE has no imported schema, so only the built-in types in the XML Schema namespace
    /// are known, and .NET types in the <c>clitype</c> namespace (external object types). (The
    /// Java also knows Java classes in the <c>java-type</c> namespace, and XPath 4.0's record
    /// types and type aliases; they aren't ported.)
    /// </remarks>
    public IItemType GetPlainType(StructuredQName sq)
    {
        if (sq is null)
        {
            throw new ArgumentNullException(nameof(sq));
        }
        var uri = sq.NamespaceUri;
        if (uri.IsEmpty)
        {
            uri = _env.DefaultElementNamespace;
        }
        var local = sq.LocalPart;
        var qname = sq.DisplayName;
        if (uri.Equals(NamespaceUri.Schema))
        {
            var t = SaxonType.GetBuiltInItemType(uri, local);
            if (t is null)
            {
                Grumble("Unknown atomic type " + qname, "XPST0051");
                throw new InvalidOperationException();
            }
            if (t is ErrorType)
            {
                return t;
            }
            if (t is BuiltInAtomicType bat)
            {
                CheckAllowedType(bat);
                return t;
            }
            if (t.IsPlainType)
            {
                return t;
            }
            Grumble("The type " + qname + " is not atomic", "XPST0051");
            throw new InvalidOperationException();
        }
        if (uri.Equals(NamespaceUri.JavaType))
        {
            // The port has no Java classes.
            Grumble("Unknown Java class " + local, "XPST0051");
            return AnyItemType.Instance;
        }
        if (uri.Equals(NamespaceUri.DotNetType))
        {
            // The Java asks the platform (Saxonica's .NET product); the port finds the .NET type.
            var theType = DotNetExternalObjectType.FindType(DotNetExternalObjectType.LocalNameToTypeName(local));
            if (theType is null)
            {
                Grumble("Unknown .NET type " + local, "XPST0051");
                return AnyItemType.Instance;
            }
            lock (_env.Configuration)
            {
                return DotNetExternalObjectType.Of(theType);
            }
        }
        Grumble("Unknown simple type " + qname, "XPST0051");
        return BuiltInAtomicType.AnyAtomic;
    }

    private Expression ParseUnaryExpression()
    {
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep, MakeLocation());
        Expression? exp = null;
        if (T.CurrentToken == Token.Minus)
        {
            NextToken();
            var operand = ParseUnaryExpression();
            exp = MakeUnaryExpression(OperatorSymbol.Negate, operand);
        }
        else if (T.CurrentToken == Token.Plus)
        {
            NextToken();
            var operand = ParseUnaryExpression();
            exp = MakeUnaryExpression(OperatorSymbol.Plus, operand);
        }
        else if (T.CurrentToken is PragmaToken)
        {
            exp = ParseExtensionExpression();
        }
        else if (IsKeyword("validate"))
        {
            var second = T.PeekAhead();
            if (second == Token.LCurly || IsKeyword(second, "strict") || IsKeyword(second, "lax") || IsKeyword(second, "type"))
            {
                exp = ParseValidateExpression();
            }
        }
        exp ??= ParseSimpleMappingExpression();
        SetLocation(exp);
        return exp;
    }

    private Expression MakeUnaryExpression(OperatorSymbol op, Expression operand)
    {
        if (Literal.IsAtomic(operand))
        {
            var val = (AtomicValue)((Literal)operand).GroundedValue;
            if (val is NumericValue num)
            {
                if (_env.IsInBackwardsCompatibleMode)
                {
                    num = new DoubleValue(num.ToDouble());
                }
                var value = op == OperatorSymbol.Negate ? num.Negate() : num;
                return Literal.MakeLiteral(value);
            }
        }
        return _env.Configuration.GetTypeChecker(_env.IsInBackwardsCompatibleMode).MakeArithmeticExpression(
            Literal.MakeLiteral(Int64Value.Zero), op, operand);
    }

    /// <summary>Whether the current token can start a relative path.</summary>
    protected virtual bool AtStartOfRelativePath()
    {
        var tok = T.CurrentToken;
        return tok is NameToken
               || tok == Token.At
               || tok == Token.Star
               || tok == Token.Dot
               || tok == Token.DotDot
               || tok == Token.LParen
               || tok == Token.Dollar
               || tok == Token.QMark
               || tok == Token.LSqB
               || tok == Token.LCurly
               || tok is PragmaToken
               || tok is StringLiteralToken
               || tok is NumericLiteralToken
               || tok is WildcardToken
               || tok is StringTemplateToken;
    }

    /// <summary>Parses a path expression, which may start with <c>/</c> or <c>//</c>.</summary>
    /// <returns>The expression.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    protected virtual Expression ParsePathExpression()
    {
        var offset = T.CurrentTokenStartOffset;
        if (T.CurrentToken == Token.Slash)
        {
            NextToken();
            var start = new RootExpression();
            SetLocation(start);
            if (AtStartOfRelativePath())
            {
                var path = ParseRemainingPath(start);
                SetLocation(path, offset);
                return path;
            }
            return start;
        }
        if (T.CurrentToken == Token.SlashSlash)
        {
            NextToken();
            var start2 = new RootExpression();
            SetLocation(start2, offset);
            var axisExp = new AxisExpression(AxisInfo.DescendantOrSelf, null);
            SetLocation(axisExp, offset);
            var slashExp = ExpressionTool.MakePathExpression(start2, axisExp);
            SetLocation(slashExp, offset);
            var exp = ParseRemainingPath(slashExp);
            SetLocation(exp, offset);
            return exp;
        }
        if (T.CurrentToken is NameToken && T.PeekAhead() != Token.LParen && T.PeekAhead() != Token.Hash)
        {
            var name = T.CurrentName();
            if (name is "true" or "false")
            {
                Warning("The expression is looking for a child element named '" + name +
                        "' - perhaps " + name + "() was intended? To avoid this warning, use child::" +
                        name + " or ./" + name + ".", "SXWN9040");
            }
            else if (T.CurrentToken.OperatorSymbol != OperatorSymbol.NotAnOperator
                     && Language != ParsedLanguage.XsltPattern
                     && (offset > 0 || T.PeekAhead() != Token.Eof))
            {
                Warning("The keyword '" + name + "' in this context means 'child::" + name +
                        "'. If this was intended, use 'child::" + name + "' or './" + name + "' to avoid this warning.", "SXWN9040");
            }
        }
        return ParseRelativePath();
    }

    /// <summary>Parses a simple mapping expression (the <c>!</c> operator).</summary>
    /// <returns>The expression.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    protected virtual Expression ParseSimpleMappingExpression()
    {
        var offset = T.CurrentTokenStartOffset;
        var exp = ParsePathExpression();
        while (T.CurrentToken == Token.Bang)
        {
            if (LanguageVersion < 30)
            {
                Grumble("XPath '!' operator requires XPath 3.0 to be enabled");
            }
            NextToken();
            var next = ParsePathExpression();
            exp = new ForEach(exp, next);
            SetLocation(exp, offset);
        }
        return exp;
    }

    /// <summary>Parses a relative path: steps separated by <c>/</c> or <c>//</c>.</summary>
    /// <returns>The expression.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    protected virtual Expression ParseRelativePath()
    {
        var offset = T.CurrentTokenStartOffset;
        var exp = ParseStepExpression(Language == ParsedLanguage.XsltPattern);
        while (T.CurrentToken == Token.Slash || T.CurrentToken == Token.SlashSlash)
        {
            var op = T.CurrentToken;
            NextToken();
            var next = ParseStepExpression(false);
            if (op == Token.Slash)
            {
                exp = new HomogeneityChecker(new SlashExpression(exp, next));
            }
            else
            {
                // An implicit descendant-or-self::node() step.
                var ae = new AxisExpression(AxisInfo.DescendantOrSelf, null);
                SetLocation(ae, offset);
                var one = ExpressionTool.MakePathExpression(exp, ae);
                SetLocation(one, offset);
                exp = ExpressionTool.MakePathExpression(one, next);
                exp = new HomogeneityChecker(exp);
            }
            SetLocation(exp, offset);
        }
        return exp;
    }

    /// <summary>
    /// Parses the remaining steps of a path that starts with <c>/</c> or <c>//</c>, after the
    /// token that follows the slash has been read.
    /// </summary>
    /// <param name="start">The implicit start: the root, or the root's descendants-or-self.</param>
    /// <returns>The path expression.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    protected virtual Expression ParseRemainingPath(Expression start)
    {
        var offset = T.CurrentTokenStartOffset;
        var exp = start;
        var op = Token.Slash;
        while (true)
        {
            var next = ParseStepExpression(false);
            if (op == Token.Slash)
            {
                exp = new HomogeneityChecker(new SlashExpression(exp, next));
            }
            else if (op == Token.SlashSlash)
            {
                var descOrSelf = new AxisExpression(AxisInfo.DescendantOrSelf, null);
                SetLocation(descOrSelf);
                var step = ExpressionTool.MakePathExpression(descOrSelf, next);
                SetLocation(step);
                exp = ExpressionTool.MakePathExpression(exp, step);
                exp = new HomogeneityChecker(exp);
            }
            else
            {
                if (LanguageVersion < 30)
                {
                    Grumble("XPath '!' operator requires XPath 3.0 to be enabled");
                }
                exp = new ForEach(exp, next);
            }
            SetLocation(exp, offset);
            op = T.CurrentToken;
            if (op != Token.Slash && op != Token.SlashSlash && op != Token.Bang)
            {
                break;
            }
            NextToken();
        }
        return exp;
    }

    /// <summary>Parses a step, with any predicates.</summary>
    /// <param name="firstInPattern">Whether this is the first step of an XSLT pattern.</param>
    /// <returns>The expression.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    protected virtual Expression ParseStepExpression(bool firstInPattern)
    {
        var step = ParseBasicStep(firstInPattern);
        var isAxisStep = step is AxisExpression;
        var reverse = isAxisStep && !AxisInfo.IsForwards[((AxisExpression)step).Axis];
        while (true)
        {
            if (T.CurrentToken == Token.LSqB)
            {
                step = ParsePredicate(step);
            }
            else if (!isAxisStep && T.CurrentToken == Token.LParen)
            {
                step = ParseDynamicFunctionCall(step, null);
                SetLocation(step);
            }
            else if (!isAxisStep && T.CurrentToken == Token.QMark)
            {
                step = ParseLookup(step);
                SetLocation(step);
            }
            else if (!isAxisStep && T.CurrentToken == Token.MethodCall)
            {
                // Method calls (?>) are XPath 4.0.
                CheckLanguageVersion40("method calls ( ?> operator )");
                throw new InvalidOperationException();
            }
            else if (!isAxisStep && T.CurrentToken == Token.QMarkLSqB)
            {
                Grumble("The `?[...]` syntax to filter maps and arrays has been dropped from the draft 4.0 specifications");
            }
            else
            {
                break;
            }
        }
        if (reverse)
        {
            // An axis step delivers nodes in axis order, so that positional predicates such as
            // preceding-sibling::x[1] work; XPath wants them in document order, so the step is
            // wrapped in reverse(). The call is removed later if the predicate selects one node.
            var rsc = _env.MakeRetainedStaticContext();
            step = SystemFunction.MakeCall("reverse", rsc, step);
        }
        return step;
    }

    /// <summary>Parses a predicate and applies it to a step.</summary>
    /// <param name="step">The step.</param>
    /// <returns>The filter expression.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    protected Expression ParsePredicate(Expression step)
    {
        NextToken();
        var predicate = ParsePredicate();
        if (Literal.IsConstantZero(predicate))
        {
            Warning("Positions are numbered from one; the predicate [0] selects nothing", "SXWN9046");
        }
        ReadToken(Token.RSqB);
        step = new FilterExpression(step, predicate);
        SetLocation(step);
        return step;
    }

    /// <summary>Parses the expression inside a predicate.</summary>
    /// <returns>The expression.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    protected virtual Expression ParsePredicate() => ParseExpression();

    /// <summary>
    /// Parses a basic step: a literal, variable reference, parenthesized expression, context item,
    /// or axis step.
    /// </summary>
    /// <param name="firstInPattern">Whether this is the first step of an XSLT pattern.</param>
    /// <returns>The expression.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    protected virtual Expression ParseBasicStep(bool firstInPattern)
    {
        var token = T.CurrentToken;
        if (token is StringLiteralToken)
        {
            return ParseStringLiteral(true);
        }
        if (token is NumericLiteralToken)
        {
            return ParseNumericLiteral(true);
        }
        if (token is NameToken)
        {
            if (T.PeekAhead() == Token.LParen)
            {
                var name = T.CurrentName();
                switch (name)
                {
                    case "namespace-node":
                        {
                            if (LanguageVersion < 30)
                            {
                                return ParseFunctionCall(name);
                            }
                            TestPermittedAxis(AxisInfo.Namespace, "XQST0134");
                            NextToken();
                            ReadToken(Token.LParen);
                            ReadToken(Token.RParen);
                            var nsExp = new AxisExpression(AxisInfo.Namespace, NodeKindType.Namespace);
                            SetLocation(nsExp);
                            return nsExp;
                        }
                    case "node":
                    case "schema-element":
                    case "processing-instruction":
                    case "document-node":
                    case "comment":
                    case "element":
                    case "text":
                        {
                            var nodeTest = ParseNodeTest(SaxonType.Element);
                            var defaultAxis = firstInPattern && name == "document-node" ? AxisInfo.Self : AxisInfo.Child;
                            if (firstInPattern && defaultAxis == AxisInfo.Child && name == "node")
                            {
                                nodeTest = MultipleNodeKindTest.ChildNode;
                            }
                            var ae = new AxisExpression(defaultAxis, nodeTest);
                            SetLocation(ae);
                            return ae;
                        }
                    case "jnode":
                    case "gnode":
                    case "get":
                    case "fn":
                        // All XPath 4.0 constructs (Saxon-PE); in 3.1 they're function names.
                        return ParseFunctionCall(name);
                    case "attribute":
                    case "schema-attribute":
                        {
                            var attNodeTest = ParseNodeTest(SaxonType.Attribute);
                            var ae = new AxisExpression(AxisInfo.Attribute, attNodeTest);
                            SetLocation(ae);
                            return ae;
                        }
                    case "function":
                        NotAllowedInPattern();
                        return ParseInlineFunction();
                    default:
                        return ParseFunctionCall(name);
                }
            }
            if (T.PeekAhead() == Token.LCurly)
            {
                NotAllowedInPattern();
                var name = T.CurrentName();
                switch (name)
                {
                    case "map":
                        NextToken();
                        Expect(Token.LCurly);
                        return ParseMapConstructor();
                    case "array":
                        NextToken();
                        Expect(Token.LCurly);
                        return ParseArrayCurlyConstructor();
                    case "function":
                    case "fn":
                        throw new NotSupportedException("Focus functions aren't ported yet");
                    case "ordered":
                    case "unordered":
                        {
                            NextToken();
                            ReadToken(Token.LCurly);
                            if (T.CurrentToken == Token.RCurly)
                            {
                                NextToken();
                                return Literal.MakeEmptySequence();
                            }
                            var wrapped = ParseExpression();
                            ReadToken(Token.RCurly);
                            return wrapped;
                        }
                    case "document":
                    case "element":
                    case "attribute":
                    case "namespace":
                    case "text":
                    case "comment":
                    case "processing-instruction":
                        return ParseComputedNodeConstructor();
                    default:
                        Grumble("Unrecognized construct " + name + "{...}");
                        return new ErrorExpression();
                }
            }
            if (T.PeekAhead() == Token.Hash)
            {
                var checkPoint = T.CheckPoint();
                NextToken();
                var nextButOne = T.PeekAhead();
                T.RollbackTo(checkPoint);
                if (nextButOne is NumericLiteralToken)
                {
                    return ParseNamedFunctionReference();
                }
                return ParseComputedNodeConstructor();
            }
            if (T.PeekAhead() == Token.ColonColon)
            {
                int axis;
                try
                {
                    axis = AxisInfo.GetAxisNumber(T.CurrentName());
                }
                catch (XPathException err)
                {
                    Grumble(err.Message);
                    axis = AxisInfo.Child;
                }
                TestPermittedAxis(axis, "XPST0003");
                var principalNodeType = AxisInfo.PrincipalNodeType[axis];
                NextToken();
                ReadToken(Token.ColonColon);
                var nodeTest = ParseNodeTest(principalNodeType);
                var ae = new AxisExpression(axis, nodeTest);
                SetLocation(ae);
                return ae;
            }
            if (IsMaybeNamedConstructor())
            {
                // The Java also parses XQuery 4.0's deep update ("update map", "update array")
                // here; it isn't ported, and IsMaybeNamedConstructor doesn't allow it.
                var kind = T.CurrentName();
                if (kind is "element" or "attribute" or "processing-instruction" or "namespace")
                {
                    var checkPoint = T.CheckPoint();
                    NextToken();
                    var nextButOne = T.PeekAhead();
                    T.RollbackTo(checkPoint);
                    if (nextButOne == Token.LCurly)
                    {
                        return ParseComputedNodeConstructor();
                    }
                }
            }
            else if (T.PeekAhead() is StringLiteralToken)
            {
                var kind = T.CurrentName();
                if (kind is "element" or "attribute" or "processing-instruction" or "namespace")
                {
                    var checkPoint = T.CheckPoint();
                    NextToken();
                    var nextButOne = T.PeekAhead();
                    T.RollbackTo(checkPoint);
                    if (nextButOne == Token.LCurly)
                    {
                        return ParseComputedNodeConstructor();
                    }
                }
            }
            var resultExpr = new AxisExpression(AxisInfo.Child, ParseNodeTest(SaxonType.Element));
            SetLocation(resultExpr);
            return resultExpr;
        }
        if (token is WildcardToken wildcard)
        {
            var test = GetQNameTestForWildcard(wildcard);
            var nodeTest = new NamedXNodeType(SaxonType.Element, test, _env.Configuration);
            var ae = new AxisExpression(AxisInfo.Child, nodeTest);
            SetLocation(ae);
            NextToken();
            return ae;
        }
        if (token == Token.Dot)
        {
            NextToken();
            Expression cie = new ContextItemExpression();
            SetLocation(cie);
            return cie;
        }
        if (token == Token.Dollar)
        {
            var offset = T.CurrentTokenStartOffset;
            var variableName = ParseEQName();
            return ResolveVariableReference(offset, variableName);
        }
        if (token == Token.DotDot)
        {
            NextToken();
            Expression pne = new AxisExpression(AxisInfo.Parent, null);
            SetLocation(pne);
            return pne;
        }
        if (token == Token.Star)
        {
            NextToken();
            var ae = new AxisExpression(AxisInfo.Child, new NodeTestStar(SaxonType.Element));
            SetLocation(ae);
            return ae;
        }
        if (token == Token.LParen)
        {
            return ParseParenthesizedExpression();
        }
        if (token == Token.LSqB)
        {
            return ParseArraySquareConstructor();
        }
        if (token == Token.QMark)
        {
            return ParseLookup(new ContextItemExpression());
        }
        if (token == Token.At)
        {
            NextToken();
            var nt2 = ParseNodeTest(SaxonType.Attribute);
            var ae2 = new AxisExpression(AxisInfo.Attribute, nt2);
            SetLocation(ae2);
            return ae2;
        }
        if (token == Token.LCurly)
        {
            Grumble("Unexpected `{` after " + _previousToken);
            return new ErrorExpression();
        }
        if (token == Token.Percent)
        {
            // Annotations on an inline function (XQuery; XPath's parseAnnotationsList grumbles).
            var annotations = ParseAnnotationsList();
            if (!(IsKeyword("function") || IsKeyword("fn")))
            {
                Grumble("Expected 'function' to follow the annotation assertion");
            }
            annotations.Check(_env.Configuration, "IF");
            // The Java parses a focus function (XPath 4.0) when "{" follows.
            return ParseInlineFunction();
        }
        if (token is StringTemplateToken)
        {
            CheckLanguageVersion40("a string template");
        }
        else if (token is StringConstructorToken)
        {
            return ParseStringConstructor();
        }
        else if (token is DirectCommentConstructorToken dcc)
        {
            RequireXQuery("A comment constructor");
            var instr = new Instruct.Comment();
            var content = StringTool.FromCharSequence(dcc.Content);
            try
            {
                Instruct.Comment.CheckContentXQuery(content);
            }
            catch (XPathException e)
            {
                Grumble(e.Message);
            }
            instr.Select = new StringLiteral(content);
            SetLocation(instr);
            NextToken();
            return MakeTracer(instr, null);
        }
        else if (token is DirectProcessingInstructionConstructorToken)
        {
            RequireXQuery("A processing instruction constructor");
            return ParseDirectPIConstructor();
        }
        else if (token is DirectElementConstructorToken)
        {
            RequireXQuery("An element constructor");
            return ParseDirectElementConstructor(false);
        }
        Grumble("Unexpected token " + CurrentTokenDisplay() + " before " + T.RecentText(T.InputOffset));
        return new ErrorExpression();
    }

    /// <summary>Reports that an XQuery construct appears in XPath.</summary>
    /// <param name="construct">The construct, for the message.</param>
    /// <exception cref="XPathException">Always, in XPath.</exception>
    protected virtual void RequireXQuery(string construct) =>
        Grumble(construct + " is allowed only in XQuery, not in XPath");

    /// <summary>Parses a computed node constructor, which XPath doesn't allow.</summary>
    /// <returns>Never returns in XPath.</returns>
    /// <exception cref="XPathException">Always, in XPath.</exception>
    protected virtual Expression ParseComputedNodeConstructor()
    {
        Grumble("Node constructor expressions are allowed only in XQuery, not in XPath");
        return new ErrorExpression();
    }

    /// <summary>Parses a direct processing instruction constructor, which XPath doesn't allow.</summary>
    /// <returns>Never returns in XPath.</returns>
    /// <exception cref="XPathException">Always, in XPath.</exception>
    protected virtual Expression ParseDirectPIConstructor()
    {
        Grumble("Node constructor expressions are allowed only in XQuery, not in XPath");
        return new ErrorExpression();
    }

    /// <summary>Parses a direct element constructor, which XPath doesn't allow.</summary>
    /// <param name="isNested">Whether it is inside another direct element constructor.</param>
    /// <returns>Never returns in XPath.</returns>
    /// <exception cref="XPathException">Always, in XPath.</exception>
    protected virtual Expression ParseDirectElementConstructor(bool isNested)
    {
        Grumble("Node constructor expressions are allowed only in XQuery, not in XPath");
        return new ErrorExpression();
    }

    /// <summary>
    /// Whether the current name, followed by another name, may start a named node constructor
    /// such as <c>element foo {...}</c>; never in XPath.
    /// </summary>
    protected virtual bool IsMaybeNamedConstructor() => false;

    /// <summary>Called where syntax allowed in expressions isn't allowed in patterns: a pattern parser reports an error.</summary>
    /// <exception cref="XPathException">In a pattern parser, outside a predicate.</exception>
    protected virtual void NotAllowedInPattern()
    {
        // Overridden in the pattern parser
    }

    /// <summary>Parses a static function call; the current token is the function name.</summary>
    /// <param name="name">The function's lexical name.</param>
    /// <returns>The function call (or the expression the function library binds it to).</returns>
    /// <exception cref="XPathException">A syntax or static error, including XPST0017 for an unknown function.</exception>
    /// <remarks>
    /// Not ported: keyword arguments (XPath 4.0), XQuery's deferred binding, and XSLT patterns'
    /// special cases.
    /// </remarks>
    protected virtual Expression ParseFunctionCall(string name) => ParseFunctionCall(name, null);

    /// <summary>
    /// Parses a static function call, or a partial application of a named function; the
    /// current token is the function name.
    /// </summary>
    /// <param name="name">The function's lexical name.</param>
    /// <param name="prefixArgument">The left-hand operand of an arrow, which is the first argument; or null.</param>
    /// <returns>The function call (or the expression the function library binds it to).</returns>
    /// <exception cref="XPathException">A syntax or static error, including XPST0017 for an unknown function.</exception>
    protected virtual Expression ParseFunctionCall(string name, Expression? prefixArgument)
    {
        var offset = T.CurrentTokenStartOffset;
        NextToken();
        Expect(Token.LParen);
        var args = new List<Expression>(10);
        if (prefixArgument is not null)
        {
            args.Add(prefixArgument);
        }

        StructuredQName? nominalName = null;
        try
        {
            nominalName = ScanOnly ? NamespaceUri.Saxon.QName("dummy") : QNames.Parse(name, NamespaceUri.Null);
        }
        catch (XPathException e)
        {
            Grumble(e.Message, e.ErrorCodeQName);
        }

        var placeHolderSequence = 0;
        NextToken();
        if (T.CurrentToken != Token.RParen)
        {
            while (true)
            {
                var peek = T.PeekAhead();
                Expression arg;
                if (T.CurrentToken == Token.QMark && (peek == Token.Comma || peek == Token.RParen))
                {
                    NextToken();
                    // a "?" placeholder
                    arg = new PlaceHolder(placeHolderSequence++);
                }
                else
                {
                    arg = ParseFunctionArgument();
                }
                CheckAllowedFunctionArgument(arg);
                args.Add(arg);
                if (T.CurrentToken == Token.Comma)
                {
                    NextToken();
                }
                else
                {
                    break;
                }
            }
            Expect(Token.RParen);
        }
        NextToken();
        if (ScanOnly)
        {
            return new StringLiteral(StringValue.EmptyString);
        }

        var arguments = args.ToArray();

        // In XQuery, we defer binding the function until parsing is complete
        if (_env is Query.QueryModule qm)
        {
            if (IsReservedFunctionName(name, _env.XPathVersion))
            {
                Grumble("Function name " + name + " is a reserved name");
            }
            Expression fcall = new DraftFunctionCall(name, qm, arguments);
            fcall.SetRetainedStaticContext(_env.MakeRetainedStaticContext());
            SetLocation(fcall, offset);
            return fcall;
        }

        var functionQName = ResolveFunctionName(name);
        if (_env.Configuration.IsDisabledFunction(functionQName))
        {
            Grumble("Function " + functionQName.EQName + " has been disabled in this Saxon Configuration", "XPST0017", offset);
        }

        var reasons = new List<string>();
        var functionName = new SymbolicName.F(functionQName, arguments.Length);
        var exp = _env.FunctionLibrary.Bind(functionName, arguments, null, _env, reasons)
                  ?? ReportMissingFunction(offset, functionQName, arguments, reasons)!;

        if (exp is FunctionCall fc)
        {
            // Inject any default value expressions
            for (var i = 0; i < fc.Arity; i++)
            {
                if (fc.GetArg(i) is DefaultedArgumentExpression)
                {
                    if (fc is SystemFunctionCall sfc)
                    {
                        var def = sfc.TargetFunction.Details.GetDefaultValueExpression(i);
                        fc.SetArg(i, def is null ? Literal.MakeEmptySequence() : def()!);
                    }
                    else
                    {
                        throw new NotSupportedException();
                    }
                }
                exp.AdoptChildExpression(fc.GetArg(i));
            }

            // A partial application: bind() has dealt with the defaulted arguments.
            if (placeHolderSequence > 0)
            {
                var sn2 = new SymbolicName.F(functionName.ComponentName, fc.GetArguments().Length);
                var target = _env.FunctionLibrary.GetFunctionItem(sn2, _env)!;
                var targetExp = MakeNamedFunctionReference(functionName.ComponentName, target);
                SetLocation(targetExp, offset);
                return new DynamicPartialApply(targetExp, fc.GetArguments());
            }

            // There are special rules for certain functions appearing in a pattern
            if (Language == ParsedLanguage.XsltPattern)
            {
                if (exp.IsCallOn<RegexGroup>())
                {
                    return Literal.MakeEmptySequence();
                }
                if (exp.IsCallOn<CurrentMergeGroup>())
                {
                    Grumble("The current-merge-group() function cannot be used in a pattern", "XTSE3470", offset);
                    return new ErrorExpression();
                }
                if (exp.IsCallOn<CurrentMergeKey>())
                {
                    Grumble("The current-merge-key() function cannot be used in a pattern", "XTSE3500", offset);
                    return new ErrorExpression();
                }
            }
        }
        else if (placeHolderSequence > 0)
        {
            // A partial application, where bind() returned something other than a function
            // call: a cast, as for xs:NCName(?).
            var functionItem = _env.FunctionLibrary.GetFunctionItem(functionName, _env)!;
            return new DynamicPartialApply(new FunctionLiteral(functionItem), arguments);
        }

        exp.SetRetainedStaticContext(_env.MakeRetainedStaticContext());
        SetLocation(exp, offset);
        return MakeTracer(exp, nominalName);
    }

    /// <summary>Checks an argument of a function call; in XPath, any is allowed.</summary>
    /// <param name="arg">The argument.</param>
    /// <exception cref="XPathException">The argument isn't allowed.</exception>
    protected virtual void CheckAllowedFunctionArgument(Expression arg)
    {
    }

    /// <summary>Parses an argument of a function call.</summary>
    /// <returns>The argument.</returns>
    /// <exception cref="XPathException">A syntax or static error.</exception>
    public virtual Expression ParseFunctionArgument() => ParseExprSingle();

    /// <summary>Parses the right-hand side of an arrow <c>=&gt;</c>; the arrow is the current token.</summary>
    /// <param name="lhs">The left-hand operand, which becomes the first argument.</param>
    /// <returns>The function call.</returns>
    /// <exception cref="XPathException">A syntax or static error.</exception>
    protected Expression ParseArrowPostfix(Expression lhs)
    {
        CheckLanguageVersion31();
        ReadToken(Token.FatArrow);
        return ParseArrowRhs(lhs, Token.FatArrow);
    }

    private Expression ParseArrowRhs(Expression lhs, Token arrow)
    {
        var token = T.CurrentToken;
        if (token is NameToken && T.PeekAhead() == Token.LParen && !IsReservedFunctionName(T.CurrentName(), LanguageVersion))
        {
            return ParseFunctionCall(T.CurrentName(), lhs);
        }
        if (token == Token.Dollar)
        {
            var offset = T.CurrentTokenStartOffset;
            var varName = ParseEQName();
            var var = ResolveVariableReference(offset, varName);
            Expect(Token.LParen);
            return ParseDynamicFunctionCall(var, lhs);
        }
        if (token == Token.LParen)
        {
            var var = ParseParenthesizedExpression();
            Expect(Token.LParen);
            return ParseDynamicFunctionCall(var, lhs);
        }
        // XPath 4.0 allows more on the right (Saxon-PE).
        Grumble("Unexpected " + token + " after " + arrow);
        return new ErrorExpression();
    }

    /// <summary>
    /// Parses a dynamic function call or partial application, <c>F(args)</c>; the current token
    /// is the <c>(</c>.
    /// </summary>
    /// <param name="functionItem">The expression giving the function.</param>
    /// <param name="prefixArgument">The left-hand operand of an arrow, which is the first argument; or null.</param>
    /// <returns>The call.</returns>
    /// <exception cref="XPathException">A syntax or static error.</exception>
    public Expression ParseDynamicFunctionCall(Expression functionItem, Expression? prefixArgument)
    {
        CheckLanguageVersion30();
        var args = new List<Expression>(10);
        if (prefixArgument is not null)
        {
            args.Add(prefixArgument);
        }
        var placeHolderSequence = 0;
        NextToken();
        if (T.CurrentToken != Token.RParen)
        {
            while (true)
            {
                Expression arg;
                var peek = T.PeekAhead();
                if (T.CurrentToken == Token.QMark && (peek == Token.Comma || peek == Token.RParen))
                {
                    NextToken();
                    arg = new PlaceHolder(placeHolderSequence++);
                }
                else
                {
                    arg = ParseFunctionArgument();
                }
                args.Add(arg);
                if (T.CurrentToken == Token.Comma)
                {
                    NextToken();
                }
                else if (T.CurrentToken == Token.Colon)
                {
                    Grumble("Keyword arguments are not allowed in a dynamic function call");
                }
                else
                {
                    break;
                }
            }
            Expect(Token.RParen);
        }
        NextToken();
        Expression result = placeHolderSequence == 0
            ? new DynamicFunctionCall(functionItem, args)
            : new DynamicPartialApply(functionItem, args.ToArray());
        SetLocation(result, T.CurrentTokenStartOffset);
        return result;
    }

    /// <summary>Parses a named function reference, <c>QName#arity</c>; the current token is the name.</summary>
    /// <returns>The function, as an expression.</returns>
    /// <exception cref="XPathException">A syntax error, or XPST0017 if there is no such function.</exception>
    /// <remarks>Not ported: XQuery's deferred binding and XPath 4.0's no-namespace functions.</remarks>
    protected Expression ParseNamedFunctionReference()
    {
        var fname = ExpectName();
        var offset = T.CurrentTokenStartOffset;
        var env = _env;
        NextToken();
        ReadToken(Token.Hash);
        if (T.CurrentToken is not NumericLiteralToken numeric)
        {
            Grumble("Expected number following '#'");
            return new ErrorExpression();
        }
        var number = numeric.Value;
        if (number is not IntegerValue)
        {
            Grumble("Number following '#' must be an integer");
        }
        if (numeric.Radix != 10)
        {
            Grumble("Number following '#' must be a decimal integer");
        }
        if (number.CompareTo(0) < 0 || number.CompareTo(int.MaxValue) > 0)
        {
            Grumble("Number following '#' is out of range", "FOAR0002");
        }
        var arity = (int)number.ToLong();
        NextToken();

        if (env is Query.QueryModule qm)
        {
            if (NameChecker.IsValidNCName(fname) && IsReservedFunctionName(fname, LanguageVersion))
            {
                Grumble("The unprefixed function name '" + fname + "' is reserved");
            }
            // In XQuery, defer binding till the end, to cope with forwards references
            return new DraftFunctionReference(fname, qm, arity);
        }

        if (NameChecker.IsValidNCName(fname) && IsReservedFunctionName(fname, LanguageVersion))
        {
            Grumble("The unprefixed function name '" + fname + "' is reserved");
        }
        StructuredQName functionName = null!;
        try
        {
            functionName = QNames.Parse(fname, env.DefaultFunctionNamespace);
            if (functionName.Prefix.Length == 0 && IsReservedFunctionName(functionName.LocalPart, LanguageVersion))
            {
                Grumble("The unprefixed function name '" + functionName.LocalPart + "' is reserved");
            }
        }
        catch (XPathException e)
        {
            Grumble(e.Message, e.ErrorCodeQName);
        }

        if (env.Configuration.IsDisabledFunction(functionName))
        {
            Grumble("Function " + functionName.EQName + " has been disabled in this Saxon Configuration", "XPST0017", offset);
        }

        try
        {
            var lib = env.FunctionLibrary;
            var sn = new SymbolicName.F(functionName, arity);
            var foundFunction = lib.GetFunctionItem(sn, env);
            if (foundFunction is null)
            {
                Grumble("Function " + functionName.EQName + "#" + arity + " not found", "XPST0017", offset);
                return new ErrorExpression();
            }
            if (foundFunction is IContextAccessorFunction { DependsOnContext: true })
            {
                // A context-dependent function becomes a call on function-lookup(), which saves the context.
                var lookup = XPath31FunctionSet.Instance.MakeFunction("function-lookup", 2);
                lookup.RetainedStaticContext = env.MakeRetainedStaticContext();
                return lookup.MakeFunctionCall(
                    Literal.MakeLiteral(new QNameValue(functionName, BuiltInAtomicType.QName)),
                    Literal.MakeLiteral(Int64Value.MakeIntegerValue(arity)));
            }
            var reference = MakeNamedFunctionReference(functionName, foundFunction);
            SetLocation(reference, offset);
            return reference;
        }
        catch (XPathException e)
        {
            Grumble(e.Message, "XPST0017", offset);
            return new ErrorExpression();
        }
    }

    /// <summary>Makes the expression for a reference to a function item.</summary>
    /// <param name="functionName">The function's name.</param>
    /// <param name="fcf">The function.</param>
    public static Expression MakeNamedFunctionReference(StructuredQName functionName, IFunctionItem fcf)
    {
        if (functionName is null)
        {
            throw new ArgumentNullException(nameof(functionName));
        }
        if (fcf is UserFunction uf && !functionName.HasUri(NamespaceUri.Xslt))
        {
            return new UserFunctionReference(uf);
        }
        if (fcf is UnresolvedXQueryFunctionItem unresolved)
        {
            return unresolved.FunctionReference;
        }
        return new FunctionLiteral(fcf);
    }

    /// <summary>What the parser knows of an inline function while parsing its body (Java's <c>InlineFunctionDetails</c>).</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:Nested types should not be visible", Justification = "Keeps the Java's structure: XPathParser.InlineFunctionDetails.")]
    public sealed class InlineFunctionDetails
    {
        /// <summary>The local variables in scope outside the function.</summary>
        public List<ILocalBinding> OuterVariables { get; } = [];

        /// <summary>The outer variables the function uses.</summary>
        public List<ILocalBinding> OuterVariablesUsed { get; } = new(4);

        /// <summary>The function's implicit parameters, one for each outer variable it uses.</summary>
        public List<UserFunctionParameter> ImplicitParams { get; } = new(4);
    }

    /// <summary>The inline functions being parsed, outermost first.</summary>
    public List<InlineFunctionDetails> InlineFunctionStack { get; } = [];

    /// <summary>Parses an inline function, <c>function($x as T) as R { body }</c>; the current token is <c>function</c>.</summary>
    /// <returns>The function, as an expression.</returns>
    /// <exception cref="XPathException">A syntax or static error.</exception>
    /// <remarks>Not ported: annotations (XPath has none).</remarks>
    protected Expression ParseInlineFunction()
    {
        NextToken();
        ReadToken(Token.LParen);
        var parameters = new List<UserFunctionParameter>(8);
        var paramSlot = 0;
        while (T.CurrentToken != Token.RParen)
        {
            var argQName = ReadVariableName();
            var paramType = ReadOptionalAsClause(SequenceType.AnySequence);
            var arg = new UserFunctionParameter
            {
                RequiredType = paramType,
                VariableQName = argQName,
                SlotNumber = paramSlot++,
            };
            parameters.Add(arg);
            if (T.CurrentToken == Token.RParen)
            {
                break;
            }
            if (T.CurrentToken == Token.Comma)
            {
                NextToken();
            }
            else
            {
                Grumble("Expected ',' or ')' after function argument, found '" + T.CurrentToken + '\'');
            }
        }
        NextToken();
        var resultType = ReadOptionalAsClause(SequenceType.AnySequence);
        return ParseInlineFunctionBody(parameters, resultType);
    }

    /// <summary>Reads an optional <c>as SequenceType</c> clause.</summary>
    /// <param name="defaultType">The type if there is no clause.</param>
    /// <returns>The type.</returns>
    /// <exception cref="XPathException">A syntax error.</exception>
    protected SequenceType ReadOptionalAsClause(SequenceType defaultType) =>
        TryKeyword("as") ? ParseSequenceType() : defaultType;

    /// <summary>Parses the body of an inline function; the current token is the <c>{</c>.</summary>
    /// <param name="parameters">The declared parameters.</param>
    /// <param name="resultType">The declared result type.</param>
    /// <returns>The function, as an expression.</returns>
    /// <exception cref="XPathException">A syntax or static error.</exception>
    protected Expression ParseInlineFunctionBody(List<UserFunctionParameter> parameters, SequenceType resultType)
    {
        if (parameters is null)
        {
            throw new ArgumentNullException(nameof(parameters));
        }
        var offset = T.CurrentTokenStartOffset;
        var details = new InlineFunctionDetails();
        details.OuterVariables.AddRange(_rangeVariables);
        InlineFunctionStack.Add(details);
        _rangeVariables = [];

        var paramNameSet = new HashSet<StructuredQName>();
        foreach (var arg in parameters)
        {
            if (!ScanOnly && !paramNameSet.Add(arg.VariableQName))
            {
                Grumble("Duplicate parameter name " + Err.Wrap(arg.VariableQName.EQName, Err.Variable), "XQST0039");
            }
            DeclareRangeVariable(arg);
        }

        ReadToken(Token.LCurly);
        Expression body;
        if (T.CurrentToken == Token.RCurly && LanguageVersion >= 31)
        {
            NextToken();
            body = Literal.MakeEmptySequence();
        }
        else
        {
            body = ParseExpression();
            ReadToken(Token.RCurly);
        }
        ExpressionTool.SetDeepRetainedStaticContext(body, _env.MakeRetainedStaticContext());
        var result = MakeInlineFunctionValue(this, details, parameters, resultType, body);
        SetLocation(result, offset);

        foreach (var unused in parameters)
        {
            UndeclareRangeVariable();
        }
        // restore the previous stack of range variables
        _rangeVariables = details.OuterVariables;
        InlineFunctionStack.RemoveAt(InlineFunctionStack.Count - 1);
        return result;
    }

    /// <summary>
    /// Makes the expression for an inline function. A function that uses variables from outside
    /// gets an extra parameter for each, and the expression partially applies it to the
    /// variables' values.
    /// </summary>
    /// <param name="p">The parser.</param>
    /// <param name="details">What the parser found in the function.</param>
    /// <param name="parameters">The declared parameters.</param>
    /// <param name="resultType">The declared result type.</param>
    /// <param name="body">The body.</param>
    /// <returns>The expression.</returns>
    public static Expression MakeInlineFunctionValue(XPathParser p, InlineFunctionDetails details,
                                                     List<UserFunctionParameter> parameters, SequenceType resultType,
                                                     Expression body)
    {
        if (p is null)
        {
            throw new ArgumentNullException(nameof(p));
        }
        if (details is null)
        {
            throw new ArgumentNullException(nameof(details));
        }
        if (parameters is null)
        {
            throw new ArgumentNullException(nameof(parameters));
        }
        var arity = parameters.Count;
        var uf = new UserFunction();
        uf.FunctionName = new StructuredQName("anon", NamespaceUri.Anonymous,
            "f_" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(uf).ToString(System.Globalization.CultureInfo.InvariantCulture));
        uf.PackageData = p._env.PackageData;
        uf.Body = body;
        uf.SetResultType(resultType);
        uf.IncrementReferenceCount();

        if (uf.PackageData is Style.StylesheetPackage pack)
        {
            // Add the inline function as a private component to the package, so that it can have binding
            // slots allocated for any references to global variables or functions, and so that it will
            // be copied as a hidden component into any using packages
            var comp = Component.MakeComponent(uf, Visibility.Private, VisibilityProvenance.Defaulted, pack, pack);
            uf.DeclaringComponent = comp;
        }

        Expression result;
        var implicitParams = details.ImplicitParams;
        if (implicitParams.Count > 0)
        {
            var extraParams = implicitParams.Count;
            var expandedArity = parameters.Count + extraParams;
            var paramArray = new UserFunctionParameter[expandedArity];
            for (var i = 0; i < parameters.Count; i++)
            {
                paramArray[i] = parameters[i];
            }
            var k = parameters.Count;
            foreach (var implicitParam in implicitParams)
            {
                paramArray[k++] = implicitParam;
            }
            uf.SetParameterDefinitions(paramArray);
            var stackFrame = new SlotManager();
            for (var i = 0; i < expandedArity; i++)
            {
                var slot = stackFrame.AllocateSlotNumber(paramArray[i].VariableQName, paramArray[i]);
                paramArray[i].SlotNumber = slot;
            }
            ExpressionTool.AllocateSlots(body, expandedArity, stackFrame);
            uf.StackFrameMap = stackFrame;
            result = new UserFunctionReference(uf);

            var partialArgs = new Expression[expandedArity];
            for (var i = 0; i < arity; i++)
            {
                partialArgs[i] = new PlaceHolder(i);
            }
            for (var ip = 0; ip < implicitParams.Count; ip++)
            {
                var ufp = implicitParams[ip];
                var binding = details.OuterVariablesUsed[ip];
                var var = new LocalVariableReference(binding);
                if (binding is ParserExtension.TemporaryXsltVariableBinding temporary)
                {
                    temporary.Declaration.RegisterReference(var);
                }
                var.SetStaticType(binding.RequiredType, null, 0);
                ufp.RequiredType = binding.RequiredType;
                partialArgs[ip + arity] = var;
            }
            result = new DynamicPartialApply(result, partialArgs);
        }
        else
        {
            var paramArray = parameters.ToArray();
            uf.SetParameterDefinitions(paramArray);
            var stackFrame = new SlotManager();
            foreach (var param in paramArray)
            {
                stackFrame.AllocateSlotNumber(param.VariableQName, param);
            }
            ExpressionTool.AllocateSlots(body, parameters.Count, stackFrame);
            uf.StackFrameMap = stackFrame;
            result = new UserFunctionReference(uf);
        }

        if (uf.PackageData is Style.StylesheetPackage stylesheetPackage)
        {
            // Note: inline functions in XSLT are registered as components; but not if they
            // are declared within a static expression, e.g. the initializer of a static
            // global variable
            stylesheetPackage.AddComponent(uf.DeclaringComponent!);
        }
        return result;
    }

    /// <summary>
    /// Finds a variable declared outside the inline functions being parsed, adding implicit
    /// parameters to the functions between it and the reference (Java <c>findOuterRangeVariable</c>).
    /// </summary>
    /// <param name="qName">The variable's name.</param>
    /// <returns>The binding to refer to (the innermost implicit parameter), or null.</returns>
    public ILocalBinding? FindOuterRangeVariable(StructuredQName qName) =>
        FindOuterRangeVariable(qName, InlineFunctionStack, _env);

    /// <summary>The static form of <see cref="FindOuterRangeVariable(StructuredQName)"/>.</summary>
    /// <param name="qName">The variable's name.</param>
    /// <param name="inlineFunctionStack">The inline functions being parsed.</param>
    /// <param name="env">The static context.</param>
    public static ILocalBinding? FindOuterRangeVariable(StructuredQName qName, List<InlineFunctionDetails> inlineFunctionStack,
                                                        IStaticContext env)
    {
        if (inlineFunctionStack is null)
        {
            throw new ArgumentNullException(nameof(inlineFunctionStack));
        }
        var b2 = FindOuterXPathRangeVariable(qName, inlineFunctionStack);
        if (b2 is not null)
        {
            return b2;
        }
        // Not an in-scope range variable: in a free-standing XPath expression, it may be a
        // variable declared in the static context.
        if (env is Sxpath.IndependentContext && inlineFunctionStack.Count > 0)
        {
            b2 = FindXPathParameter(qName, inlineFunctionStack, env);
        }
        // It's not an in-scope range variable. If we're in XSLT, it might be an XSLT-defined local variable
        var xsltContext = Style.ExpressionContext.GetXsltExpressionContext(env);
        if (xsltContext is not null && inlineFunctionStack.Count > 0)
        {
            b2 = FindOuterXsltVariable(qName, inlineFunctionStack, xsltContext);
        }
        return b2;
    }

    // Looks for an XSLT declaration of a variable used inside an inline function, but declared
    // outside it, and returns a binding to the innermost declaration of the variable.
    private static ILocalBinding? FindOuterXsltVariable(StructuredQName qName, List<InlineFunctionDetails> inlineFunctionStack,
                                                        Style.ExpressionContext env)
    {
        var attName = env.AttributeName;
        var decl = env.StyleElement.BindLocalVariable(qName, attName);
        if (decl is not null)
        {
            var details = inlineFunctionStack[0];
            var found = false;
            for (var p = 0; p < details.OuterVariablesUsed.Count; p++)
            {
                if (details.OuterVariablesUsed[p].VariableQName.Equals(qName))
                {
                    // the inner function already uses the outer variable
                    found = true;
                    break;
                }
            }
            if (!found)
            {
                // Need to add an implicit parameter to the inner function
                details.OuterVariablesUsed.Add(new ParserExtension.TemporaryXsltVariableBinding(decl));
                var ufp = new UserFunctionParameter
                {
                    VariableQName = qName,
                    RequiredType = decl.GetInferredType(true)!,
                };
                details.ImplicitParams.Add(ufp);
            }
            // Now do the same for all inner inline functions, but this time binding to the
            // relevant parameter of the next containing function
            return BindParametersInNestedFunctions(qName, inlineFunctionStack, 0);
        }
        return null;
    }

    // The Java's loops over the variables already used stop one short of the end
    // (outerVariablesUsed().size() - 1), so a variable used last is given another implicit
    // parameter when it is used again; the port does the same.
    private static ILocalBinding? FindOuterXPathRangeVariable(StructuredQName qName, List<InlineFunctionDetails> inlineFunctionStack)
    {
        for (var s = inlineFunctionStack.Count - 1; s >= 0; s--)
        {
            var details = inlineFunctionStack[s];
            var outerVariables = details.OuterVariables;
            for (var v = outerVariables.Count - 1; v >= 0; v--)
            {
                var b2 = outerVariables[v];
                if (b2.VariableQName.Equals(qName))
                {
                    for (var bs = s; bs <= inlineFunctionStack.Count - 1; bs++)
                    {
                        details = inlineFunctionStack[bs];
                        var found = false;
                        for (var p = 0; p < details.OuterVariablesUsed.Count - 1; p++)
                        {
                            if (details.OuterVariablesUsed[p] == b2)
                            {
                                b2 = details.ImplicitParams[p];
                                found = true;
                                break;
                            }
                        }
                        if (!found)
                        {
                            details.OuterVariablesUsed.Add(b2);
                            var ufp = new UserFunctionParameter
                            {
                                VariableQName = qName,
                                RequiredType = b2.RequiredType,
                            };
                            details.ImplicitParams.Add(ufp);
                            b2 = ufp;
                        }
                    }
                    return b2;
                }
            }
            var b3 = BindParametersInNestedFunctions(qName, inlineFunctionStack, s);
            if (b3 is not null)
            {
                return b3;
            }
        }
        return null;
    }

    private static ILocalBinding? FindXPathParameter(StructuredQName qName, List<InlineFunctionDetails> inlineFunctionStack,
                                                     IStaticContext env)
    {
        if (env is Sxpath.IndependentContext ic)
        {
            var var = ic.GetExternalVariable(qName);
            if (var is not null)
            {
                var details = inlineFunctionStack[0];
                var found = false;
                for (var p = 0; p < details.OuterVariablesUsed.Count; p++)
                {
                    if (details.OuterVariablesUsed[p].VariableQName.Equals(qName))
                    {
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    details.OuterVariablesUsed.Add(var);
                    var ufp = new UserFunctionParameter
                    {
                        VariableQName = qName,
                        RequiredType = var.RequiredType,
                    };
                    details.ImplicitParams.Add(ufp);
                }
                // Now do the same for the inner inline functions, binding to the parameter of
                // the next containing function.
                return BindParametersInNestedFunctions(qName, inlineFunctionStack, 0);
            }
        }
        return null;
    }

    private static ILocalBinding? BindParametersInNestedFunctions(StructuredQName qName,
                                                                  List<InlineFunctionDetails> inlineFunctionStack, int start)
    {
        var details = inlineFunctionStack[start];
        var parameters = details.ImplicitParams;
        foreach (var param in parameters)
        {
            if (param.VariableQName.Equals(qName))
            {
                ILocalBinding b2 = param;
                for (var bs = start + 1; bs <= inlineFunctionStack.Count - 1; bs++)
                {
                    details = inlineFunctionStack[bs];
                    var found = false;
                    for (var p = 0; p < details.OuterVariablesUsed.Count - 1; p++)
                    {
                        if (details.OuterVariablesUsed[p] == param)
                        {
                            b2 = details.ImplicitParams[p];
                            found = true;
                            break;
                        }
                    }
                    if (!found)
                    {
                        details.OuterVariablesUsed.Add(param);
                        var ufp = new UserFunctionParameter
                        {
                            VariableQName = qName,
                            RequiredType = param.RequiredType,
                        };
                        details.ImplicitParams.Add(ufp);
                        b2 = ufp;
                    }
                }
                return b2;
            }
        }
        return null;
    }

    /// <summary>
    /// Reports a call on a function that isn't found: a static error XPST0017, or in
    /// backwards-compatible mode an expression that raises XTDE1425 if it's evaluated.
    /// </summary>
    /// <param name="offset">Where the call starts.</param>
    /// <param name="functionName">The function's name.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="reasons">Why the function libraries didn't bind it.</param>
    /// <returns>The error expression, in backwards-compatible mode; otherwise it throws.</returns>
    /// <exception cref="XPathException">XPST0017.</exception>
    /// <remarks>
    /// Saxon-HE allows external functions by default (its <c>ALLOW_EXTERNAL_FUNCTIONS</c>
    /// feature); configuration features aren't ported, so the port always takes that branch.
    /// </remarks>
    public Expression? ReportMissingFunction(int offset, StructuredQName functionName, Expression[] arguments, IList<string> reasons)
    {
        if (functionName is null)
        {
            throw new ArgumentNullException(nameof(functionName));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        if (reasons is null)
        {
            throw new ArgumentNullException(nameof(reasons));
        }
        var sb = new StringBuilder();
        sb.Append("Cannot find a ").Append(arguments.Length).Append("-argument function named ")
          .Append(functionName.EQName).Append("()");
        foreach (var reason in reasons)
        {
            sb.Append(". ").Append(reason);
        }
        if (_env.Configuration.AllowExternalFunctions)
        {
            var existsWithDifferentArity = false;
            for (var i = 0; i < arguments.Length + 5; i++)
            {
                if (i != arguments.Length && _env.FunctionLibrary.IsAvailable(new SymbolicName.F(functionName, i), 31))
                {
                    existsWithDifferentArity = true;
                    break;
                }
            }
            if (existsWithDifferentArity)
            {
                sb.Append(". The namespace URI and local name are recognized, but the number of arguments is wrong");
            }
            else
            {
                var supplementary = GetMissingFunctionExplanation(functionName);
                if (supplementary is not null)
                {
                    sb.Append(". ").Append(supplementary);
                }
            }
        }
        else
        {
            sb.Append(". External function calls have been disabled");
        }
        if (_env.IsInBackwardsCompatibleMode)
        {
            // Treated as a dynamic error, reported only if the call is evaluated.
            return new ErrorExpression(sb.ToString(), "XTDE1425", false);
        }
        Grumble(sb.ToString(), "XPST0017", offset);
        return null;
    }

    /// <summary>A suggestion of why a function wasn't found, or null if there's none.</summary>
    /// <param name="functionName">The function's name.</param>
    /// <returns>The suggestion, or null.</returns>
    public static string? GetMissingFunctionExplanation(StructuredQName functionName)
    {
        if (functionName is null)
        {
            throw new ArgumentNullException(nameof(functionName));
        }
        var actualUri = functionName.NamespaceUri.ToString();
        var similarNamespace = NamespaceConstant.FindSimilarNamespace(actualUri);
        if (similarNamespace is not null)
        {
            if (similarNamespace == actualUri)
            {
                switch (similarNamespace)
                {
                    case NamespaceConstant.Fn:
                        return null;
                    case NamespaceConstant.Saxon:
                        return "Saxon extension functions are not available under Saxon-HE";
                    case NamespaceConstant.Xslt:
                        return functionName.LocalPart == "original"
                            ? "Function name xsl:original is only available within an overriding function"
                            : "There are no functions defined in the XSLT namespace";
                }
            }
            else
            {
                return "Perhaps the intended namespace was '" + similarNamespace + "'";
            }
        }
        else if (actualUri.Contains("java", StringComparison.Ordinal))
        {
            return "Reflexive calls to Java methods are not available under Saxon-HE";
        }
        else if (actualUri.StartsWith("clitype:", StringComparison.Ordinal))
        {
            return "Reflexive calls to external .NET methods are not available under Saxon-HE";
        }
        return null;
    }

    /// <summary>Resolves a function's lexical name to a QName, using the default function namespace.</summary>
    /// <param name="name">The lexical QName, or an EQName.</param>
    /// <returns>The name.</returns>
    /// <exception cref="XPathException">The name is reserved, isn't a valid QName, or its prefix isn't declared.</exception>
    protected StructuredQName ResolveFunctionName(string name)
    {
        if (ScanOnly)
        {
            return NamespaceUri.Saxon.QName("dummy");
        }
        if (IsReservedFunctionName(name, _env.XPathVersion))
        {
            Grumble("Function name " + name + " is a reserved name");
        }
        StructuredQName? functionName = null;
        try
        {
            functionName = QNames.Parse(name, _env.DefaultFunctionNamespace);
        }
        catch (XPathException e)
        {
            Grumble(e.Message, e.ErrorCodeQName);
        }
        if (functionName!.HasUri(NamespaceUri.Schema) &&
            SaxonType.GetBuiltInItemType(functionName.NamespaceUri, functionName.LocalPart) is BuiltInAtomicType t)
        {
            CheckAllowedType(t);
        }
        return functionName;
    }

    private static readonly string[] ReservedFunctionNames31 =
    [
        "array", "attribute", "comment", "document-node", "element", "empty-sequence", "function", "if", "item", "map",
        "namespace-node", "node", "processing-instruction", "schema-attribute",
        "schema-element", "switch", "text", "typeswitch",
    ];

    private static readonly string[] ReservedFunctionNames40 =
    [
        "array", "attribute", "comment", "document-node", "element", "enum", "fn", "function", "get", "if", "item",
        "jnode", "map", "namespace-node", "node", "processing-instruction", "schema-attribute",
        "schema-element", "switch", "text", "typeswitch",
    ];

    /// <summary>Whether an unprefixed function name is reserved in XPath 3.1 or 4.0.</summary>
    /// <param name="name">The name.</param>
    /// <param name="version">31 for XPath 3.1 (or earlier), 40 for XPath 4.0.</param>
    /// <returns>Whether the name is reserved.</returns>
    public static bool IsReservedFunctionName(string name, int version) =>
        Array.BinarySearch(version >= 40 ? ReservedFunctionNames40 : ReservedFunctionNames31, name, StringComparer.Ordinal) >= 0;

    private IQNameTest GetQNameTestForWildcard(WildcardToken token)
    {
        var prefix = token.Prefix;
        var suffix = token.Suffix;
        if (prefix == "*")
        {
            if (!NameChecker.IsValidNCName(suffix))
            {
                Grumble("Local name `" + suffix + "` contains invalid characters");
            }
            return new LocalQNameTest(suffix);
        }
        return MakeNamespaceQNameTest(prefix);
    }

    /// <summary>Parses a parenthesized expression; <c>()</c> is the empty sequence.</summary>
    /// <returns>The expression.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    public virtual Expression ParseParenthesizedExpression()
    {
        NextToken();
        if (T.CurrentToken == Token.RParen)
        {
            NextToken();
            return MakeTracer(Literal.MakeEmptySequence(), null);
        }
        var seq = ParseExpression();
        ReadToken(Token.RParen);
        return seq;
    }

    /// <summary>Checks that an axis can be used.</summary>
    /// <param name="axis">The axis.</param>
    /// <param name="errorCode">The error code if it can't.</param>
    /// <exception cref="XPathException">The axis is internal, or needs XPath 4.0.</exception>
    protected virtual void TestPermittedAxis(int axis, string errorCode)
    {
        if (axis == AxisInfo.PrecedingOrAncestor)
        {
            Grumble("The preceding-or-ancestor axis is for internal use only", errorCode);
        }
        if (LanguageVersion < 40 &&
            axis is AxisInfo.PrecedingSiblingOrSelf or AxisInfo.FollowingSiblingOrSelf
                or AxisInfo.FollowingOrSelf or AxisInfo.PrecedingOrSelf)
        {
            Grumble("The " + AxisInfo.AxisName[axis] + " axis requires 4.0 to be enabled");
        }
    }

    /// <summary>Parses a numeric literal.</summary>
    /// <param name="traceable">Whether the literal may be traced.</param>
    /// <returns>The literal.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    public Expression ParseNumericLiteral(bool traceable)
    {
        var offset = T.CurrentTokenStartOffset;
        var number = ((NumericLiteralToken)T.CurrentToken).Value;
        NextToken();
        var lit = Literal.MakeLiteral(number);
        SetLocation(lit, offset);
        return traceable ? MakeTracer(lit, null) : lit;
    }

    /// <summary>Parses a string literal.</summary>
    /// <param name="traceable">Whether the literal may be traced.</param>
    /// <returns>The literal.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    protected virtual Expression ParseStringLiteral(bool traceable)
    {
        var literal = MakeStringLiteral(ExpectStringLiteral(), true);
        NextToken();
        return traceable ? MakeTracer(literal, null) : literal;
    }

    /// <summary>Reads <c>$name</c>, starting at the <c>$</c>, and resolves the name.</summary>
    /// <returns>The variable's name.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    public StructuredQName ParseEQName()
    {
        NextToken();
        var v = ReadName();
        if (ScanOnly)
        {
            return new StructuredQName("", NamespaceUri.SaxonGeneratedVariable, "dummy");
        }
        return MakeStructuredQName(v, NamespaceUri.Null);
    }

    /// <summary>Makes a reference to a range variable or, failing that, to a variable the static context binds.</summary>
    /// <param name="offset">Where the reference is, for its location.</param>
    /// <param name="vtest">The variable's name.</param>
    /// <returns>The reference.</returns>
    /// <exception cref="XPathException">The variable isn't declared (<c>XPST0008</c>).</exception>
    public Expression ResolveVariableReference(int offset, StructuredQName vtest)
    {
        if (ScanOnly)
        {
            return Literal.MakeEmptySequence();
        }
        var b = FindRangeVariable(vtest);
        Expression reference;
        if (b is not null)
        {
            reference = new LocalVariableReference(b);
        }
        else
        {
            if (CatchDepth > 0)
            {
                // The Java matches the local name alone, so that any variable called code,
                // value and so on, in any namespace, means the error variable in a catch clause
                // (SAXON-BUGS.md, 72). The port matches the whole name.
                foreach (var errorVariable in StandardNames.ErrorVariables)
                {
                    if (errorVariable.Equals(vtest))
                    {
                        var functionName = new StructuredQName("saxon", NamespaceUri.Saxon, "dynamic-error-info");
                        var sn = new SymbolicName.F(functionName, 1);
                        Expression[] args = [new StringLiteral(vtest.LocalPart)];
                        return VendorFunctionSetHE.Instance.Bind(sn, args, null, _env, new List<string>())!;
                    }
                }
            }
            try
            {
                reference = _env.BindVariable(vtest);
            }
            catch (XPathException err)
            {
                throw err.MaybeWithLocation(MakeLocation(offset));
            }
        }
        SetLocation(reference, offset);
        return reference;
    }

    /// <summary>Makes a string literal.</summary>
    /// <param name="currentTokenValue">The string.</param>
    /// <param name="unescape">Whether to unescape it (XQuery only).</param>
    /// <returns>The literal.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    protected virtual Literal MakeStringLiteral(string currentTokenValue, bool unescape)
    {
        var literal = new StringLiteral(currentTokenValue);
        SetLocation(literal);
        return literal;
    }

    /// <summary>Unescapes a string (XQuery only; XPath strings aren't escaped).</summary>
    /// <param name="token">The string.</param>
    /// <returns>The unescaped string.</returns>
    /// <exception cref="XPathException">A bad escape.</exception>
    protected virtual string Unescape(string token) => token;

    /// <summary>Parses a node test.</summary>
    /// <param name="nodeKind">The axis's principal node kind.</param>
    /// <returns>The node test.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    protected INodeTest ParseNodeTest(int nodeKind)
    {
        var tok = T.CurrentToken;
        if (tok is NameToken nameToken)
        {
            if (T.PeekAhead() == Token.LParen)
            {
                return ParseKindTest(false);
            }
            var test = MakeNameTest(nodeKind, nameToken.Value, nodeKind == SaxonType.Element);
            NextToken();
            // In 4.0 an element test becomes a SelectorTest; 4.0 needs Saxon-PE.
            return new NamedXNodeType(nodeKind, test, _env.Configuration);
        }
        if (tok == Token.LParen)
        {
            CheckLanguageVersion40("choice item types");
        }
        else if (tok == Token.Star)
        {
            NextToken();
            return new NodeTestStar(nodeKind);
        }
        else if (tok is WildcardToken wildcard)
        {
            NextToken();
            var test = GetQNameTestForWildcard(wildcard);
            return new NamedXNodeType(nodeKind, test, _env.Configuration);
        }
        Grumble("Unrecognized node test");
        throw new InvalidOperationException();
    }

    private GNodeType ParseKindTest(bool expectItemType)
    {
        var config = _env.Configuration;
        var pool = config.NamePool;
        var kind = ExpectName();
        if (!expectItemType && Array.BinarySearch(NotAllowedAsNodeTest, kind, StringComparer.Ordinal) >= 0)
        {
            Grumble("Item type " + kind + "() cannot be used as a node test (or as an expression)");
        }
        switch (kind)
        {
            case "item":
                ExpectEmptyParens();
                return AnyGNodeType.Instance;
            case "node":
                ExpectEmptyParens();
                return AnyXNodeType.Instance;
            case "text":
                ExpectEmptyParens();
                return NodeKindType.Text;
            case "comment":
                ExpectEmptyParens();
                return NodeKindType.Comment;
            case "namespace-node":
                ExpectEmptyParens();
                return NodeKindType.Namespace;
            case "document-node":
                NextToken();
                ReadToken(Token.LParen);
                if (T.CurrentToken == Token.RParen)
                {
                    NextToken();
                    return NodeKindType.Document;
                }
                if (IsKeyword("element") || IsKeyword("schema-element"))
                {
                    var inner = (XNodeType)ParseKindTest(true);
                    ReadToken(Token.RParen);
                    return new DocumentNodeType(inner);
                }
                Grumble("After 'document-node('", " expected 'element' or 'schema-element'");
                throw new InvalidOperationException();
            case "processing-instruction":
                {
                    var piNameToken = ReadParenthesizedToken(true);
                    if (piNameToken is null)
                    {
                        return NodeKindType.ProcessingInstruction;
                    }
                    StructuredQName? piQName = null;
                    if (piNameToken is StringLiteralToken s)
                    {
                        var piName = Whitespace.Trim(Unescape(s.Value));
                        if (!NameChecker.IsValidNCName(piName))
                        {
                            Grumble("Processing instruction name must be a valid NCName", "XPTY0004");
                        }
                        else
                        {
                            piQName = new StructuredQName("", NamespaceUri.Null, piName);
                            pool.AllocateFingerprint(NamespaceUri.Null, piName);
                        }
                    }
                    else if (piNameToken is NameToken n)
                    {
                        try
                        {
                            var parts = NameChecker.GetQNameParts(n.Value);
                            if (parts[0].Length == 0)
                            {
                                piQName = new StructuredQName("", NamespaceUri.Null, parts[1]);
                            }
                            else
                            {
                                Grumble("Processing instruction name must not contain a colon");
                            }
                        }
                        catch (QNameException e)
                        {
                            Grumble("Invalid processing instruction name. " + e.Message);
                        }
                    }
                    else
                    {
                        Grumble("Processing instruction name must be a QName or a string literal");
                    }
                    return new NamedXNodeType(SaxonType.ProcessingInstruction, piQName!, config);
                }
            case "schema-attribute":
            case "schema-element":
                {
                    // Saxon-HE has no imported schema, so no declaration is ever found.
                    var name = ReadParenthesizedToken(false);
                    if (name is not NameToken)
                    {
                        Grumble("Expected name after 'schema-attribute('");
                    }
                    var isElement = kind == "schema-element";
                    MakeFingerprint(((NameToken)name!).Value, isElement);
                    Grumble(isElement
                            ? "There is no declaration for element " + name + " in an imported schema"
                            : "There is no declaration for attribute @" + name + " in an imported schema",
                        "XPST0008");
                    throw new InvalidOperationException();
                }
            case "attribute":
            case "element":
                {
                    var isElementTest = kind == "element";
                    var nodeKind = isElementTest ? SaxonType.Element : SaxonType.Attribute;
                    NextToken();
                    ReadToken(Token.LParen);
                    if (T.CurrentToken == Token.RParen)
                    {
                        NextToken();
                        return isElementTest ? NodeKindType.Element : NodeKindType.Attribute;
                    }
                    var qNameTest2 = ParseNameTestUnion(nodeKind);
                    if (LanguageVersion < 40)
                    {
                        if (qNameTest2 is NamespaceQNameTest or LocalQNameTest)
                        {
                            Grumble("Wildcard syntax in item types requires 4.0 to be enabled");
                        }
                        else if (qNameTest2 is UnionQNameTest)
                        {
                            Grumble("Union syntax in item types requires 4.0 to be enabled");
                        }
                    }
                    if (T.CurrentToken == Token.RParen)
                    {
                        NextToken();
                        return new NamedXNodeType(nodeKind, qNameTest2, config);
                    }
                    if (T.CurrentToken == Token.Comma)
                    {
                        NextToken();
                        NamedXNodeType result;
                        if (T.CurrentToken is NameToken typeNameToken)
                        {
                            var contentType = MakeStructuredQName(typeNameToken.Value, _env.DefaultElementNamespace);
                            // Saxon-HE has no imported schema: only the built-in types are known
                            // (the Java's MinimalSchema).
                            var schemaType = contentType.HasUri(NamespaceUri.Schema)
                                ? BuiltInType.GetSchemaTypeByLocalName(contentType.LocalPart)
                                : null;
                            if (schemaType is null)
                            {
                                Grumble("Unknown type name " + contentType.EQName, "XPST0008");
                                throw new InvalidOperationException();
                            }
                            if (nodeKind == SaxonType.Attribute && schemaType.IsComplexType)
                            {
                                Warning("An attribute cannot have a complex type", "SXWN9041");
                            }
                            NextToken();
                            var nillable = false;
                            if (T.CurrentToken == Token.QMark)
                            {
                                nillable = true;
                                if (nodeKind == SaxonType.Attribute)
                                {
                                    Grumble("attribute() tests must not be nillable");
                                }
                                NextToken();
                            }
                            result = new NamedXNodeType(nodeKind, qNameTest2, schemaType, nillable, _env.Configuration);
                        }
                        else
                        {
                            Grumble("Unexpected " + T.CurrentToken + " after ',' in SequenceType");
                            throw new InvalidOperationException();
                        }
                        ReadToken(Token.RParen);
                        return result;
                    }
                    Grumble("Expected ')' or ',' in SequenceType");
                    throw new InvalidOperationException();
                }
            case "jnode":
            case "gnode":
            case "record":
            case "array":
            case "map":
            case "enum":
                CheckLanguageVersion40("nodeTest " + kind + "()");
                throw new InvalidOperationException();
            default:
                Grumble("Unknown node kind " + kind);
                throw new InvalidOperationException();
        }
    }

    private void ExpectEmptyParens()
    {
        var keyword = T.CurrentToken;
        NextToken();
        ReadToken(Token.LParen);
        if (T.CurrentToken == Token.RParen)
        {
            NextToken();
        }
        else
        {
            Grumble("Expected empty parentheses '()' after '" + keyword + "'");
        }
    }

    private Token? ReadParenthesizedToken(bool optional)
    {
        var keyword = T.CurrentToken;
        NextToken();
        ReadToken(Token.LParen);
        if (T.CurrentToken == Token.RParen)
        {
            if (optional)
            {
                NextToken();
                return null;
            }
            Grumble("Expected a name after '" + keyword + "('");
            return null;
        }
        var name = T.CurrentToken;
        NextToken();
        ReadToken(Token.RParen);
        return name;
    }

    /// <summary>Parses a name test, or a union of name tests separated by <c>|</c>.</summary>
    /// <param name="nodeKind">The node kind.</param>
    /// <returns>The name test.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    public IQNameTest ParseNameTestUnion(int nodeKind)
    {
        var tests = new List<IQNameTest>();
        var matchesAll = false;
        while (true)
        {
            var tok = T.CurrentToken;
            if (tok is NameToken)
            {
                tests.Add(MakeNameTest(nodeKind, T.CurrentName(), true));
                NextToken();
            }
            else if (tok is WildcardToken wildcard)
            {
                NextToken();
                tests.Add(GetQNameTestForWildcard(wildcard));
            }
            else if (tok == Token.Star)
            {
                NextToken();
                matchesAll = true;
            }
            else
            {
                Grumble("Unrecognized name test at " + T.CurrentToken);
            }
            if (T.CurrentToken == Token.VBar)
            {
                NextToken();
            }
            else
            {
                break;
            }
        }
        if (matchesAll)
        {
            return AnyQNameTest.Instance;
        }
        return tests.Count == 1 ? tests[0] : new UnionQNameTest(tests);
    }

    /// <summary>Checks that XPath 3.0 syntax is enabled.</summary>
    /// <exception cref="XPathException">It isn't.</exception>
    protected void CheckLanguageVersion30()
    {
        if (LanguageVersion < 30)
        {
            Grumble("To use XPath 3.0 syntax, you must configure the XPath parser to handle it");
        }
    }

    /// <summary>Checks that the map syntax (XPath 3.1, or XSLT 3.0's extensions to XPath 3.0) is enabled.</summary>
    /// <exception cref="XPathException">It isn't.</exception>
    protected void CheckMapExtensions()
    {
        if (!(LanguageVersion >= 31 || _allowXPath30XsltExtensions))
        {
            Grumble("The XPath parser is not configured to allow use of the map syntax from XSLT 3.0 or XPath 3.1");
        }
    }

    /// <summary>Checks that Saxon's syntax extensions are enabled (only with 4.0, so never in Saxon-HE).</summary>
    /// <param name="construct">The construct, for the message.</param>
    /// <exception cref="XPathException">They aren't.</exception>
    public void CheckSyntaxExtensions(string construct)
    {
        if (LanguageVersion < 40)
        {
            Grumble("Saxon XPath syntax extensions have not been enabled: " + construct + " is not allowed");
        }
    }

    /// <summary>Parses an array type, <c>array(*)</c> or <c>array(T)</c>.</summary>
    /// <returns>The array type.</returns>
    protected IItemType ParseArrayItemType()
    {
        CheckLanguageVersion31();
        NextToken();
        ReadToken(Token.LParen);
        if (T.CurrentToken == Token.Star)
        {
            NextToken();
            ReadToken(Token.RParen);
            return ArrayItemType.AnyArrayType;
        }
        var memberType = ParseSequenceType();
        ReadToken(Token.RParen);
        return new ArrayItemType(memberType);
    }

    /// <summary>Parses a square array constructor, <c>[a, b, c]</c>, with the current token the <c>[</c>.</summary>
    /// <returns>The constructor.</returns>
    protected Expression ParseArraySquareConstructor()
    {
        CheckLanguageVersion31();
        var offset = T.CurrentTokenStartOffset;
        var members = new List<Expression>();
        NextToken();
        if (T.CurrentToken == Token.RSqB)
        {
            NextToken();
            var arrayBlock = new SquareArrayConstructor(members);
            arrayBlock.SetLocation(MakeLocation(offset));
            SetLocation(arrayBlock, offset);
            return arrayBlock;
        }
        while (true)
        {
            var member = ParseExprSingle();
            members.Add(member);
            if (T.CurrentToken == Token.Comma)
            {
                NextToken();
                if (T.CurrentToken == Token.RSqB)
                {
                    Grumble("Comma is not allowed after final member in array constructor");
                }
                continue;
            }
            if (T.CurrentToken == Token.RSqB)
            {
                NextToken();
                break;
            }
            Grumble("Expected ',' or ']', " + "found " + T.CurrentToken);
            return new ErrorExpression();
        }
        var block = new SquareArrayConstructor(members);
        block.SetLocation(MakeLocation(offset));
        return block;
    }

    /// <summary>Parses a curly array constructor, <c>array { E }</c>, with the current token the <c>{</c>.</summary>
    /// <returns>The constructor: a call on <c>array:_from-sequence</c>.</returns>
    protected Expression ParseArrayCurlyConstructor()
    {
        CheckLanguageVersion31();
        var offset = T.CurrentTokenStartOffset;
        NextToken();
        if (T.CurrentToken == Token.RCurly)
        {
            NextToken();
            return Literal.MakeLiteral(SimpleArrayItem.EmptyArray);
        }
        var body = ParseExpression();
        ReadToken(Token.RCurly);
        var sf = ArrayFunctionSet.GetInstance(40).MakeFunction("_from-sequence", 1);
        var result = sf.MakeFunctionCall(body);
        SetLocation(result, offset);
        return result;
    }

    /// <summary>Parses a lookup, <c>?K</c>, with the current token the <c>?</c>.</summary>
    /// <param name="lhs">The maps or arrays (the context item for a unary lookup).</param>
    /// <returns>The lookup expression.</returns>
    /// <remarks>
    /// As in the Java, the XPath 4.0 forms (a string literal, a variable, <c>.</c> or a QName
    /// literal after <c>?</c>) are refused in XPath 3.1, and <c>?type(T)</c> is <c>?*</c> (in
    /// Saxon-HE, the Java's <c>ParserExtension.lookupStar</c> ignores the type).
    /// </remarks>
    protected Expression ParseLookup(Expression lhs)
    {
        CheckLanguageVersion31();
        var offset = T.CurrentTokenStartOffset;
        NextToken();
        var token = T.CurrentToken;
        Expression result;
        if (token is NameToken)
        {
            var name = T.CurrentName();
            if (!NameChecker.IsValidNCName(name))
            {
                Grumble("The name following '?' must be a valid NCName");
            }
            NextToken();
            if (name == "type" && T.CurrentToken == Token.LParen)
            {
                // TODO (Saxonica): syntax dropped?
                NextToken();
                ParseSequenceType();
                Expect(Token.RParen);
                NextToken();
                // Saxon-HE's ParserExtension.lookupStar ignores the type.
                result = new LookupAllExpression(lhs);
            }
            else
            {
                result = _env.Configuration.MakeLookupExpression(lhs, new StringLiteral(name), LanguageVersion >= 40);
            }
        }
        else if (token is NumericLiteralToken numeric)
        {
            var number = numeric.Value;
            if (LanguageVersion < 40)
            {
                if (number is not IntegerValue)
                {
                    Grumble("Number following '?' must be an integer");
                }
                if (numeric.Radix != 10)
                {
                    Grumble("Number following '?' must be a decimal integer");
                }
            }
            NextToken();
            result = MakeLookupExpression(lhs, Literal.MakeLiteral(number));
        }
        else if (token == Token.Hash)
        {
            CheckLanguageVersion40("a QName literal after `?`");
            throw new InvalidOperationException();
        }
        else if (token == Token.Star)
        {
            NextToken();
            result = new LookupAllExpression(lhs);
        }
        else if (token == Token.LParen)
        {
            result = MakeLookupExpression(lhs, ParseParenthesizedExpression());
        }
        else if (token is StringLiteralToken)
        {
            CheckLanguageVersion40("a string literal after `?`");
            throw new InvalidOperationException();
        }
        else if (token == Token.Dollar)
        {
            CheckLanguageVersion40("a variable reference directly after `?`");
            throw new InvalidOperationException();
        }
        else if (token == Token.Dot)
        {
            CheckLanguageVersion40("`.` after `?`");
            throw new InvalidOperationException();
        }
        else
        {
            Grumble("Unexpected " + token + " after '?'");
            throw new InvalidOperationException();
        }
        SetLocation(result, offset);
        return result;
    }

    /// <summary>Makes a lookup expression, through the configuration.</summary>
    /// <param name="lhs">The maps or arrays.</param>
    /// <param name="rhs">The keys.</param>
    protected Expression MakeLookupExpression(Expression lhs, Expression rhs) =>
        _env.Configuration.MakeLookupExpression(lhs, rhs, LanguageVersion >= 40);

    /// <summary>
    /// Parses a map type, <c>map(*)</c> or <c>map(K, V)</c>; the current token is the keyword
    /// <c>map</c>.
    /// </summary>
    /// <exception cref="XPathException">A syntax error, or the map syntax isn't enabled.</exception>
    protected IItemType ParseMapItemType()
    {
        CheckMapExtensions();
        NextToken();
        ReadToken(Token.LParen);
        if (T.CurrentToken == Token.Star)
        {
            // Allow both to be safe
            NextToken();
            ReadToken(Token.RParen);
            return MapType.AnyMapType;
        }
        var keyType = ParseItemType();
        ReadToken(Token.Comma);
        var valueType = ParseSequenceType();
        ReadToken(Token.RParen);
        if (keyType is not IPlainType plainKeyType)
        {
            Grumble("Key type of a map must be an atomic or pure union type: found " + keyType);
            return null!;
        }
        return new MapType(plainKeyType, valueType);
    }

    /// <summary>
    /// Parses a map constructor, <c>map { K : V, ... }</c>; the current token is the left curly
    /// bracket. Constant maps are built now; otherwise the entries are <c>map:entry</c> calls,
    /// merged with <c>map:merge</c> (rejecting duplicate keys, XQDY0137).
    /// </summary>
    /// <exception cref="XPathException">A syntax error, or a duplicate constant key.</exception>
    protected Expression ParseMapConstructor()
    {
        CheckMapExtensions();

        // have read the "map {" or bare "{"
        var offset = T.CurrentTokenStartOffset;
        var operands = new List<Expression>();
        var allLiteralKeys = true;
        var allStringKeys = true;
        var allLiteralValues = true;
        NextToken();
        if (T.CurrentToken != Token.RCurly)
        {
            var seq = 0;
            while (true)
            {
                seq++;
                var key = ParseExprSingle();
                if (!(key is Literal { GroundedValue: AtomicValue }))
                {
                    allLiteralKeys = false;
                }
                if (key is not StringLiteral)
                {
                    allStringKeys = false;
                }
                if (T.CurrentToken == Token.ColonEquals)
                {
                    Grumble("The ':=' notation is no longer accepted in map expressions: use ':' instead");
                }
                if (T.CurrentToken == Token.Colon)
                {
                    NextToken();
                    var value = ParseExprSingle();
                    operands.Add(MapFunctionSet.GetInstance(LanguageVersion).MakeFunction("entry", 2).MakeFunctionCall(key, value));
                    if (value is not Literal)
                    {
                        allLiteralValues = false;
                    }
                }
                else
                {
                    CheckSyntaxExtensions("nested expressions in map constructors");
                    allLiteralKeys = false;
                    allLiteralValues = false;
                    allStringKeys = false;
                    var finalSeq = seq;
                    RoleDiagnostic Role() => new(RoleDiagnostic.MapConstructor, "", finalSeq);
                    key = new ItemChecker(key, MapType.AnyMapType, Role);
                    operands.Add(key);
                }
                if (T.CurrentToken == Token.RCurly)
                {
                    break;
                }
                ReadToken(Token.Comma);
                if (T.CurrentToken == Token.RCurly)
                {
                    Grumble("Comma is not allowed after final entry in map constructor");
                }
            }
        }
        NextToken();

        Expression result;
        switch (operands.Count)
        {
            case 0:
                result = Literal.MakeLiteral(EmptyMap.GetInstance(LanguageVersion));
                break;
            case 1:
                if (allLiteralKeys && allLiteralValues)
                {
                    var operand = (FunctionCall)operands[0];
                    var key = (Literal)operand.GetArguments()[0];
                    var value = (Literal)operand.GetArguments()[1];
                    var sem = new SingleEntryMap((AtomicValue)key.GroundedValue, value.GroundedValue, LanguageVersion);
                    result = Literal.MakeLiteral(sem);
                }
                else
                {
                    var optionsBuilder = AbstractFixedMap.GetBuilder(LanguageVersion);
                    optionsBuilder.Put(new StringValue("duplicates"), MapItem.MapConstructorDuplicatesAction);
                    optionsBuilder.Put(new QNameValue("", NamespaceUri.Saxon, "allow-streaming"), BooleanValue.False);
                    var optionsMap = optionsBuilder.GetCompletedMap();
                    result = MapFunctionSet.GetInstance(LanguageVersion).MakeFunction("merge", 2)
                        .MakeFunctionCall(operands[0], Literal.MakeLiteral(optionsMap));
                    result.SetRetainedStaticContext(_env.MakeRetainedStaticContext());
                }
                break;
            default:
                // Check for duplicates now, among key values that are statically known
                var matchKeys = new HashSet<IAtomicMatchKey>();
                foreach (var operand in operands)
                {
                    if (operand.IsCallOn<MapFunctionSet.MapEntry>() &&
                        ((FunctionCall)operand).GetArg(0) is Literal keyLiteral)
                    {
                        var keyValue = (AtomicValue)keyLiteral.GroundedValue;
                        var key = keyValue.AsMapKey(LanguageVersion)!;
                        if (!matchKeys.Add(key))
                        {
                            Grumble("Duplicate key + " + Err.Depict(keyValue) + " in map constructor", "XQDY0137");
                            return null!;
                        }
                    }
                }

                if (allLiteralKeys && allLiteralValues)
                {
                    if (allStringKeys)
                    {
                        // The Java passes only the number of entries, where this constructor takes the
                        // XPath version, so a map of 40 or more entries gets 4.0 key rules (SAXON-BUGS.md, bug 31).
                        var mapBuilder = new StringMapBuilder(operands.Count, LanguageVersion);
                        foreach (var expression in operands)
                        {
                            var operand = (FunctionCall)expression;
                            var keyExp = (StringLiteral)operand.GetArguments()[0];
                            var valueExp = (Literal)operand.GetArguments()[1];
                            mapBuilder.Put(keyExp.UnicodeString, valueExp.GroundedValue);
                        }
                        result = Literal.MakeLiteral(mapBuilder.GetCompletedMap());
                    }
                    else
                    {
                        var builder = AbstractFixedMap.GetBuilder(LanguageVersion);
                        foreach (var expression in operands)
                        {
                            var operand = (FunctionCall)expression;
                            var keyExp = (Literal)operand.GetArguments()[0];
                            var valueExp = (Literal)operand.GetArguments()[1];
                            builder.Put((AtomicValue)keyExp.GroundedValue, valueExp.GroundedValue);
                        }
                        result = Literal.MakeLiteral(builder.GetCompletedMap());
                    }
                }
                else
                {
                    var block = new Block(operands.ToArray());
                    MapItem optionsMap;
                    if (allLiteralKeys)
                    {
                        optionsMap = EmptyMap.GetInstance(LanguageVersion);
                    }
                    else
                    {
                        var optionsBuilder = AbstractFixedMap.GetBuilder(LanguageVersion);
                        optionsBuilder.Put(new StringValue("duplicates"), MapItem.MapConstructorDuplicatesAction);
                        optionsBuilder.Put(new QNameValue("", NamespaceUri.Saxon, "allow-streaming"), BooleanValue.True);
                        optionsMap = optionsBuilder.GetCompletedMap();
                    }
                    result = MapFunctionSet.GetInstance(LanguageVersion).MakeFunction("merge", 2)
                        .MakeFunctionCall(block, Literal.MakeLiteral(optionsMap));
                    result.SetRetainedStaticContext(_env.MakeRetainedStaticContext());
                }
                break;
        }
        SetLocation(result, offset);
        return result;
    }

    /// <summary>Checks that XPath 3.1 syntax is enabled.</summary>
    /// <exception cref="XPathException">It isn't.</exception>
    protected void CheckLanguageVersion31()
    {
        if (LanguageVersion < 31)
        {
            Grumble("The XPath parser is not configured to allow use of XPath 3.1 syntax");
        }
    }

    /// <summary>Checks that 4.0 syntax is enabled (never, in Saxon-HE).</summary>
    /// <exception cref="XPathException">It isn't.</exception>
    protected void CheckLanguageVersion40()
    {
        if (LanguageVersion < 40)
        {
            Grumble("The parser is not configured to allow use of " + LanguageName + " 4.0 syntax");
        }
    }

    /// <summary>Checks that 4.0 syntax is enabled (never, in Saxon-HE).</summary>
    /// <param name="feature">The feature that needs it, for the message.</param>
    /// <exception cref="XPathException">It isn't.</exception>
    protected void CheckLanguageVersion40(string feature)
    {
        if (LanguageVersion < 40)
        {
            Grumble("The parser is not configured to allow use of " + LanguageName +
                    " 4.0 syntax, which is needed when using " + feature);
        }
    }

    /// <summary>Declares a range variable, bringing it into scope.</summary>
    /// <param name="declaration">The variable.</param>
    public void DeclareRangeVariable(ILocalBinding declaration) => _rangeVariables.Add(declaration);

    /// <summary>Takes the innermost range variable out of scope.</summary>
    public void UndeclareRangeVariable() => _rangeVariables.RemoveAt(_rangeVariables.Count - 1);

    /// <summary>The innermost range variable with a name, or null.</summary>
    /// <param name="qName">The name.</param>
    /// <returns>The variable, or null.</returns>
    /// <remarks>Then it looks in the scopes outside the inline functions being parsed.</remarks>
    protected ILocalBinding? FindRangeVariable(StructuredQName qName)
    {
        for (var v = _rangeVariables.Count - 1; v >= 0; v--)
        {
            var b = _rangeVariables[v];
            if (b.VariableQName.Equals(qName))
            {
                return b;
            }
        }
        return FindOuterRangeVariable(qName);
    }

    /// <summary>Resolves a lexical QName and allocates its fingerprint.</summary>
    /// <param name="qname">The lexical QName.</param>
    /// <param name="useDefault">Whether an unprefixed name is in the default element namespace.</param>
    /// <returns>The fingerprint.</returns>
    /// <exception cref="XPathException">A bad name or an undeclared prefix.</exception>
    public int MakeFingerprint(string qname, bool useDefault)
    {
        if (ScanOnly)
        {
            return StandardNames.XmlSpace;
        }
        try
        {
            var defaultNS = useDefault ? _env.DefaultElementNamespace : NamespaceUri.Null;
            var sq = QNames.Parse(qname, defaultNS);
            return _env.Configuration.NamePool.AllocateFingerprint(sq.NamespaceUri, sq.LocalPart);
        }
        catch (XPathException e)
        {
            Grumble(e.Message, e.ErrorCodeQName);
            return -1;
        }
    }

    /// <summary>Resolves a lexical QName, letting any error through as it is.</summary>
    /// <param name="qname">The lexical QName or EQName.</param>
    /// <param name="defaultUri">The namespace for an unprefixed name.</param>
    /// <returns>The name.</returns>
    /// <exception cref="XPathException">A bad name or an undeclared prefix.</exception>
    public StructuredQName MakeStructuredQNameSilently(string qname, NamespaceUri defaultUri) =>
        ScanOnly ? NamespaceUri.Saxon.QName("dummy") : QNames.Parse(qname, defaultUri);

    /// <summary>Makes a node name from a lexical QName, allocating its fingerprint.</summary>
    /// <param name="qname">The lexical QName or EQName.</param>
    /// <param name="useDefault">Whether an unprefixed name is in the default element namespace.</param>
    /// <returns>The name.</returns>
    /// <exception cref="XPathException">A bad name or an undeclared prefix.</exception>
    public INodeName MakeNodeName(string qname, bool useDefault)
    {
        var sq = MakeStructuredQNameSilently(qname, useDefault ? _env.DefaultElementNamespace : NamespaceUri.Null);
        var prefix = sq.Prefix;
        var uri = sq.NamespaceUri;
        var local = sq.LocalPart;
        if (uri.IsEmpty)
        {
            var fp = _env.Configuration.NamePool.AllocateFingerprint(NamespaceUri.Null, local);
            return new NoNamespaceName(local, fp);
        }
        var fp2 = _env.Configuration.NamePool.AllocateFingerprint(uri, local);
        return new FingerprintedQName(prefix, uri, local, fp2);
    }

    /// <summary>Resolves a lexical QName, reporting any error as a static error.</summary>
    /// <param name="qname">The lexical QName or EQName.</param>
    /// <param name="defaultUri">The namespace for an unprefixed name.</param>
    /// <returns>The name.</returns>
    /// <exception cref="XPathException">A bad name or an undeclared prefix.</exception>
    public StructuredQName MakeStructuredQName(string qname, NamespaceUri defaultUri)
    {
        try
        {
            return MakeStructuredQNameSilently(qname, defaultUri);
        }
        catch (XPathException err)
        {
            Grumble(err.Message, err.ErrorCodeQName);
            throw;
        }
    }

    /// <summary>Makes a name test, applying the static context's rule for unprefixed element names.</summary>
    /// <param name="nodeKind">The node kind.</param>
    /// <param name="qname">The lexical QName.</param>
    /// <param name="useDefault">Whether the default element namespace may apply.</param>
    /// <returns>The name test.</returns>
    /// <exception cref="XPathException">A bad name or an undeclared prefix.</exception>
    public IQNameTest MakeNameTest(int nodeKind, string qname, bool useDefault)
    {
        if (qname is null)
        {
            throw new ArgumentNullException(nameof(qname));
        }
        var pool = _env.Configuration.NamePool;
        var defaultNS = NamespaceUri.Null;
        var isNCName = !qname.StartsWith("Q{", StringComparison.Ordinal) && qname.IndexOf(':') < 0;
        if (useDefault && nodeKind == SaxonType.Element && isNCName)
        {
            switch (_env.UnprefixedElementMatchingPolicy)
            {
                case UnprefixedElementMatchingPolicy.DefaultNamespace:
                    defaultNS = _env.DefaultElementNamespace;
                    break;
                case UnprefixedElementMatchingPolicy.DefaultNamespaceOrNone:
                    {
                        defaultNS = _env.DefaultElementNamespace;
                        var q = MakeStructuredQName(qname, defaultNS);
                        var fp1 = pool.AllocateFingerprint(q.NamespaceUri, q.LocalPart);
                        IQNameTest test1 = new SpecificQNameTest(pool, fp1);
                        var fp2 = pool.AllocateFingerprint(NamespaceUri.Null, q.LocalPart);
                        IQNameTest test2 = new SpecificQNameTest(pool, fp2);
                        return new UnionQNameTest(test1, test2);
                    }
                case UnprefixedElementMatchingPolicy.AnyNamespace:
                    if (!NameChecker.IsValidNCName(qname))
                    {
                        Grumble("Invalid name '" + qname + "'");
                    }
                    return new LocalQNameTest(qname);
            }
        }
        var qName = MakeStructuredQName(qname, defaultNS);
        return new SpecificQNameTest(qName, pool);
    }

    /// <summary>Makes a test for names in the namespace bound to a prefix (or given as <c>Q{uri}</c>).</summary>
    /// <param name="prefix">The prefix, or <c>Q{uri}</c>.</param>
    /// <returns>The name test.</returns>
    /// <exception cref="XPathException">An undeclared prefix.</exception>
    public NamespaceQNameTest MakeNamespaceQNameTest(string prefix)
    {
        if (prefix is null)
        {
            throw new ArgumentNullException(nameof(prefix));
        }
        if (ScanOnly)
        {
            return new NamespaceQNameTest(NamespaceUri.Saxon);
        }
        if (prefix.StartsWith("Q{", StringComparison.Ordinal))
        {
            var uri = prefix.Substring(2, prefix.Length - 3);
            return new NamespaceQNameTest(NamespaceUri.Of(uri));
        }
        try
        {
            var sq = QNames.Parse(prefix + ":dummy", NamespaceUri.Null);
            return new NamespaceQNameTest(sq.NamespaceUri);
        }
        catch (XPathException err)
        {
            Grumble(err.Message, err.ErrorCodeQName);
            throw;
        }
    }

    /// <summary>Makes a test for one name, a lexical QName or EQName (no default namespace).</summary>
    /// <param name="qname">The name.</param>
    /// <returns>The name test.</returns>
    /// <exception cref="XPathException">The name is invalid or its prefix is undeclared.</exception>
    public IQNameTest MakeQNameTest(string qname)
    {
        var pool = _env.Configuration.NamePool;
        var q = MakeStructuredQName(qname, NamespaceUri.Null);
        var fp = pool.AllocateFingerprint(q.NamespaceUri, q.LocalPart);
        return new SpecificQNameTest(pool, fp);
    }

    /// <summary>Makes a test for a local name in any namespace (<c>*:name</c>).</summary>
    /// <param name="localName">The local name.</param>
    /// <returns>The name test.</returns>
    /// <exception cref="XPathException">The local name isn't a valid NCName.</exception>
    public LocalQNameTest MakeLocalQNameTest(string localName)
    {
        if (localName is null)
        {
            throw new ArgumentNullException(nameof(localName));
        }
        if (!NameChecker.IsValidNCName(StringTool.CodePoints(localName)))
        {
            Grumble("Local name [" + localName + "] contains invalid characters");
        }
        return new LocalQNameTest(localName);
    }

    /// <summary>Sets an expression's location to the current token, unless it has one.</summary>
    /// <param name="exp">The expression.</param>
    protected void SetLocation(Expression exp) => SetLocation(exp, T.CurrentTokenStartOffset);

    /// <summary>Sets an expression's location to an offset in the expression, unless it has one.</summary>
    /// <param name="exp">The expression.</param>
    /// <param name="offset">The offset.</param>
    public void SetLocation(Expression? exp, int offset)
    {
        if (exp is not null && (exp.Location is null || ReferenceEquals(exp.Location, Loc.None)))
        {
            exp.SetLocation(MakeLocation(offset));
        }
    }

    /// <summary>Sets a FLWOR clause's location to an offset in the expression, and its package.</summary>
    /// <param name="clause">The clause.</param>
    /// <param name="offset">The offset.</param>
    public void SetLocation(Flwor.Clause clause, int offset)
    {
        if (clause is null)
        {
            throw new ArgumentNullException(nameof(clause));
        }
        clause.Location = MakeLocation(offset);
        clause.PackageData = _env.PackageData;
    }

    /// <summary>The location of an offset in the expression.</summary>
    /// <param name="offset">The offset.</param>
    /// <returns>The location.</returns>
    public ILocation MakeLocation(int offset)
    {
        var line = T.GetLineNumber(offset);
        var column = T.GetColumnNumber(offset);
        return MakeNestedLocation(_env.ContainingLocation, line, column, null);
    }

    /// <summary>The location of the current token, reusing the last one made when it's the same.</summary>
    /// <returns>The location.</returns>
    public ILocation MakeLocation()
    {
        if (T.LineNumber == _mostRecentLocation.LineNumber &&
            T.ColumnNumber == _mostRecentLocation.ColumnNumber &&
            string.Equals(_env.SystemId, _mostRecentLocation.SystemId, StringComparison.Ordinal))
        {
            return _mostRecentLocation;
        }
        _mostRecentLocation = MakeNestedLocation(_env.ContainingLocation, T.LineNumber, T.ColumnNumber, null);
        return _mostRecentLocation;
    }

    /// <summary>
    /// A location within the expression: a plain <see cref="Loc"/> when the expression stands
    /// alone, otherwise a <see cref="NestedLocation"/> inside its container (such as an XSLT attribute).
    /// </summary>
    /// <param name="containingLoc">The location of the expression's container.</param>
    /// <param name="line">The line within the expression, from 0.</param>
    /// <param name="column">The column within the expression, from 0.</param>
    /// <param name="nearbyText">Text near the location, for messages, or null.</param>
    /// <returns>The location.</returns>
    /// <remarks>
    /// An expression that stands alone has no real container. The Java still nests a location
    /// with nearby text (as a syntax error's has) in that container, whose line is -1, so the
    /// error is reported two lines too early and one column too early (SAXON-BUGS.md, 25).
    /// The port nests it in line 1 of the expression instead, and counts columns from 1, as
    /// it does for a plain <see cref="Loc"/>.
    /// </remarks>
    public ILocation MakeNestedLocation(ILocation containingLoc, int line, int column, string? nearbyText)
    {
        if (containingLoc is null)
        {
            throw new ArgumentNullException(nameof(containingLoc));
        }
        var standalone = containingLoc is Loc && containingLoc.LineNumber <= 1 && containingLoc.ColumnNumber == -1;
        if (standalone && nearbyText is null)
        {
            return new Loc(_env.SystemId, line + 1, column + 1);
        }
        if (standalone)
        {
            return new NestedLocation(new Loc(_env.SystemId, 1, -1), line, column + 1, nearbyText) { CountsColumnsFromOne = true };
        }
        return new NestedLocation(containingLoc, line, column, nearbyText);
    }

    /// <summary>
    /// Gives an expression the current retained static context. (A subclass can add tracing,
    /// as the Java's XQuery parser does.)
    /// </summary>
    /// <param name="exp">The expression.</param>
    /// <param name="qName">The name of the variable bound, if any.</param>
    /// <returns>The expression.</returns>
    public virtual Expression MakeTracer(Expression exp, StructuredQName? qName)
    {
        if (exp is null)
        {
            throw new ArgumentNullException(nameof(exp));
        }
        exp.SetRetainedStaticContextLocally(_env.MakeRetainedStaticContext());
        return exp;
    }

    /// <summary>Whether the current token is a keyword.</summary>
    /// <param name="s">The keyword.</param>
    public bool IsKeyword(string s) => IsKeyword(T.CurrentToken, s);

    /// <summary>If the current token is a keyword, moves past it.</summary>
    /// <param name="s">The keyword.</param>
    /// <returns>Whether it was.</returns>
    /// <exception cref="XPathException">A lexical error.</exception>
    public bool TryKeyword(string s)
    {
        var result = IsKeyword(T.CurrentToken, s);
        if (result)
        {
            NextToken();
        }
        return result;
    }

    /// <summary>Whether a token is a keyword.</summary>
    /// <param name="tok">The token.</param>
    /// <param name="s">The keyword.</param>
    public static bool IsKeyword(Token tok, string s) => tok is NameToken n && n.Value == s;

    /// <summary>Whether the current and next tokens are two keywords.</summary>
    /// <param name="s1">The first keyword.</param>
    /// <param name="s2">The second keyword.</param>
    public bool IsKeywordPair(string s1, string s2) => IsKeyword(s1) && IsKeyword(T.PeekAhead(), s2);

    /// <summary>If the current and next tokens are two keywords, moves past them.</summary>
    /// <param name="s1">The first keyword.</param>
    /// <param name="s2">The second keyword.</param>
    /// <returns>Whether they were.</returns>
    /// <exception cref="XPathException">A lexical error.</exception>
    public bool TryKeywordPair(string s1, string s2)
    {
        var result = IsKeyword(s1) && IsKeyword(T.PeekAhead(), s2);
        if (result)
        {
            NextToken();
            NextToken();
        }
        return result;
    }

    /// <summary>Reads <c>$name</c> and resolves the name.</summary>
    /// <returns>The variable's name.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    protected StructuredQName ReadVariableName()
    {
        ReadToken(Token.Dollar);
        var name = ReadName();
        return MakeStructuredQName(name, NamespaceUri.Null);
    }

    /// <summary>
    /// A location inside a container, such as an XPath expression in an XSLT attribute: the line
    /// is counted from the container's line.
    /// </summary>
    public sealed class NestedLocation : ILocation
    {
        /// <summary>Creates the location.</summary>
        /// <param name="containingLocation">The container's location.</param>
        /// <param name="localLineNumber">The line within the container, from 0.</param>
        /// <param name="localColumnNumber">The column.</param>
        /// <param name="nearbyText">Text near the location, for messages, or null.</param>
        public NestedLocation(ILocation containingLocation, int localLineNumber, int localColumnNumber, string? nearbyText)
        {
            ContainingLocation = (containingLocation ?? throw new ArgumentNullException(nameof(containingLocation))).SaveLocation();
            LocalLineNumber = localLineNumber;
            ColumnNumber = localColumnNumber;
            NearbyText = nearbyText;
        }

        /// <summary>The container's location.</summary>
        public ILocation ContainingLocation { get; }

        /// <summary>The column: from 0, as in the Java, unless <see cref="CountsColumnsFromOne"/>.</summary>
        public int ColumnNumber { get; }

        /// <summary>
        /// Whether <see cref="ColumnNumber"/> counts from 1. New in the port: true for an
        /// expression that stands alone (<see cref="MakeNestedLocation"/>, SAXON-BUGS.md 25), so
        /// that a message, which adds 1 to a nested location's column, doesn't add it twice.
        /// </summary>
        public bool CountsColumnsFromOne { get; set; }

        /// <inheritdoc/>
        public string? SystemId => ContainingLocation.SystemId;

        /// <inheritdoc/>
        public string? PublicId => ContainingLocation.PublicId;

        /// <summary>The line within the container, from 0.</summary>
        public int LocalLineNumber { get; }

        /// <inheritdoc/>
        public int LineNumber => ContainingLocation.LineNumber + LocalLineNumber;

        /// <summary>Text near the location, for messages, or null.</summary>
        public string? NearbyText { get; }

        /// <inheritdoc/>
        public ILocation SaveLocation() => this;
    }
}
