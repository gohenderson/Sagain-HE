// Ported from net/sf/saxon/expr/parser/Token.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Value;

namespace Sagain.Expr.Parser;

/// <summary>
/// A lexical token of XPath or XQuery. The fixed tokens are static properties, compared by
/// identity; names, literals, wildcards and the other variable tokens are instances of the
/// subclasses.
/// </summary>
/// <remarks>
/// The Java's nested classes are top-level classes here, with <c>Token</c> added to their names
/// (<c>Token.NameToken</c> → <see cref="NameToken"/>, <c>Token.StringLiteral</c> →
/// <see cref="StringLiteralToken"/>, and so on), so they don't clash with the expressions of the
/// same names.
/// </remarks>
internal class Token
{
    private readonly string _display;

    /// <summary>A token that isn't an operator.</summary>
    /// <param name="display">The display form of the token, for diagnostics.</param>
    public Token(string display)
        : this(display, OperatorSymbol.NotAnOperator)
    {
    }

    /// <summary>A token that is an operator.</summary>
    /// <param name="display">The display form of the token, for diagnostics.</param>
    /// <param name="operatorSymbol">The operator the token stands for.</param>
    public Token(string display, OperatorSymbol operatorSymbol)
    {
        _display = display;
        OperatorSymbol = operatorSymbol;
    }

    /// <summary>The operator the token stands for, or <see cref="OperatorSymbol.NotAnOperator"/>.</summary>
    public OperatorSymbol OperatorSymbol { get; }

    /// <summary>The display form of the token.</summary>
    public override string ToString() => _display;

#pragma warning disable CS1591 // The tokens are the symbols they display.
    /// <summary>The end of the expression (a pseudo-token).</summary>
    public static readonly Token Eof = new("<eof>");
    public static readonly Token VBar = new("|", OperatorSymbol.Union);
    public static readonly Token Slash = new("/");
    public static readonly Token At = new("@");
    public static readonly Token LSqB = new("[");
    public static readonly Token RSqB = new("]");
    public static readonly Token LParen = new("(");
    public static readonly Token RParen = new(")");
    public static readonly Token LCurly = new("{");
    public static readonly Token RCurly = new("}");
    public static readonly Token EqualsToken = new("=", OperatorSymbol.EqualsSymbol);
    public static readonly Token Comma = new(",");
    public static readonly Token SlashSlash = new("//");
    public static readonly Token GT = new(">", OperatorSymbol.GT);
    public static readonly Token LT = new("<", OperatorSymbol.LT);
    public static readonly Token GE = new(">=", OperatorSymbol.GE);
    public static readonly Token LE = new("<=", OperatorSymbol.LE);
    public static readonly Token NE = new("!=", OperatorSymbol.NE);
    public static readonly Token Plus = new("+", OperatorSymbol.Plus);
    public static readonly Token Minus = new("-", OperatorSymbol.Minus);
    public static readonly Token MathMult = new("×", OperatorSymbol.Times);
    public static readonly Token MathDivide = new("÷", OperatorSymbol.Div);
    public static readonly Token MappingArrow = new("=!>", OperatorSymbol.MappingArrow);
    public static readonly Token Dollar = new("$");
    public static readonly Token Concat = new("||", OperatorSymbol.Concat);
    public static readonly Token Colon = new(":");
    public static readonly Token FatArrow = new("=>", OperatorSymbol.FatArrow);
    public static readonly Token ThinArrow = new("->", OperatorSymbol.ThinArrow);
    public static readonly Token MethodCall = new("?>", OperatorSymbol.MethodCall);
    public static readonly Token Bang = new("!", OperatorSymbol.Bang);
    public static readonly Token ColonColon = new("::");
    public static readonly Token Hash = new("#");
    public static readonly Token QMark = new("?", OperatorSymbol.Lookup);
    public static readonly Token QMarkLSqB = new("?[", OperatorSymbol.AMFilter);
    public static readonly Token Tilde = new("~");
    public static readonly Token ColonEquals = new(":=");
    public static readonly Token Percent = new("%");
    public static readonly Token Dot = new(".");
    public static readonly Token DotDot = new("..");
    public static readonly Token Star = new("*", OperatorSymbol.Times);
    public static readonly Token Follows = new(">>", OperatorSymbol.Follows);
    public static readonly Token Precedes = new("<<", OperatorSymbol.Precedes);
    public static readonly Token Semicolon = new(";");

    /// <summary>The start of the expression (a pseudo-token).</summary>
    public static readonly Token Unknown = new("<unknown>");
#pragma warning restore CS1591
}

