// Ported from net/sf/saxon/regex/RECompiler.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;
using Sagain.Regex.CharClass;
using Sagain.Str;
using Sagain.Value;
using Sagain.Z;

namespace Sagain.Regex;

/// <summary>
/// Compiles a regular expression (XSD 1.0 or 1.1, or XPath 2.0 to 4.0 syntax) into an
/// <see cref="REProgram"/>: a tree of <see cref="Operation"/>s. Originally from Apache Jakarta
/// Regexp, much changed by Saxonica.
/// </summary>
internal sealed class RECompiler
{
    private UnicodeString _pattern = EmptyUnicodeString.Instance;
    private int _len;
    private int _idx;
    private int _capturingOpenParenCount;
    private int _lookaheadDepth;

    private const int NodeNormal = 0;
    private const int NodeToplevel = 2;

    private int _bracketMin;
    private int _bracketMax;

    private bool _isXPath = true;
    private bool _isXPath30 = true;
    private bool _isXPath40;
    private bool _isXsd11;
    private readonly IntHashSet _captures = new();
    private bool _hasBackReferences;

    private REFlags _reFlags = null!;
    private List<string>? _warnings;

    private const bool Tracing = false;

    /// <summary>Sets the flags (and so the language's rules) to compile with.</summary>
    public void SetFlags(REFlags flags)
    {
        _reFlags = flags ?? throw new ArgumentNullException(nameof(flags));
        _isXPath = flags.IsAllowsXPath20Extensions;
        _isXPath30 = flags.IsAllowsXPath30Extensions;
        _isXPath40 = flags.IsAllowsXPath40Extensions;
        _isXsd11 = flags.IsAllowsXsd11Syntax;
    }

    private void Warning(string s)
    {
        _warnings ??= new List<string>(4);
        _warnings.Add(s);
    }

    /// <summary>The warnings from the compilation.</summary>
    public IList<string> GetWarnings() => _warnings ?? (IList<string>)[];

    private static void InternalError() => throw new InvalidOperationException("Internal error!");

    private void SyntaxError(string s) => throw new RESyntaxException(s, _idx);

    private static Operation Trace(Operation @base) =>
#pragma warning disable CS0162 // Unreachable code: the Java's TRACING switch is off
        Tracing && @base is not OpTrace ? new OpTrace(@base) : @base;
#pragma warning restore CS0162

    /// <summary>Reads a <c>{m,n}</c> quantifier into the bracket fields.</summary>
    private void Bracket()
    {
        // Current character must be a '{'
        if (_idx >= _len || _pattern.CodePointAt(_idx++) != '{')
        {
            InternalError();
        }
        // Next char must be a digit
        if (_idx >= _len || !IsAsciiDigit(_pattern.CodePointAt(_idx)))
        {
            SyntaxError("Expected digit");
        }
        // Get min ('m' of {m,n}) number
        var number = new StringBuilder(16);
        while (_idx < _len && IsAsciiDigit(_pattern.CodePointAt(_idx)))
        {
            number.Append((char)_pattern.CodePointAt(_idx++));
        }
        if (!int.TryParse(number.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out _bracketMin))
        {
            SyntaxError("Expected valid number");
        }
        // If out of input, fail
        if (_idx >= _len)
        {
            SyntaxError("Expected comma or right bracket");
        }
        // If end of expr, optional limit is 0
        if (_pattern.CodePointAt(_idx) == '}')
        {
            _idx++;
            _bracketMax = _bracketMin;
            return;
        }
        // Must have at least {m,} and maybe {m,n}.
        if (_idx >= _len || _pattern.CodePointAt(_idx++) != ',')
        {
            SyntaxError("Expected comma");
        }
        // If out of input, fail
        if (_idx >= _len)
        {
            SyntaxError("Expected comma or right bracket");
        }
        // If {m,} max is unlimited
        if (_pattern.CodePointAt(_idx) == '}')
        {
            _idx++;
            _bracketMax = int.MaxValue;
            return;
        }
        // Next char must be a digit
        if (_idx >= _len || !IsAsciiDigit(_pattern.CodePointAt(_idx)))
        {
            SyntaxError("Expected digit");
        }
        // Get max number
        number.Length = 0;
        while (_idx < _len && IsAsciiDigit(_pattern.CodePointAt(_idx)))
        {
            number.Append((char)_pattern.CodePointAt(_idx++));
        }
        if (!int.TryParse(number.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out _bracketMax))
        {
            SyntaxError("Expected valid number");
        }
        // Optional repetitions must be >= 0
        if (_bracketMax < _bracketMin)
        {
            SyntaxError("Bad range");
        }
        // Must have close brace
        if (_idx >= _len || _pattern.CodePointAt(_idx++) != '}')
        {
            SyntaxError("Missing close brace");
        }
    }

