// Ported from net/sf/saxon/expr/parser/Tokenizer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Numerics;
using Saxon.Om;
using Saxon.Str;
using Saxon.Trans;
using Saxon.Value;

namespace Saxon.Expr.Parser;

/// <summary>
/// The tokenizer for XPath and XQuery expressions.
/// </summary>
/// <remarks>
/// <para>
/// As in Saxon 13, tokenizing doesn't depend on the syntactic context: the tokenizer doesn't
/// decide whether <c>*</c> is a multiplication, a wildcard or an occurrence indicator, but leaves
/// that to the parser. It reads one token ahead (<see cref="PeekAhead"/>).
/// </para>
/// <para>
/// Complex tokens (string templates, string constructors and XQuery direct element
/// constructors) contain embedded expressions in curly braces. The tokenizer recognises them by
/// their first characters and hands the parser a <see cref="ComplexToken"/>, whose characters the
/// parser then reads with <see cref="NextChar"/>; at the opening brace of an embedded expression
/// the parser calls <see cref="StartEmbeddedExpression"/>, so that the matching closing brace
/// ends the expression.
/// </para>
/// <para>
/// The Java's public fields are properties. Line and column numbers start at zero.
/// </para>
/// </remarks>
internal sealed class Tokenizer
{
    /// <summary>The character <see cref="NextChar"/> and <see cref="PeekChar"/> return at the end of the input.</summary>
    public const char Nul = (char)0;

    /// <summary>Finish when the end of the input is reached. (Java <c>END_OF_INPUT</c>.)</summary>
    public static readonly Func<Tokenizer, bool> EndOfInput =
        tok => tok.InputOffset >= tok._inputLength;

    /// <summary>Finish at a closing curly brace that matches. (Java <c>CLOSING_CURLY</c>.)</summary>
    public static readonly Func<Tokenizer, bool> ClosingCurly =
        tok => tok.InputOffset < tok._inputLength
            && tok.Input[tok.InputOffset] == '}'
            && tok._braceDepth <= 0;

    private Token _nextToken = Token.Eof;
    private int _nextTokenStartOffset;
    private int _inputLength;
    private int _lineNumber = 1;
    private int _nextLineNumber = 1;
    private int _braceDepth;
    private readonly Stack<int> _braceDepthStack = new();
    private readonly Stack<Func<Tokenizer, bool>> _finishConditionStack = new();
    private List<int>? _newlineOffsets;
    private Func<Tokenizer, bool> _finishCondition = EndOfInput;

    /// <summary>
    /// A condition that finishes when a keyword is reached (not followed by a letter or digit).
    /// </summary>
    /// <param name="keyword">The keyword that ends the expression.</param>
    public static Func<Tokenizer, bool> FinishOnKeyword(string keyword)
    {
        if (keyword is null)
        {
            throw new ArgumentNullException(nameof(keyword));
        }
        return tok =>
        {
            if (tok.InputOffset >= tok._inputLength)
            {
                return true;
            }
            if (string.CompareOrdinal(tok.Input, tok.InputOffset, keyword, 0, keyword.Length) == 0
                && tok.Input.Length - tok.InputOffset >= keyword.Length)
            {
                var beyond = tok.InputOffset + keyword.Length >= tok._inputLength
                    ? Nul
                    : tok.Input[tok.InputOffset + keyword.Length];
                return !char.IsLetterOrDigit(beyond);
            }
            return false;
        };
    }

    /// <summary>The current token; <see cref="Token.Eof"/> at the end of the tokenized input.</summary>
    public Token CurrentToken { get; set; } = Token.Eof;

    /// <summary>Where the current token starts in the input.</summary>
    public int CurrentTokenStartOffset { get; set; }

    /// <summary>The string being tokenized.</summary>
    public string Input { get; set; } = "";

    /// <summary>The current position in the input.</summary>
    public int InputOffset { get; set; }

    /// <summary>Whether this is XQuery rather than XPath.</summary>
    public bool IsXQuery { get; set; }

    /// <summary>The language level, times ten: 20, 30, 31 or 40.</summary>
    public int LanguageLevel { get; set; } = 20;

    /// <summary>Whether Saxon's syntax extensions are allowed.</summary>
    public bool AllowSaxonExtensions { get; set; }

    /// <summary>The token before the current one.</summary>
    public Token PrecedingToken { get; private set; } = Token.Unknown;

    /// <summary>
    /// Sets the condition that ends tokenizing. It's tested in <see cref="LookAhead"/> after
    /// whitespace and comments are skipped; when it holds, the next token is <see cref="Token.Eof"/>.
    /// </summary>
    /// <param name="condition">The finish condition.</param>
    public void SetFinishCondition(Func<Tokenizer, bool> condition) =>
        _finishCondition = condition ?? throw new ArgumentNullException(nameof(condition));