/// <summary>A name: a QName, an EQName, a keyword or an operator name such as <c>div</c>. (Java <c>Token.NameToken</c>.)</summary>
internal class NameToken : Token
{
    /// <summary>A name token; names of operators get their operator.</summary>
    /// <param name="name">The name.</param>
    public NameToken(string name)
        : base(name, OperatorForName(name))
    {
    }

    /// <summary>The name.</summary>
    public string Value => base.ToString();

    /// <summary>The name in backticks.</summary>
    public override string ToString() => "`" + base.ToString() + "`";

    private static OperatorSymbol OperatorForName(string name) => name switch
    {
        "and" => OperatorSymbol.And,
        "or" => OperatorSymbol.Or,
        "div" => OperatorSymbol.Div,
        "idiv" => OperatorSymbol.IDiv,
        "mod" => OperatorSymbol.Mod,
        "eq" => OperatorSymbol.FEQ,
        "ne" => OperatorSymbol.FNE,
        "lt" => OperatorSymbol.FLT,
        "le" => OperatorSymbol.FLE,
        "gt" => OperatorSymbol.FGT,
        "ge" => OperatorSymbol.FGE,
        "is" => OperatorSymbol.Is,
        "union" => OperatorSymbol.Union,
        "intersect" => OperatorSymbol.Intersect,
        "except" => OperatorSymbol.Except,
        "otherwise" => OperatorSymbol.Otherwise,
        "to" => OperatorSymbol.To,
        "follows" => OperatorSymbol.Follows,
        "follows-or-is" => OperatorSymbol.FollowsOrIs,
        "precedes" => OperatorSymbol.Precedes,
        "precedes-or-is" => OperatorSymbol.PrecedesOrIs,
        "is-not" => OperatorSymbol.IsNot,
        _ => OperatorSymbol.NotAnOperator,
    };
}

/// <summary>
/// A string literal, with doubled quotes already undoubled; expanding entities such as
/// <c>&amp;lt;</c> is left to the parser. (Java <c>Token.StringLiteral</c>.)
/// </summary>
internal class StringLiteralToken : Token
{
    /// <summary>A string literal token.</summary>
    /// <param name="value">The content of the literal.</param>
    public StringLiteralToken(string value)
        : base(value)
    {
    }

    /// <summary>The content of the literal.</summary>
    public string Value => base.ToString();

    /// <summary>The literal in double quotes.</summary>
    public override string ToString() => "\"" + base.ToString() + "\"";
}

/// <summary>A numeric literal. (Java <c>Token.NumericLiteral</c>.)</summary>
internal class NumericLiteralToken : Token
{
    /// <summary>A numeric literal token.</summary>
    /// <param name="lexicalForm">The literal as written (without underscores or a radix prefix).</param>
    /// <param name="value">Its value.</param>
    /// <param name="radix">10, or 16 or 2 for XPath 4.0's hexadecimal and binary literals.</param>
    public NumericLiteralToken(string lexicalForm, NumericValue value, int radix)
        : base(lexicalForm)
    {
        Value = value;
        Radix = radix;
    }

    /// <summary>The value of the literal.</summary>
    public NumericValue Value { get; }

    /// <summary>10, or 16 or 2 for hexadecimal and binary literals.</summary>
    public int Radix { get; }
}

/// <summary>A pragma, <c>(# ... #)</c>, with its delimiters. (Java <c>Token.Pragma</c>.)</summary>
internal class PragmaToken : Token
{
    /// <summary>A pragma token.</summary>
    /// <param name="value">The whole pragma, with its delimiters.</param>
    public PragmaToken(string value)
        : base(value)
    {
    }
}

/// <summary>A partial wildcard: <c>prefix:*</c>, <c>Q{uri}*</c> or <c>*:local</c>. (Java <c>Token.Wildcard</c>.)</summary>
internal class WildcardToken : Token
{
    /// <summary>A wildcard token.</summary>
    /// <param name="prefix">The prefix (or <c>Q{uri}</c>), or <c>*</c>.</param>
    /// <param name="suffix">The local name, or <c>*</c>.</param>
    public WildcardToken(string prefix, string suffix)
        : base(prefix == "*" ? "*:" + suffix : prefix + ":*")
    {
        Prefix = prefix;
        Suffix = suffix;
    }

    /// <summary>The prefix (or <c>Q{uri}</c>), or <c>*</c>.</summary>
    public string Prefix { get; }

    /// <summary>The local name, or <c>*</c>.</summary>
    public string Suffix { get; }
}

/// <summary>An XQuery direct comment constructor, <c>&lt;!-- ... --&gt;</c>. (Java <c>Token.DirectCommentConstructor</c>.)</summary>
internal class DirectCommentConstructorToken : Token
{
    /// <summary>A direct comment constructor token.</summary>
    /// <param name="content">The text of the comment.</param>
    public DirectCommentConstructorToken(string content)
        : base(content)
    {
    }