    private static bool IsAsciiDigit(int ch) => ch >= '0' && ch <= '9';

    /// <summary>
    /// Reads an escape sequence (advancing past it), giving the characters it stands for. A
    /// back-reference or boundary assertion comes back as a <see cref="BackReference"/> or
    /// <see cref="BoundaryAssertion"/>.
    /// </summary>
    private ICharacterClass Escape(bool inSquareBrackets)
    {
        // "Shouldn't" happen
        if (_pattern.CodePointAt(_idx) != '\\')
        {
            InternalError();
        }
        // Escape shouldn't occur as last character in string!
        if (_idx + 1 == _len)
        {
            SyntaxError("Escape terminates string");
        }
        // Switch on character after backslash
        _idx += 2;
        var escapeChar = _pattern.CodePointAt(_idx - 1);
        switch (escapeChar)
        {
            case 'n':
                return new SingletonCharacterClass('\n');
            case 'r':
                return new SingletonCharacterClass('\r');
            case 't':
                return new SingletonCharacterClass('\t');
            case '\\':
            case '|':
            case '.':
            case '-':
            case '^':
            case '?':
            case '*':
            case '+':
            case '{':
            case '}':
            case '(':
            case ')':
            case '[':
            case ']':
                return new SingletonCharacterClass(escapeChar);
            case '$':
                if (_isXPath)
                {
                    return new SingletonCharacterClass(escapeChar);
                }
                SyntaxError("In XSD, '$' must not be escaped");
                break;
            case '#':
                if (_isXPath40)
                {
                    return new SingletonCharacterClass(escapeChar);
                }
                SyntaxError("'#' must not be escaped unless XPath 4.0 is enabled");
                break;
            case 's':
                return Categories.EscapeS;
            case 'S':
                return Categories.EscapeUpperS;
            case 'i':
                return Categories.EscapeI;
            case 'I':
                return Categories.EscapeUpperI;
            case 'c':
                return Categories.EscapeC;
            case 'C':
                return Categories.EscapeUpperC;
            case 'd':
                return Categories.EscapeD;
            case 'D':
                return Categories.EscapeUpperD;
            case 'w':
                return Categories.EscapeW;
            case 'W':
                return Categories.EscapeUpperW;
            case 'b':
            case 'B':
                if (inSquareBrackets)
                {
                    SyntaxError("\\b and \\B are not allowed within square brackets");
                }
                if (!_isXPath40)
                {
                    SyntaxError("\\b and \\B require XPath 4.0 extensions to be enabled");
                }
                return new BoundaryAssertion(escapeChar);
            case 'p':
            case 'P':
                {
                    if (_idx == _len)
                    {
                        SyntaxError("Expected '{' after \\" + Cp(escapeChar));
                    }
                    if (_pattern.CodePointAt(_idx) != '{')
                    {
                        SyntaxError("Expected '{' after \\" + Cp(escapeChar));
                    }
                    var from = _idx++;
                    var close = (int)_pattern.IndexOf('}', from);
                    if (close == -1)
                    {
                        SyntaxError("No closing '}' after \\" + Cp(escapeChar));
                    }
                    var block = _pattern.Substring(_idx, close).ToString();
                    if (block.Length == 1 || block.Length == 2)
                    {
                        var primary = Categories.GetCategory(block);
                        if (primary is null)
                        {
                            SyntaxError("Unknown character category " + block);
                        }
                        _idx = close + 1;
                        return escapeChar == 'p' ? primary! : MakeComplement(primary!);
                    }
                    if (block.StartsWith("Is", StringComparison.Ordinal))
                    {
                        var blockName = block.Substring(2);
                        var uniBlock = UnicodeBlocks.GetBlock(blockName);
                        if (uniBlock is null)
                        {
                            // XSD 1.1 says this is not an error, but by default we reject it
                            if (_reFlags.IsAllowUnknownBlockNames)
                            {
                                Warning("Unknown Unicode block: " + blockName);
                                _idx = close + 1;
                                return EmptyCharacterClass.Complement;
                            }
                            SyntaxError("Unknown Unicode block: " + blockName);
                        }
                        _idx = close + 1;
                        var primary = new IntSetCharacterClass(uniBlock!);
                        return escapeChar == 'p' ? primary : MakeComplement(primary);
                    }
                    SyntaxError("Unknown character category: " + block);
                    break;
                }
            case '0':
                SyntaxError("Octal escapes not allowed");
                break;
            case '1':
            case '2':
            case '3':
            case '4':
            case '5':
            case '6':
            case '7':
            case '8':
            case '9':
                if (inSquareBrackets)
                {
                    SyntaxError("Backreference not allowed within character class");
                }
                else if (_isXPath)
                {
                    var backRef = escapeChar - '0';
                    while (_idx < _len)
                    {
                        var c1 = (int)StringConstants.ZeroToNine.IndexOf(_pattern.CodePointAt(_idx));
                        if (c1 < 0)
                        {
                            break;
                        }
                        var backRef2 = (backRef * 10) + c1;
                        if (backRef2 > _capturingOpenParenCount - 1)
                        {
                            break;
                        }
                        backRef = backRef2;
                        _idx++;
                    }
                    if (!_captures.Contains(backRef))
                    {
                        var explanation = backRef > _capturingOpenParenCount - 1 ? "(no such group)" : "(group not yet closed)";
                        SyntaxError("invalid backreference \\" + backRef + " " + explanation);
                    }
                    _hasBackReferences = true;
                    return new BackReference(backRef);
                }
                else
                {
                    SyntaxError("digit not allowed after \\");
                }
                break;
            default:
                // Other characters not allowed in XSD regexes
                SyntaxError("Escape character '" + (char)escapeChar + "' not allowed");
                break;
        }
        return null!;
    }