    /// <summary>Starts tokenizing a string; the tokens are then read with <see cref="Next"/>.</summary>
    /// <param name="input">The string.</param>
    /// <param name="start">Where to start in it.</param>
    /// <param name="end">Where to stop (the first character not read), or -1 for the end of the string.</param>
    /// <exception cref="XPathException">A lexical error, such as an unmatched quote.</exception>
    public void Tokenize(string input, int start, int end)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        _nextToken = Token.Eof;
        _nextTokenStartOffset = 0;
        InputOffset = start;
        Input = input;
        _lineNumber = 0;
        _nextLineNumber = 0;
        _inputLength = end == -1 ? input.Length : end;
        // The tokenizer reads one token ahead.
        LookAhead();
        Next();
    }

    /// <summary>Starts tokenizing again from the current position, for example after a direct element constructor.</summary>
    public void Restart() => Tokenize(Input, InputOffset, Input.Length);

    /// <summary>Moves to the next token, which becomes <see cref="CurrentToken"/>.</summary>
    /// <exception cref="XPathException">A lexical error.</exception>
    public void Next()
    {
        PrecedingToken = CurrentToken;
        CurrentToken = _nextToken;
        CurrentTokenStartOffset = _nextTokenStartOffset;
        _lineNumber = _nextLineNumber;
        if (CurrentToken is ComplexToken)
        {
            // A complex token has embedded expressions: the next token can't be read until
            // they have been parsed.
            _nextToken = Token.Unknown;
        }
        else if (CurrentToken != Token.Eof)
        {
            LookAhead();
        }
    }

    /// <summary>The next token, without moving to it.</summary>
    public Token PeekAhead() => _nextToken;

    /// <summary>The current token's name.</summary>
    /// <exception cref="InvalidCastException">The current token isn't a <see cref="NameToken"/>.</exception>
    public string CurrentName() => ((NameToken)CurrentToken).Value;

    /// <summary>
    /// Reads the next token ahead: the real work of tokenizing. The XQuery parser also calls it
    /// to carry on after XML-like syntax.
    /// </summary>
    /// <exception cref="XPathException">A lexical error.</exception>
    public void LookAhead()
    {
        SkipWhitespaceAndComments();
        if (_finishCondition(this))
        {
            _nextToken = Token.Eof;
            _nextTokenStartOffset = InputOffset;
            return;
        }
        PrecedingToken = _nextToken;
        _nextTokenStartOffset = InputOffset;
        while (true)
        {
            if (InputOffset >= _inputLength)
            {
                _nextToken = Token.Eof;
                return;
            }
            var c = Input[InputOffset++];
            switch (c)
            {
                case '/':
                    if (IsFollowedBy('/'))
                    {
                        InputOffset++;
                        _nextToken = Token.SlashSlash;
                        return;
                    }
                    _nextToken = Token.Slash;
                    return;
                case ':':
                    if (IsFollowedBy(':'))
                    {
                        InputOffset++;
                        _nextToken = Token.ColonColon;
                        return;
                    }
                    if (IsFollowedBy('='))
                    {
                        _nextToken = Token.ColonEquals;
                        InputOffset++;
                        return;
                    }
                    _nextToken = Token.Colon;
                    return;
                case '@':
                    _nextToken = Token.At;
                    return;
                case '?':
                    if (IsFollowedBy('['))
                    {
                        InputOffset++;
                        _nextToken = Token.QMarkLSqB;
                        return;
                    }
                    _nextToken = Token.QMark;
                    return;
                case '[':
                    _nextToken = Token.LSqB;
                    return;
                case ']':
                    _nextToken = Token.RSqB;
                    return;
                case '{':
                    _nextToken = Token.LCurly;
                    _braceDepth++;
                    return;
                case '}':
                    _nextToken = Token.RCurly;
                    _braceDepth--;
                    return;
                case ';':
                    _nextToken = Token.Semicolon;
                    return;
                case '%':
                    _nextToken = Token.Percent;
                    return;
                case '(':
                    if (IsFollowedBy('#') &&
                        (LanguageLevel < 40 ||
                         IsFollowedBy("# ") || IsFollowedBy("#\t") ||
                         IsFollowedBy("#\n") || IsFollowedBy("#\r")))
                    {
                        var pragmaStart = InputOffset - 1;
                        InputOffset++;
                        var nestingDepth = 1;
                        while (nestingDepth > 0 && InputOffset < _inputLength - 1)
                        {
                            if (Input[InputOffset] == '\n')
                            {
                                IncrementLineNumber();
                            }
                            else if (Input[InputOffset] == '#' && Input[InputOffset + 1] == ')')
                            {
                                nestingDepth--;
                                InputOffset++;
                            }
                            else if (Input[InputOffset] == '(' && Input[InputOffset + 1] == '#')
                            {
                                nestingDepth++;
                                InputOffset++;
                            }
                            InputOffset++;
                        }
                        if (nestingDepth > 0)
                        {
                            throw new XPathException("Unclosed XQuery pragma");
                        }
                        _nextToken = new PragmaToken(Input.Substring(pragmaStart, InputOffset - pragmaStart));
                        return;
                    }
                    if (IsFollowedBy(':'))
                    {
                        // A comment, (: ... :), which may be nested, and may be empty.
                        InputOffset++;
                        var nestingDepth = 1;
                        while (nestingDepth > 0 && InputOffset < _inputLength - 1)
                        {
                            if (Input[InputOffset] == '\n')
                            {
                                IncrementLineNumber();
                            }
                            else if (Input[InputOffset] == ':' && Input[InputOffset + 1] == ')')
                            {
                                nestingDepth--;
                                InputOffset++;
                            }
                            else if (Input[InputOffset] == '(' && Input[InputOffset + 1] == ':')
                            {
                                nestingDepth++;
                                InputOffset++;
                            }
                            InputOffset++;
                        }
                        if (nestingDepth > 0)
                        {
                            throw new XPathException("Unclosed XPath comment");
                        }
                        LookAhead();
                    }
                    else
                    {
                        _nextToken = Token.LParen;
                    }
                    return;
                case ')':
                    _nextToken = Token.RParen;
                    return;
                case '+':
                    _nextToken = Token.Plus;
                    return;
                case '-':
                    if (InputOffset < _inputLength && IsGreaterThanChar(Input[InputOffset]))
                    {
                        InputOffset++;
                        _nextToken = Token.ThinArrow;
                        return;
                    }
                    _nextToken = Token.Minus; // not detected if part of a name
                    return;
                case '=':
                    if (InputOffset < _inputLength && IsGreaterThanChar(Input[InputOffset]))
                    {
                        InputOffset++;
                        _nextToken = Token.FatArrow;
                        return;
                    }
                    if (IsFollowedBy("!>"))
                    {
                        InputOffset += 2;
                        _nextToken = Token.MappingArrow; // accepted in 4.0 only
                        return;
                    }
                    if (IsFollowedBy("?>"))
                    {
                        InputOffset += 2;
                        _nextToken = Token.MethodCall;
                        return;
                    }
                    _nextToken = Token.EqualsToken;
                    return;
                case '!':
                    if (IsFollowedBy('='))
                    {
                        InputOffset++;
                        _nextToken = Token.NE;
                        return;
                    }
                    _nextToken = Token.Bang;
                    return;
                case '*':
                    if (IsFollowedBy(':')
                        && InputOffset + 1 < _inputLength
                        && NameChecker.IsNCNameStartChar(Input[InputOffset + 1]))
                    {
                        InputOffset++;
                        var start = InputOffset;
                        for (; InputOffset < _inputLength; InputOffset++)
                        {
                            c = Input[InputOffset];
                            if (c == ':' || !NameChecker.IsNCNameChar(c))
                            {
                                break;
                            }
                        }
                        _nextToken = new WildcardToken("*", Input.Substring(start, InputOffset - start));
                        return;
                    }
                    _nextToken = Token.Star;
                    return;
                case '×':
                    if (LanguageLevel >= 40)
                    {
                        _nextToken = Token.MathMult;
                        return;
                    }
                    throw new XPathException("Multiply operator '×' is recognized only when XPath 4.0 is enabled");
                case '÷':
                    if (LanguageLevel >= 40)
                    {
                        _nextToken = Token.MathDivide;
                        return;
                    }
                    throw new XPathException("Divide operator '÷' is recognized only when XPath 4.0 is enabled");
                case ',':
                    _nextToken = Token.Comma;
                    return;
                case '$':
                    _nextToken = Token.Dollar;
                    return;
                case '~':
                    if (LanguageLevel < 40)
                    {
                        throw new XPathException("Tilde '~' requires XPath 4.0 to be enabled");
                    }
                    _nextToken = Token.Tilde;
                    return;
                case '>':
                    if (IsFollowedBy('='))
                    {
                        InputOffset++;
                        _nextToken = Token.GE;
                        return;
                    }
                    if (IsFollowedBy('>'))
                    {
                        InputOffset++;
                        _nextToken = Token.Follows;
                        return;
                    }
                    _nextToken = Token.GT;
                    return;
                case '<':
                    if (InputOffset < _inputLength)
                    {
                        int c2 = Input[InputOffset];
                        if (c2 == '=')
                        {
                            InputOffset++;
                            _nextToken = Token.LE;
                            return;
                        }
                        if (c2 == '<')
                        {
                            InputOffset++;
                            _nextToken = Token.Precedes;
                            return;
                        }
                        if (IsXQuery && c2 == '?')
                        {
                            if (ReadDirectPIConstructor())
                            {
                                return;
                            }
                        }
                        else if (IsXQuery && c2 == '!')
                        {
                            if (InputOffset + 1 < _inputLength)
                            {
                                int c3 = Input[InputOffset + 1];
                                if (c3 == '-' && ReadDirectCommentConstructor())
                                {
                                    return;
                                }
                            }
                        }
                        else if (IsXQuery && NameChecker.IsNCNameStartChar(c2))
                        {
                            var savedPosition = InputOffset;
                            if (ReadDirectElementConstructor())
                            {
                                _nextToken = new DirectElementConstructorToken(this, Input, savedPosition - 1);
                                return;
                            }
                        }
                    }
                    _nextToken = Token.LT;
                    return;
                case '|':
                    if (IsFollowedBy('|'))
                    {
                        InputOffset++;
                        _nextToken = Token.Concat;
                        return;
                    }
                    _nextToken = Token.VBar;
                    return;
                case '#':
                    _nextToken = Token.Hash;
                    return;
                case '.':
                    if (IsFollowedBy('.'))
                    {
                        InputOffset++;
                        _nextToken = Token.DotDot;
                        return;
                    }
                    if (InputOffset == _inputLength
                        || Input[InputOffset] < '0'
                        || Input[InputOffset] > '9')
                    {
                        _nextToken = Token.Dot;
                        return;
                    }
                    // Otherwise, a number starting with a decimal point.
                    ReadNumber(c);
                    return;
                case '0':
                    if (InputOffset < _inputLength && LanguageLevel >= 40)
                    {
                        if (Input[InputOffset] == 'x')
                        {
                            InputOffset++;
                            while (InputOffset < _inputLength && "0123456789abcdefABCDEF_".IndexOf(Input[InputOffset]) >= 0)
                            {
                                InputOffset++;
                            }
                            var body = Input.Substring(_nextTokenStartOffset + 2, InputOffset - _nextTokenStartOffset - 2);
                            if (body.StartsWith("_", StringComparison.Ordinal) || body.EndsWith("_", StringComparison.Ordinal))
                            {
                                throw new XPathException("Underscore not allowed at start or end of hex literal");
                            }
                            body = body.Replace("_", "");
                            _nextToken = new NumericLiteralToken(body, ParseHexLiteral(body), 16);
                            return;
                        }
                        if (Input[InputOffset] == 'b')
                        {
                            InputOffset++;
                            while (InputOffset < _inputLength && "01_".IndexOf(Input[InputOffset]) >= 0)
                            {
                                InputOffset++;
                            }
                            var body = Input.Substring(_nextTokenStartOffset + 2, InputOffset - _nextTokenStartOffset - 2);
                            if (body.StartsWith("_", StringComparison.Ordinal) || body.EndsWith("_", StringComparison.Ordinal))
                            {
                                throw new XPathException("Underscore not allowed at start or end of binary literal");
                            }
                            body = body.Replace("_", "");
                            _nextToken = new NumericLiteralToken(body, ParseBinaryLiteral(body), 2);
                            return;
                        }
                    }
                    // Otherwise, not a hexadecimal or binary literal.
                    ReadNumber(c);
                    return;
                case '1':
                case '2':
                case '3':
                case '4':
                case '5':
                case '6':
                case '7':
                case '8':
                case '9':
                    ReadNumber(c);
                    return;
                case '"':
                case '\'':
                    var litStr = new System.Text.StringBuilder(32);
                    while (true)
                    {
                        InputOffset = Input.IndexOf(c, InputOffset);
                        if (InputOffset < 0)
                        {
                            InputOffset = _nextTokenStartOffset + 1;
                            throw new XPathException("Unmatched quote in expression");
                        }
                        litStr.Append(Input, _nextTokenStartOffset + 1, InputOffset - _nextTokenStartOffset - 1);
                        InputOffset++;
                        if (InputOffset < _inputLength)
                        {
                            var n = Input[InputOffset];
                            if (n == c)
                            {
                                // Doubled delimiters.
                                litStr.Append(c);
                                _nextTokenStartOffset = InputOffset;
                                InputOffset++;
                            }
                            else
                            {
                                break;
                            }
                        }
                        else
                        {
                            break;
                        }
                    }
                    // Keep the line number right if there are newlines in the string.
                    for (var i = 0; i < litStr.Length; i++)
                    {
                        if (litStr[i] == '\n')
                        {
                            IncrementLineNumber(_nextTokenStartOffset + i + 1);
                        }
                    }
                    _nextToken = new StringLiteralToken(litStr.ToString());
                    return;
                case '`':
                    if (IsFollowedBy("`["))
                    {
                        if (!IsXQuery)
                        {
                            throw new XPathException("String constructors (starting '``[') are allowed only in XQuery, not XPath");
                        }
                        _nextToken = new StringConstructorToken(this, Input, InputOffset);
                        return;
                    }
                    _nextToken = new StringTemplateToken(this, Input, InputOffset);
                    return;
                case '\n':
                    IncrementLineNumber();
                    _nextTokenStartOffset = InputOffset;
                    break;
                case ' ':
                case '\t':
                case '\r':
                    _nextTokenStartOffset = InputOffset;
                    break;
                case 'Q':
                    if (IsFollowedBy('{'))
                    {
                        ReadEQName();
                        return;
                    }
                    ReadName(c);
                    return;
                default:
                    ReadName(c);
                    return;
            }
        }
    }

    // The digits of a numeric literal (the Java's fall-through to case '1').
    private void ReadNumber(char c)
    {
        // This can return tokens that aren't numbers, such as "23e" or "1.0e+", but only if
        // the expression as a whole is wrong; the numeric constructor catches them.
        var allowE = true;
        var allowSign = false;
        var allowDot = true;
        var keepGoing = true;
        var allowUnderscore = LanguageLevel >= 40;
        while (true)
        {
            switch (c)
            {
                case >= '0' and <= '9':
                    allowSign = false;
                    break;
                case '.':
                    if (allowDot)
                    {
                        allowDot = false;
                        allowSign = false;
                    }
                    else
                    {
                        InputOffset--;
                        keepGoing = false;
                    }
                    break;
                case '_':
                    if (allowUnderscore)
                    {
                        if (InputOffset >= _inputLength || "0123456789_".IndexOf(Input[InputOffset]) < 0)
                        {
                            throw new XPathException("Underscore must be followed by a digit (or another underscore)");
                        }
                        if (InputOffset < 2 || "0123456789_".IndexOf(Input[InputOffset - 2]) < 0)
                        {
                            throw new XPathException("Underscore must be preceded by a digit (or another underscore)");
                        }
                        break;
                    }
                    throw new XPathException("Underscore is not allowed in numeric literal unless 4.0 is enabled");
                case 'E':
                case 'e':
                    if (allowE)
                    {
                        allowSign = true;
                        allowE = false;
                    }
                    else
                    {
                        InputOffset--;
                        keepGoing = false;
                    }
                    break;
                case '+':
                case '-':
                    if (allowSign)
                    {
                        allowSign = false;
                    }
                    else
                    {
                        InputOffset--;
                        keepGoing = false;
                    }
                    break;
                default:
                    if (c is >= 'a' and <= 'z' || c > 127)
                    {
                        // This prevents the famous "10div 3".
                        throw new XPathException("Separator needed after numeric literal");
                    }
                    InputOffset--;
                    keepGoing = false;
                    break;
            }
            if (!keepGoing || InputOffset >= _inputLength)
            {
                break;
            }
            c = Input[InputOffset++];
        }
        var value = Input.Substring(_nextTokenStartOffset, InputOffset - _nextTokenStartOffset).Replace("_", "");
        _nextToken = new NumericLiteralToken(value, NumericValue.ParseNumber(value), 10);
    }

    // An EQName, Q{uri}local, or a wildcard Q{uri}* (bug 15399's syntax).
    private void ReadEQName()
    {
        var close = Input.IndexOf('}', InputOffset++);
        if (close < InputOffset)
        {
            throw new XPathException("Missing closing brace in EQName");
        }
        var uri = Whitespace.CollapseWhitespace(Input.Substring(InputOffset, close - InputOffset)); // bug 29708
        if (uri.IndexOf('{') >= 0)
        {
            throw new XPathException("EQName must not contain opening brace");
        }
        InputOffset = close + 1;
        var start = InputOffset;
        var isStar = false;
        while (InputOffset < _inputLength)
        {
            var c2 = Input[InputOffset];
            if (c2 > 0x80 || char.IsLetterOrDigit(c2) || c2 == '_' || c2 == '.' || c2 == '-'
                || (LanguageLevel >= 40 && c2 == ':' && InputOffset + 1 < _inputLength
                    && NameChecker.IsNCNameStartChar(Input[InputOffset + 1])))
            {
                InputOffset++;
            }
            else if (c2 == '*' && start == InputOffset)
            {
                InputOffset++;
                isStar = true;
                break;
            }
            else
            {
                break;
            }
        }
        var localName = Input.Substring(start, InputOffset - start);
        // An EQName is a NameToken, because it's allowed wherever a QName is.
        _nextToken = isStar
            ? new WildcardToken("Q{" + uri + "}", "*")
            : new NameToken("Q{" + uri + "}" + localName);
    }

    // A name (the Java's default case and case '_').
    private void ReadName(char c)
    {
        if (c < 0x80 && c != '_' && !char.IsLetter(c))
        {
            throw new XPathException("Invalid character '" + c + "' (x" + ((int)c).ToString("x", System.Globalization.CultureInfo.InvariantCulture) + ") in expression");
        }
        var foundColon = false;
        var breakLoop = false;
        for (; InputOffset < _inputLength; InputOffset++)
        {
            c = Input[InputOffset];
            switch (c)
            {
                case ':':
                    if (!foundColon)
                    {
                        // The first colon. If a name character follows, keep going; if "*",
                        // it's a wildcard; otherwise the colon ends the name.
                        if (InputOffset + 1 < _inputLength)
                        {
                            var nc = Input[InputOffset + 1];
                            if (nc == '*')
                            {
                                _nextToken = new WildcardToken(Input.Substring(_nextTokenStartOffset, InputOffset - _nextTokenStartOffset), "*");
                                InputOffset += 2;
                                return;
                            }
                            if (!NameChecker.IsNCNameStartChar(nc))
                            {
                                // For example "let $x:=2", "x:y:z", "x:2": end the token before the colon.
                                _nextToken = new NameToken(Input.Substring(_nextTokenStartOffset, InputOffset - _nextTokenStartOffset));
                                return;
                            }
                        }
                        foundColon = true;
                    }
                    else
                    {
                        // The second colon.
                        breakLoop = true;
                    }
                    break;
                case '.':
                case '-':
                case '_':
                    break;
                default:
                    if (c < 0x80 && !char.IsLetterOrDigit(c))
                    {
                        breakLoop = true;
                    }
                    break;
            }
            if (breakLoop)
            {
                break;
            }
        }
        _nextToken = new NameToken(Input.Substring(_nextTokenStartOffset, InputOffset - _nextTokenStartOffset));
    }

    private bool IsFollowedBy(char ch) => InputOffset < _inputLength && Input[InputOffset] == ch;

    private bool IsFollowedBy(string s) =>
        InputOffset + s.Length <= _inputLength
        && string.CompareOrdinal(Input, InputOffset, s, 0, s.Length) == 0;

    // Skips whitespace and comments from InputOffset, keeping the line numbers.
    private void SkipWhitespaceAndComments()
    {
        while (InputOffset < _inputLength)
        {
            var ch = Input[InputOffset];
            if (ch is ' ' or '\t' or '\r')
            {
                InputOffset++;
            }
            else if (ch == '\n')
            {
                InputOffset++;
                IncrementLineNumber();
            }
            else if (ch == '(' && InputOffset < _inputLength - 1 && Input[InputOffset + 1] == ':')
            {
                InputOffset += 2;
                var nestingDepth = 1;
                while (nestingDepth > 0 && InputOffset < _inputLength - 1)
                {
                    if (Input[InputOffset] == '\n')
                    {
                        IncrementLineNumber();
                    }
                    else if (Input[InputOffset] == ':' && Input[InputOffset + 1] == ')')
                    {
                        nestingDepth--;
                        InputOffset++;
                    }
                    else if (Input[InputOffset] == '(' && Input[InputOffset + 1] == ':')
                    {
                        nestingDepth++;
                        InputOffset++;
                    }
                    InputOffset++;
                }
                if (nestingDepth > 0)
                {
                    throw new XPathException("Unclosed XPath comment");
                }
            }
            else
            {
                return;
            }
        }
    }

    private static IntegerValue ParseHexLiteral(string body)
    {
        if (body.Length < 16)
        {
            if (body.Length == 0)
            {
                throw new XPathException("Empty hex literal");
            }
            return new Int64Value(Convert.ToInt64(body, 16));
        }
        // A leading zero keeps BigInteger.Parse from reading the top bit as a sign.
        return new BigIntegerValue(BigInteger.Parse("0" + body, System.Globalization.NumberStyles.AllowHexSpecifier, System.Globalization.CultureInfo.InvariantCulture));
    }

    private static IntegerValue ParseBinaryLiteral(string body)
    {
        if (body.Length < 64)
        {
            if (body.Length == 0)
            {
                throw new XPathException("Empty binary literal");
            }
            return new Int64Value(Convert.ToInt64(body, 2));
        }
        var big = BigInteger.Zero;
        foreach (var bit in body)
        {
            big = (big << 1) + (bit - '0');
        }
        return new BigIntegerValue(big);
    }

    private static bool IsGreaterThanChar(char c) => c == '>';

    /// <summary>
    /// Starts parsing an embedded expression in braces, inside content that is being read a
    /// character at a time. The position must be just after the opening brace. The state is saved,
    /// and tokenizing starts again here, finishing at the matching closing brace.
    /// </summary>
    /// <exception cref="XPathException">A lexical error, such as an unclosed comment.</exception>
    public void StartEmbeddedExpression()
    {
        if (Input[InputOffset - 1] != '{')
        {
            throw new InvalidOperationException("Embedded expression must start immediately after '{'");
        }
        _braceDepthStack.Push(_braceDepth);
        _finishConditionStack.Push(_finishCondition);
        _finishCondition = ClosingCurly;
        _braceDepth = 0;
        LookAhead();
        Next();
    }

    /// <summary>
    /// Ends an embedded expression: the position must be at its closing brace, and moves past
    /// it; the saved state is restored.
    /// </summary>
    /// <exception cref="XPathException">The input ends inside the embedded expression.</exception>
    public void EndEmbeddedExpression()
    {
        if (InputOffset >= _inputLength)
        {
            throw new XPathException("Reached end of input while processing an embedded expression: last token starts "
                                     + PrecedingToken).AsStaticError();
        }
        if (Input[InputOffset++] != '}')
        {
            throw new InvalidOperationException("Embedded expression must end at '}'");
        }
        _braceDepth = _braceDepthStack.Pop();
        _finishCondition = _finishConditionStack.Pop();
    }

    /// <summary>A copy of the tokenizer's position, to go back to with <see cref="RollbackTo"/> (limited backtracking).</summary>
    public Tokenizer CheckPoint()
    {
        var t2 = new Tokenizer();
        t2.CopyFrom(this);
        return t2;
    }

    /// <summary>Goes back to a position saved with <see cref="CheckPoint"/>.</summary>
    /// <param name="checkPoint">The saved copy.</param>
    public void RollbackTo(Tokenizer checkPoint) =>
        CopyFrom(checkPoint ?? throw new ArgumentNullException(nameof(checkPoint)));

    private void CopyFrom(Tokenizer z)
    {
        InputOffset = z.InputOffset;
        _lineNumber = z._lineNumber;
        PrecedingToken = z.PrecedingToken;
        CurrentToken = z.CurrentToken;
        _nextToken = z._nextToken;
        _braceDepth = z._braceDepth;
    }

    /// <summary>Moves the position for reading characters (with care).</summary>
    /// <param name="offset">The new position.</param>
    public void Reposition(int offset) => InputOffset = offset;

    /// <summary>
    /// Reads the next character, for XML-like syntax in XQuery and for string templates.
    /// </summary>
    /// <returns>The character, or <see cref="Nul"/> at the end of the input.</returns>
    public char NextChar()
    {
        if (InputOffset < _inputLength)
        {
            var c = Input[InputOffset++];
            if (c == '\n')
            {
                IncrementLineNumber();
                _lineNumber++;
            }
            return c;
        }
        InputOffset++; // in case of an UnreadChar()
        return Nul;
    }

    /// <summary>The next character, without reading it; <see cref="Nul"/> at the end of the input.</summary>
    public char PeekChar() => InputOffset < _inputLength ? Input[InputOffset] : Nul;

    /// <summary>The character after the next one, without reading; <see cref="Nul"/> at the end of the input.</summary>
    public char PeekChar2() => InputOffset < _inputLength - 1 ? Input[InputOffset + 1] : Nul;

    private void IncrementLineNumber()
    {
        _nextLineNumber++;
        _newlineOffsets ??= new List<int>(20);
        _newlineOffsets.Add(InputOffset - 1);
    }

    /// <summary>Counts a newline at a position in the input.</summary>
    /// <param name="offset">Where the newline is.</param>
    public void IncrementLineNumber(int offset)
    {
        _nextLineNumber++;
        _newlineOffsets ??= new List<int>(20);
        _newlineOffsets.Add(offset);
    }

    /// <summary>
    /// Steps back one character, and back a line if it was a newline. Does nothing once past the
    /// end of the input.
    /// </summary>
    public void UnreadChar()
    {
        if (InputOffset > _inputLength)
        {
            return;
        }
        if (Input[--InputOffset] == '\n')
        {
            _nextLineNumber--;
            _lineNumber--;
            _newlineOffsets?.RemoveAt(_newlineOffsets.Count - 1);
        }
    }

    /// <summary>The text near a position, for an error message.</summary>
    /// <param name="offset">Where the offending token starts, or -1 for the text just before the current position.</param>
    internal string RecentText(int offset)
    {
        if (offset == -1)
        {
            if (InputOffset > _inputLength)
            {
                InputOffset = _inputLength;
            }
            if (InputOffset < 34)
            {
                return Input.Substring(0, InputOffset);
            }
            return Whitespace.CollapseWhitespace("..." + Input.Substring(InputOffset - 30, 30));
        }
        var end = offset + 30;
        if (end > _inputLength)
        {
            end = _inputLength;
        }
        return Whitespace.CollapseWhitespace((offset > 0 ? "..." : "") + Input.Substring(offset, end - offset));
    }

    /// <summary>The line number of the current token, from zero.</summary>
    public int LineNumber => _lineNumber;

    /// <summary>The column number of the current token, from zero.</summary>
    public int ColumnNumber => (int)(GetLineAndColumn(CurrentTokenStartOffset) & 0x7fffffff);

    // The line number in the top half and the column number in the bottom half, from zero.
    private long GetLineAndColumn(int offset)
    {
        if (_newlineOffsets is null)
        {
            return offset;
        }
        for (var line = _newlineOffsets.Count - 1; line >= 0; line--)
        {
            var nloffset = _newlineOffsets[line];
            if (offset > nloffset)
            {
                return ((long)(line + 1) << 32) | (long)(offset - nloffset);
            }
        }
        return offset;
    }

    /// <summary>The line number of a position in the expression, from zero.</summary>
    /// <param name="offset">The position.</param>
    public int GetLineNumber(int offset) => (int)(GetLineAndColumn(offset) >> 32);

    /// <summary>The column number of a position in the expression, from zero.</summary>
    /// <param name="offset">The position.</param>
    public int GetColumnNumber(int offset) => (int)(GetLineAndColumn(offset) & 0x7fffffff);

    /// <summary>
    /// Reads an XQuery direct processing instruction constructor, if one starts here (just
    /// after the <c>&lt;</c>).
    /// </summary>
    /// <returns>Whether one was read.</returns>
    public bool ReadDirectPIConstructor()
    {
        var end = Input.IndexOf("?>", InputOffset, StringComparison.Ordinal);
        if (end < 0)
        {
            return false;
        }
        if (!LooksLikePI(Input.Substring(InputOffset + 1, end - InputOffset - 1)))
        {
            return false;
        }
        _nextToken = new DirectProcessingInstructionConstructorToken(Input.Substring(InputOffset + 1, end - InputOffset - 1));
        InputOffset = end + 2;
        return true;
    }

    // The Java matches Saxon's regular expression \i\c*(\s+.*)?; this checks it by hand: a name
    // start character, name characters, then optionally whitespace and anything but newlines.
    private static bool LooksLikePI(string s)
    {
        var cps = new List<int>(StringTool.CodePoints(s)).ToArray();
        if (cps.Length == 0 || !IsXmlNameStart(cps[0]))
        {
            return false;
        }
        var i = 1;
        while (i < cps.Length && IsXmlNameChar(cps[i]))
        {
            i++;
        }
        if (i == cps.Length)
        {
            return true;
        }
        if (!IsRegexSpace(cps[i]))
        {
            return false;
        }
        while (i < cps.Length && IsRegexSpace(cps[i]))
        {
            i++;
        }
        for (; i < cps.Length; i++)
        {
            if (cps[i] is '\n' or '\r')
            {
                return false;
            }
        }
        return true;
    }

    private static bool IsXmlNameStart(int c) => c == ':' || NameChecker.IsNCNameStartChar(c);

    private static bool IsXmlNameChar(int c) => c == ':' || NameChecker.IsNCNameChar(c);

    private static bool IsRegexSpace(int c) => c is ' ' or '\t' or '\n' or '\r';

    /// <summary>
    /// Reads an XQuery direct comment constructor, if one starts here (at the <c>!</c> of
    /// <c>&lt;!--</c>).
    /// </summary>
    /// <returns>Whether one was read.</returns>
    public bool ReadDirectCommentConstructor()
    {
        var start = InputOffset + 3;
        if (start > _inputLength)
        {
            return false;
        }
        var end = Input.IndexOf("-->", start, StringComparison.Ordinal);
        if (end < 0)
        {
            return false;
        }
        if (Input.Substring(InputOffset, 3) != "!--")
        {
            return false;
        }
        _nextToken = new DirectCommentConstructorToken(Input.Substring(start, end - start));
        InputOffset = end + 3;
        return true;
    }

    /// <summary>
    /// Whether what follows looks like an XQuery direct element constructor (the position is
    /// at the name start character after <c>&lt;</c>). The position doesn't change.
    /// </summary>
    public bool ReadDirectElementConstructor()
    {
        var pos = InputOffset;
        while (pos < _inputLength)
        {
            var c = Input[pos];
            if (c == ':' || NameChecker.IsNCNameChar(c))
            {
                pos++;
            }
            else
            {
                break;
            }
        }
        while (pos < _inputLength && Whitespace.IsWhite(Input[pos]))
        {
            pos++;
        }
        if (pos >= _inputLength)
        {
            return false;
        }
        int ch = Input[pos];
        if (ch == '/' && pos + 1 < _inputLength && Input[pos + 1] == '>')
        {
            return true;
        }
        if (ch == '>')
        {
            return true;
        }
        if (NameChecker.IsNCNameChar(ch))
        {
            // An attribute name followed by "=".
            var eq = Input.IndexOf('=', pos);
            if (eq < 0)
            {
                return false;
            }
            return NameChecker.IsQName(StringTool.CodePoints(Input.Substring(pos, eq - pos).Trim()));
        }
        return false;
    }
}