    /// <summary>The text of the comment.</summary>
    public string Content => base.ToString();

    /// <summary>The comment with its delimiters.</summary>
    public override string ToString() => "<!--" + base.ToString() + "-->";
}

/// <summary>
/// An XQuery direct processing instruction constructor, <c>&lt;? ... ?&gt;</c>.
/// (Java <c>Token.DirectProcessingInstructionConstructor</c>.)
/// </summary>
internal class DirectProcessingInstructionConstructorToken : Token
{
    /// <summary>A direct processing instruction constructor token.</summary>
    /// <param name="content">The target and data of the processing instruction.</param>
    public DirectProcessingInstructionConstructorToken(string content)
        : base(content)
    {
    }

    /// <summary>The target and data of the processing instruction.</summary>
    public string Content => base.ToString();

    /// <summary>The processing instruction with its delimiters.</summary>
    public override string ToString() => "<?" + Content + "?>";
}

/// <summary>
/// A token with embedded expressions in character content, such as a direct element
/// constructor or a string template. The tokenizer doesn't read it to the end: the parser reads
/// its characters (<see cref="Tokenizer.NextChar"/>), parses each embedded expression
/// (<see cref="Tokenizer.StartEmbeddedExpression"/>), and calls <see cref="Close"/> when it's done
/// so that tokenizing carries on. (Java <c>Token.ComplexToken</c>.)
/// </summary>
internal abstract class ComplexToken : Token
{
    /// <summary>A complex token starting at an offset in the input.</summary>
    /// <param name="tokenizer">The tokenizer that found it.</param>
    /// <param name="input">The whole input.</param>
    /// <param name="startOffset">Where the token starts.</param>
    protected ComplexToken(Tokenizer tokenizer, string input, int startOffset)
        : base(Prefix(input, startOffset))
    {
        Tokenizer = tokenizer;
    }

    /// <summary>The tokenizer that found the token.</summary>
    protected Tokenizer Tokenizer { get; }

    /// <summary>
    /// Where the token starts in the input. As in the Java, only string templates set it; it's
    /// 0 for the other complex tokens.
    /// </summary>
    public int StartOffset { get; protected set; }

    /// <summary>The kind of complex token, for diagnostics.</summary>
    protected string? TokenType { get; set; }

    /// <summary>Ends the token, so that the tokenizer carries on after it.</summary>
    public void Close()
    {
        Tokenizer.CurrentToken = this;
        Tokenizer.LookAhead();
        Tokenizer.Next();
    }

    private static string Prefix(string input, int startOffset)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        return input.Substring(startOffset, Math.Min(input.Length, startOffset + 30) - startOffset);
    }
}

/// <summary>An XQuery direct element constructor. (Java <c>Token.DirectElementConstructor</c>.)</summary>
internal class DirectElementConstructorToken : ComplexToken
{
    /// <summary>A direct element constructor token.</summary>
    /// <param name="tokenizer">The tokenizer that found it.</param>
    /// <param name="input">The whole input.</param>
    /// <param name="startOffset">Where the token starts (at the <c>&lt;</c>).</param>
    public DirectElementConstructorToken(Tokenizer tokenizer, string input, int startOffset)
        : base(tokenizer, input, startOffset)
    {
        TokenType = "DirectElementConstructor";
    }
}

/// <summary>An XPath 4.0 string template, <c>`...{expr}...`</c>. (Java <c>Token.StringTemplate</c>.)</summary>
internal class StringTemplateToken : ComplexToken
{
    /// <summary>A string template token.</summary>
    /// <param name="tokenizer">The tokenizer that found it.</param>
    /// <param name="input">The whole input.</param>
    /// <param name="startOffset">Where the token's content starts (after the backtick).</param>
    public StringTemplateToken(Tokenizer tokenizer, string input, int startOffset)
        : base(tokenizer, input, startOffset)
    {
        TokenType = "StringTemplate";
        StartOffset = startOffset;
    }
}

/// <summary>An XQuery string constructor, <c>``[...`{expr}`...]``</c>. (Java <c>Token.StringConstructor</c>.)</summary>
internal class StringConstructorToken : ComplexToken
{
    /// <summary>A string constructor token.</summary>
    /// <param name="tokenizer">The tokenizer that found it.</param>
    /// <param name="input">The whole input.</param>
    /// <param name="startOffset">Where the token starts.</param>
    public StringConstructorToken(Tokenizer tokenizer, string input, int startOffset)
        : base(tokenizer, input, startOffset)
    {
        TokenType = "StringConstructor";
    }
}