    // The Java concatenates the code point of \p or \P as an int (112 or 80), not as a character.
    private static string Cp(int codePoint) => codePoint.ToString(CultureInfo.InvariantCulture);

    /// <summary>A back-reference, treated as a character class for convenience (a fiction).</summary>
    private sealed class BackReference(int number) : SingletonCharacterClass(number);

    /// <summary>A boundary assertion (<c>\b</c> or <c>\B</c>), treated as a character class for convenience (a fiction).</summary>
    private sealed class BoundaryAssertion(int codepoint) : SingletonCharacterClass(codepoint);

    /// <summary>Reads a character class in square brackets.</summary>
    private ICharacterClass ParseCharacterClass()
    {
        // Check for bad calling or empty class
        if (_pattern.CodePointAt(_idx) != '[')
        {
            InternalError();
        }
        // Check for unterminated or empty class
        var index = ++_idx;
        if (_idx + 1 >= _len || _pattern.CodePointAt(index) == ']')
        {
            SyntaxError("Missing ']'");
        }
        int simpleChar;
        var positive = true;
        var definingRange = false;
        var rangeStart = -1;
        int rangeEnd;
        var range = new IntRangeSet();
        ICharacterClass? addend = null;
        ICharacterClass? subtrahend = null;
        if (ThereFollows('^'))
        {
            if (ThereFollows('^', '-', '['))
            {
                SyntaxError("Nothing before subtraction operator");
            }
            else if (ThereFollows('^', ']'))
            {
                SyntaxError("Empty negative character group");
            }
            else
            {
                positive = false;
                _idx++;
            }
        }
        else if (ThereFollows('-', '['))
        {
            SyntaxError("Nothing before subtraction operator");
        }
        while (_idx < _len && _pattern.CodePointAt(_idx) != ']')
        {
            var ch = _pattern.CodePointAt(_idx);
            simpleChar = -1;
            switch (ch)
            {
                case '[':
                    SyntaxError("Unescaped '[' within square brackets");
                    break;
                case '\\':
                    {
                        // Escape always advances the stream
                        var cc = Escape(true);
                        if (cc is SingletonCharacterClass singleton)
                        {
                            simpleChar = singleton.Codepoint;
                            break;
                        }
                        if (definingRange)
                        {
                            SyntaxError("Multi-character escape cannot follow '-'");
                        }
                        else if (addend is null)
                        {
                            addend = cc;
                        }
                        else
                        {
                            addend = MakeUnion(addend, cc);
                        }
                        continue;
                    }
                case '-':
                    if (ThereFollows('-', '['))
                    {
                        _idx++;
                        subtrahend = ParseCharacterClass();
                        if (!ThereFollows(']'))
                        {
                            SyntaxError("Expected closing ']' after subtraction");
                        }
                    }
                    else if (ThereFollows('-', ']'))
                    {
                        simpleChar = '-';
                        _idx++;
                    }
                    else if (rangeStart >= 0)
                    {
                        definingRange = true;
                        _idx++;
                        continue;
                    }
                    else if (definingRange)
                    {
                        SyntaxError("Bad range");
                    }
                    else if (ThereFollows('-', '-') && !ThereFollows('-', '-', '['))
                    {
                        SyntaxError("Unescaped hyphen as start of range");
                    }
                    else if (!_isXsd11 && _pattern.CodePointAt(_idx - 1) != '[' && _pattern.CodePointAt(_idx - 1) != '^' &&
                             !ThereFollows(']') && !ThereFollows('-', '['))
                    {
                        SyntaxError("In XSD 1.0, hyphen is allowed only at the beginning or end of a positive character group");
                    }
                    else
                    {
                        simpleChar = '-';
                        _idx++;
                    }
                    break;
                default:
                    simpleChar = ch;
                    _idx++;
                    break;
            }
            // Handle simple character simpleChar
            if (definingRange)
            {
                // if we are defining a range make it now
                rangeEnd = simpleChar;
                // Actually create a range if the range is ok
                if (rangeStart > rangeEnd)
                {
                    SyntaxError("Bad character range: start > end");
                    // Technically this is not an error in XSD, merely a no-op; but it is so
                    // utterly pointless that it is almost certainly a mistake; and we have no
                    // way of indicating warnings.
                }
                range.AddRange(rangeStart, rangeEnd);
                if (_reFlags.IsCaseIndependent)
                {
                    // Special-case A-Z and a-z
                    if (rangeStart == 'a' && rangeEnd == 'z')
                    {
                        range.AddRange('A', 'Z');
                        foreach (var v in CaseVariants.RomanVariants)
                        {
                            range.Add(v);
                        }
                    }
                    else if (rangeStart == 'A' && rangeEnd == 'Z')
                    {
                        range.AddRange('a', 'z');
                        foreach (var v in CaseVariants.RomanVariants)
                        {
                            range.Add(v);
                        }
                    }
                    else
                    {
                        for (var k = rangeStart; k <= rangeEnd; k++)
                        {
                            foreach (var variant in CaseVariants.GetCaseVariants(k))
                            {
                                range.Add(variant);
                            }
                        }
                    }
                }
                // We are done defining the range
                definingRange = false;
                rangeStart = -1;
            }
            else
            {
                // If simple character and not start of range, include it (see XSD 1.1 rules)
                if (ThereFollows('-'))
                {
                    if (ThereFollows('-', '['))
                    {
                        range.Add(simpleChar);
                    }
                    else if (ThereFollows('-', ']'))
                    {
                        range.Add(simpleChar);
                    }
                    else if (ThereFollows('-', '-', '['))
                    {
                        range.Add(simpleChar);
                    }
                    else if (ThereFollows('-', '-'))
                    {
                        SyntaxError("Unescaped hyphen cannot act as end of range");
                    }
                    else
                    {
                        rangeStart = simpleChar;
                    }
                }
                else
                {
                    range.Add(simpleChar);
                    if (_reFlags.IsCaseIndependent)
                    {
                        foreach (var variant in CaseVariants.GetCaseVariants(simpleChar))
                        {
                            range.Add(variant);
                        }
                    }
                }
            }
        }
        // Shouldn't be out of input
        if (_idx == _len)
        {
            SyntaxError("Unterminated character class");
        }
        // Absorb the ']' end of class marker
        _idx++;
        ICharacterClass result = new IntSetCharacterClass(range);
        if (addend is not null)
        {
            result = MakeUnion(result, addend);
        }
        if (!positive)
        {
            result = MakeComplement(result);
        }
        if (subtrahend is not null)
        {
            result = MakeDifference(result, subtrahend);
        }
        return result;
    }

    /// <summary>Whether the pattern goes on, from the current position, with these characters.</summary>
    private bool ThereFollows(params int[] chars)
    {
        if (_idx + chars.Length > _len)
        {
            return false;
        }
        for (var i = 0; i < chars.Length; i++)
        {
            if (_pattern.CodePointAt(_idx + i) != chars[i])
            {
                return false;
            }
        }
        return true;
    }

    private bool ThereFollows(string chars)
    {
        var codes = new int[chars.Length];
        for (var i = 0; i < chars.Length; i++)
        {
            codes[i] = chars[i];
        }
        return ThereFollows(codes);
    }

    /// <summary>The union of two character classes.</summary>
    public static ICharacterClass MakeUnion(ICharacterClass p1, ICharacterClass p2)
    {
        if (p1 == EmptyCharacterClass.Instance)
        {
            return p2;
        }
        if (p2 == EmptyCharacterClass.Instance)
        {
            return p1;
        }
        var is1 = p1.GetIntSet();
        var is2 = p2.GetIntSet();
        if (is1 is null || is2 is null)
        {
            return new PredicateCharacterClass(ch => p1.Test(ch) || p2.Test(ch));
        }
        return new IntSetCharacterClass(is1.Union(is2));
    }

    /// <summary>The characters of one class that aren't in another.</summary>
    public static ICharacterClass MakeDifference(ICharacterClass p1, ICharacterClass p2)
    {
        if (p1 == EmptyCharacterClass.Instance)
        {
            return p1;
        }
        if (p2 == EmptyCharacterClass.Instance)
        {
            return p1;
        }
        var is1 = p1.GetIntSet();
        var is2 = p2.GetIntSet();
        if (is1 is null || is2 is null)
        {
            return new PredicateCharacterClass(ch => IntExceptPredicate.MakeDifference(p1, p2).Test(ch));
        }
        return new IntSetCharacterClass(is1.Except(is2));
    }

    /// <summary>The characters not in a class.</summary>
    public static ICharacterClass MakeComplement(ICharacterClass p1) =>
        p1 is InverseCharacterClass inverse ? inverse.Complement : new InverseCharacterClass(p1);

    /// <summary>
    /// Reads a literal string. If a quantifier follows, the last character is left for it,
    /// since <c>ABC*</c> means <c>AB(C*)</c>.
    /// </summary>
    private Operation ParseAtom()
    {
        var lenAtom = 0;
        var ub = new UnicodeBuilder();
        var breakAtomLoop = false;
        while (_idx < _len)
        {
            // Is there a next char?
            if (_idx + 1 < _len)
            {
                var c = _pattern.CodePointAt(_idx + 1);
                // If the next 'char' is an escape, look past the whole escape
                if (_pattern.CodePointAt(_idx) == '\\')
                {
                    var idxEscape = _idx;
                    Escape(false);
                    if (_idx < _len)
                    {
                        c = _pattern.CodePointAt(_idx);
                    }
                    _idx = idxEscape;
                }
                // Switch on next char
                switch (c)
                {
                    case '{':
                    case '?':
                    case '*':
                    case '+':
                        // If the next character is a quantifier operator and our atom is non-empty, the
                        // current character should bind to the quantifier operator rather than the atom
                        if (lenAtom != 0)
                        {
                            breakAtomLoop = true;
                        }
                        break;
                }
            }
            if (breakAtomLoop)
            {
                break;
            }
            // Switch on current char
            switch (_pattern.CodePointAt(_idx))
            {
                case ']':
                case '.':
                case '[':
                case '(':
                case ')':
                case '|':
                    breakAtomLoop = true;
                    break;
                case '{':
                case '?':
                case '*':
                case '+':
                    // We should have an atom by now
                    if (lenAtom == 0)
                    {
                        // No atom before quantifier
                        SyntaxError("No expression before quantifier");
                    }
                    breakAtomLoop = true;
                    break;
                case '}':
                    SyntaxError("Unescaped right curly brace");
                    breakAtomLoop = true;
                    break;
                case '\\':
                    {
                        // Get the escaped character (advances input automatically)
                        var idxBeforeEscape = _idx;
                        var charClass = Escape(false);
                        // Check if it's a simple escape (as opposed to, say, a backreference).
                        // As in the Java, no character class is an IntValuePredicate, so an
                        // escape always ends the atom, and becomes an OpCharClass of its own.
                        if ((object)charClass is not IntValuePredicate valuePredicate)
                        {
                            // Not a simple escape, so backup to where we were before the escape.
                            _idx = idxBeforeEscape;
                            breakAtomLoop = true;
                            break;
                        }
                        ub.Append(valuePredicate.Target);
                        lenAtom++;
                        break;
                    }
                case '^':
                case '$':
                    if (_isXPath)
                    {
                        breakAtomLoop = true;
                        break;
                    }
                    // else fall through ($ is not a metacharacter in XSD)
                    goto default;
                default:
                    {
                        // Add normal character to atom
                        var index = _idx++;
                        ub.Append(_pattern.CodePointAt(index));
                        lenAtom++;
                        break;
                    }
            }
            if (breakAtomLoop)
            {
                break;
            }
        }
        // This shouldn't happen
        if (ub.IsEmpty)
        {
            InternalError();
        }
        return Trace(new OpAtom(ub.ToUnicodeString()));
    }

    /// <summary>Reads a terminal: an assertion, <c>.</c>, a character class, a group, an escape or a literal string.</summary>
    private Operation ParseTerminal(int[] flags)
    {
        switch (_pattern.CodePointAt(_idx))
        {
            case '$':
                if (_isXPath)
                {
                    _idx++;
                    return Trace(new OpEOL());
                }
                break;
            case '^':
                if (_isXPath)
                {
                    _idx++;
                    return Trace(new OpBOL());
                }
                break;
            case '.':
                {
                    _idx++;
                    IIntPredicateProxy predicate;
                    if (_reFlags.IsSingleLine)
                    {
                        // in XPath with the 's' flag, '.' matches everything
                        predicate = IntSetPredicate.AlwaysTrue;
                    }
                    else
                    {
                        // in XSD, "." matches everything except \n and \r. See also bug 15594.
                        predicate = IntPredicateLambda.Of(value => value != '\n' && value != '\r');
                    }
                    return Trace(new OpCharClass(predicate));
                }
            case '[':
                {
                    var range = ParseCharacterClass();
                    return Trace(new OpCharClass(range));
                }
            case '(':
                return ParseExpr(flags);
            case ')':
                SyntaxError("Unexpected closing ')'");
                break;
            case '|':
                InternalError();
                break;
            case ']':
                SyntaxError("Unexpected closing ']'");
                break;
            case 0:
                SyntaxError("Unexpected end of input");
                break;
            case '?':
            case '+':
            case '{':
            case '*':
                SyntaxError("No expression before quantifier");
                break;
            case '\\':
                {
                    // Don't forget, Escape() advances the input stream!
                    var idxBeforeEscape = _idx;
                    var esc = Escape(false);
                    if (esc is BackReference backReference)
                    {
                        // this is a total kludge
                        var backreference = backReference.Codepoint;
                        if (_capturingOpenParenCount <= backreference)
                        {
                            SyntaxError("Bad backreference");
                        }
                        return Trace(new OpBackReference(backreference));
                    }
                    if (esc is BoundaryAssertion boundary)
                    {
                        return Trace(new OpBoundaryAssertion(boundary.Codepoint == 'b'));
                    }
                    // As in the Java, no character class is an IntSingletonSet, so a simple
                    // escape becomes an OpCharClass here rather than part of an atom.
                    if ((object)esc is IntSingletonSet)
                    {
                        // We had a simple escape, and we want to have it end up in
                        // an atom, so we back up and fall though to the default handling
                        _idx = idxBeforeEscape;
                    }
                    else
                    {
                        return Trace(new OpCharClass(esc));
                    }
                    break;
                }
        }
        // Everything above either fails or returns.
        // If it wasn't one of the above, it must be the start of an atom.
        return ParseAtom();
    }

    /// <summary>Reads a piece: a terminal and an optional quantifier.</summary>
    private Operation Piece(int[] flags)
    {
        int[] terminalFlags = [NodeNormal];
        var ret = ParseTerminal(terminalFlags);
        // In 4.0, quantifiers are not allowed after assertions
        var disallowQuantifier = false;
        if (_isXPath40)
        {
            disallowQuantifier = ret.IsAssertion();
        }
        flags[0] |= terminalFlags[0];
        if (_idx >= _len)
        {
            return ret;
        }
        var greedy = true;
        var quantifierType = _pattern.CodePointAt(_idx);
        switch (quantifierType)
        {
            case '?':
            case '*':
            case '+':
            case '{':
                if (quantifierType != '{')
                {
                    // Eat quantifier character
                    _idx++;
                }
                if (quantifierType == '{')
                {
                    Bracket();
                }
                if (ret.IsAssertion())
                {
                    if (disallowQuantifier)
                    {
                        // XPath 4.0 path
                        throw new RESyntaxException("No quantifier allowed after an assertion", _idx);
                    }
                    // Pretty meaningless, but legal. If the quantifier allows zero occurrences, ignore the instruction.
                    // Otherwise, ignore the quantifier
                    if (quantifierType == '?' || quantifierType == '*' ||
                        (quantifierType == '{' && _bracketMin == 0))
                    {
                        return new OpNothing();
                    }
                    quantifierType = 0;
                }
                if (ret.MatchesEmptyString() == Operation.MatchesZlsAnywhere)
                {
                    if (quantifierType == '?')
                    {
                        // can ignore the quantifier
                        quantifierType = 0;
                    }
                    else if (quantifierType == '+')
                    {
                        // '*' and '+' are equivalent
                        quantifierType = '*';
                    }
                    else if (quantifierType == '{')
                    {
                        // bounds are meaningless
                        quantifierType = '*';
                    }
                }
                break;
        }
        // If the next character is a '?', make the quantifier non-greedy (reluctant)
        if (_idx < _len && _pattern.CodePointAt(_idx) == '?')
        {
            if (!_isXPath)
            {
                SyntaxError("Reluctant quantifiers are not allowed in XSD");
            }
            _idx++;
            greedy = false;
        }
        var min = 1;
        var max = 1;
        switch (quantifierType)
        {
            case '{':
                min = _bracketMin;
                max = _bracketMax;
                break;
            case '?':
                min = 0;
                max = 1;
                break;
            case '+':
                min = 1;
                max = int.MaxValue;
                break;
            case '*':
                min = 0;
                max = int.MaxValue;
                break;
        }
        Operation result;
        if (max == 0)
        {
            result = new OpNothing();
        }
        else if (min == 1 && max == 1)
        {
            return ret;
        }
        else if (greedy)
        {
            // Actually do the quantifier now
            result = ret.GetMatchLength() == -1
                ? Trace(new OpRepeat(ret, min, max, true))
                : new OpGreedyFixed(ret, min, max, ret.GetMatchLength());
        }
        else
        {
            result = ret.GetMatchLength() == -1
                ? new OpRepeat(ret, min, max, false)
                : new OpReluctantFixed(ret, min, max, ret.GetMatchLength());
        }
        return Trace(result);
    }

    /// <summary>Reads one branch of a choice: a sequence of pieces.</summary>
    private Operation ParseBranch()
    {
        Operation? current = null;
        var quantifierFlags = new int[1];
        while (_idx < _len && _pattern.CodePointAt(_idx) != '|' && _pattern.CodePointAt(_idx) != ')')
        {
            quantifierFlags[0] = NodeNormal;
            var op = Piece(quantifierFlags);
            current = current is null ? op : MakeSequence(current, op);
        }
        // If we don't run loop, make a nothing node
        return current ?? new OpNothing();
    }

    /// <summary>Reads an expression, in parentheses unless it's the top level.</summary>
    private Operation ParseExpr(int[] compilerFlags)
    {
        Trans.StackGuard.Check(Trans.StackGuard.RegexTooDeep, "SXRE0001", null, null);
        var paren = -1;
        var group = 0;
        var branches = new List<Operation>();
        var closeParens = _capturingOpenParenCount;
        var capturing = true;
        var lookbehind = false;
        var marker = 0;
        if ((compilerFlags[0] & NodeToplevel) == 0 && _pattern.CodePointAt(_idx) == '(')
        {
            // if it's a cluster ( rather than a proper subexpression ie with backrefs )
            if (_idx + 2 < _len && _pattern.CodePointAt(_idx + 1) == '?')
            {
                marker = _pattern.CodePointAt(_idx + 2);
                if (marker == ':')
                {
                    if (!_isXPath30)
                    {
                        SyntaxError("Non-capturing groups allowed only in XPath3.0");
                    }
                }
                else if (marker == '=' || marker == '!')
                {
                    if (!_isXPath40)
                    {
                        SyntaxError("Lookahead assertions allowed only in XPath4.0");
                    }
                    _lookaheadDepth++;
                }
                else if (marker == '<')
                {
                    if (!_isXPath40)
                    {
                        SyntaxError("Lookbehind assertions allowed only in XPath4.0");
                    }
                    lookbehind = true;
                    if (_idx + 3 < _len)
                    {
                        marker = _pattern.CodePointAt(_idx + 3);
                        if (!(marker == '=' || marker == '!'))
                        {
                            SyntaxError("Expected '=' or '!' after '(?<'");
                        }
                        _idx++;
                    }
                    else
                    {
                        SyntaxError("Expected '=' or '!' after '(?<'");
                    }
                }
                else
                {
                    SyntaxError("Invalid character after '(?'");
                }
                paren = 2;
                _idx += 3;
                capturing = false;
            }
            else if (_idx + 2 < _len && _pattern.CodePointAt(_idx + 1) == '*')
            {
                capturing = false;
                if (ThereFollows("(*positive_lookahead:"))
                {
                    _idx += "(*positive_lookahead:".Length;
                    paren = 2;
                    marker = '=';
                    _lookaheadDepth++;
                }
                else if (ThereFollows("(*negative_lookahead:"))
                {
                    _idx += "(*negative_lookahead:".Length;
                    paren = 2;
                    marker = '!';
                    _lookaheadDepth++;
                }
                else if (ThereFollows("(*positive_lookbehind:"))
                {
                    _idx += "(*positive_lookbehind:".Length;
                    paren = 2;
                    marker = '=';
                    lookbehind = true;
                }
                else if (ThereFollows("(*negative_lookbehind:"))
                {
                    _idx += "(*negative_lookbehind:".Length;
                    paren = 2;
                    marker = '!';
                    lookbehind = true;
                }
                else
                {
                    SyntaxError("Unexpected characters after '(*'");
                }
            }
            else
            {
                paren = 1;
                _idx++;
                group = _capturingOpenParenCount++;
            }
        }
        compilerFlags[0] &= ~NodeToplevel;
        // Process contents of first branch node
        branches.Add(ParseBranch());
        // Loop through branches
        while (_idx < _len && _pattern.CodePointAt(_idx) == '|')
        {
            _idx++;
            branches.Add(ParseBranch());
        }
        var op = branches.Count == 1 ? branches[0] : new OpChoice(branches);
        // Create an ending node (either a close paren or an OP_END)
        if (paren > 0)
        {
            if (_idx < _len && _pattern.CodePointAt(_idx) == ')')
            {
                _idx++;
            }
            else
            {
                SyntaxError("Missing close parenthesis");
            }
            if (capturing)
            {
                op = new OpCapture(op, group, _lookaheadDepth > 0);
                _captures.Add(closeParens);
            }
            else if (marker == '=' || marker == '!')
            {
                if (lookbehind)
                {
                    op = new OpLookbehind(op, marker == '=');
                }
                else
                {
                    op = new OpLookahead(op, marker == '=');
                    _lookaheadDepth--;
                }
            }
        }
        else
        {
            op = MakeSequence(op, new OpEndProgram());
        }
        return op;
    }

    private static Operation MakeSequence(Operation o1, Operation o2)
    {
        if (o1 is OpSequence s1)
        {
            if (o2 is OpSequence s2)
            {
                s1.Operations.AddRange(s2.Operations);
                return o1;
            }
            s1.Operations.Add(o2);
            return o1;
        }
        if (o2 is OpSequence s3)
        {
            s3.Operations.Insert(0, o1);
            return o2;
        }
        return Trace(new OpSequence(new List<Operation>(4) { o1, o2 }));
    }

    /// <summary>Compiles a regular expression.</summary>
    /// <exception cref="RESyntaxException">The regular expression is invalid.</exception>
    public REProgram Compile(UnicodeString pattern)
    {
        _pattern = pattern ?? throw new ArgumentNullException(nameof(pattern));
        _len = _pattern.Length32;
        _idx = 0;
        _capturingOpenParenCount = 1;
        if (_reFlags.IsLiteral)
        {
            // 'q' flag is set: the pattern is a literal string
            var ret = new OpAtom(_pattern);
            var endNode = new OpEndProgram();
            var seq = MakeSequence(ret, endNode);
            return new REProgram(seq, _capturingOpenParenCount, _reFlags);
        }
        if (_reFlags.IsAllowComments)
        {
            // 'c' flag is set (XPath 4.0). Preprocess the expression to strip comments
            var sb = new UnicodeBuilder();
            var nesting = 0;
            var escaped = false;
            using (var iter = pattern.CodePoints().GetEnumerator())
            {
                while (iter.MoveNext())
                {
                    var ch = iter.Current;
                    if (ch == '\\' && !escaped)
                    {
                        escaped = true;
                        sb.Append(ch);
                    }
                    else if (ch == '[' && !escaped)
                    {
                        nesting++;
                        sb.Append(ch);
                    }
                    else if (ch == ']' && !escaped)
                    {
                        nesting--;
                        sb.Append(ch);
                    }
                    else if (ch == '#' && nesting == 0 && !escaped)
                    {
                        while (iter.MoveNext())
                        {
                            if (iter.Current == '#')
                            {
                                break;
                            }
                        }
                    }
                    else
                    {
                        escaped = false;
                        sb.Append(ch);
                    }
                }
            }
            _pattern = pattern = sb.ToUnicodeString();
            _len = _pattern.Length32;
        }
        if (_reFlags.IsAllowWhitespace)
        {
            // 'x' flag is set. Preprocess the expression to strip whitespace, other than between
            // square brackets
            var sb = new UnicodeBuilder();
            var nesting = 0;
            var escaped = false;
            foreach (var ch in pattern.CodePoints())
            {
                if (ch == '\\' && !escaped)
                {
                    escaped = true;
                    sb.Append(ch);
                }
                else if (ch == '[' && !escaped)
                {
                    nesting++;
                    sb.Append(ch);
                }
                else if (ch == ']' && !escaped)
                {
                    nesting--;
                    sb.Append(ch);
                }
                else if (nesting == 0 && Whitespace.IsWhite(ch))
                {
                    // no action
                }
                else
                {
                    escaped = false;
                    sb.Append(ch);
                }
            }
            _pattern = pattern = sb.ToUnicodeString();
            _len = _pattern.Length32;
        }
        int[] compilerFlags = [NodeToplevel];
        var exp = ParseExpr(compilerFlags);
        // Should be at end of input
        if (_idx != _len)
        {
            if (pattern.CodePointAt(_idx) == ')')
            {
                SyntaxError("Unmatched close paren");
            }
            SyntaxError("Unexpected input remains");
        }
        var program = new REProgram(exp, _capturingOpenParenCount, _reFlags);
        if (_hasBackReferences)
        {
            program.OptimizationFlags |= REProgram.OptHasBackrefs;
        }
        return program;
    }

    /// <summary>
    /// Whether two operations certainly can't both match at a position (if one matches, the
    /// other can't), for optimization: true must be dependable, false may be wrong.
    /// </summary>
    public static bool NoAmbiguity(Operation op0, Operation op1, bool caseBlind, bool reluctant)
    {
        if (op1 is OpEndProgram)
        {
            return !reluctant;
        }
        if (op1 is OpBOL || op1 is OpEOL)
        {
            return true;
        }
        if (op1 is OpRepeat repeat && repeat.Min == 0)
        {
            return false; //Bug 3429
        }
        var c0 = op0.GetInitialCharacterClass(caseBlind);
        var c1 = op1.GetInitialCharacterClass(caseBlind);
        return c0.IsDisjoint(c1);
    }
}
