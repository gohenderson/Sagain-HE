// Ported from net/sf/saxon/pattern/PatternParser.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Functions.Hof;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Pattern;

/// <summary>
/// The parser for XSLT patterns. A pattern is mostly parsed as an XPath expression, which is
/// then converted to a pattern (<see cref="Expression.ToPattern"/>); this class overrides the
/// parts of the XPath parser where pattern syntax is narrower.
/// </summary>
/// <remarks>XPath 4.0's keyword arguments aren't ported in the XPath parser either.</remarks>
internal class PatternParser : XPathParser
{
    private int _inPredicate;
    private int _argumentsParsed;

    /// <summary>Creates a pattern parser.</summary>
    /// <param name="env">The static context.</param>
    public PatternParser(IStaticContext env)
        : base(env)
    {
    }

    /// <summary>Parses a pattern.</summary>
    /// <param name="pattern">The pattern's text.</param>
    /// <param name="env">The static context.</param>
    /// <returns>The pattern.</returns>
    /// <exception cref="XPathException">A syntax error, or another static error.</exception>
    public MatchPattern ParsePattern(string pattern, IStaticContext env)
    {
        SetStaticContext(env);
        SetLanguage(ParsedLanguage.XsltPattern, env.XPathVersion);
        EnsureQNameParser();
        var version = env.XPathVersion;
        // The Java also allows Saxon's extensions when the ALLOW_SYNTAX_EXTENSIONS feature is set, which isn't ported.
        var t = new Tokenizer { LanguageLevel = version, AllowSaxonExtensions = version >= 40 };
        SetTokenizer(t);
        try
        {
            t.Tokenize(pattern, 0, -1);
        }
        catch (XPathException err)
        {
            Grumble(err.Message);
        }
        MatchPattern result;
        if (t.CurrentToken == Token.Dot)
        {
            result = ParsePredicatePattern();
        }
        else if (t.CurrentToken == Token.Tilde)
        {
            result = ParseTypePattern();
        }
        else
        {
            result = ParsePathExprP();
        }
        Expect(Token.Eof);
        result.SetRetainedStaticContextThoroughly(env.MakeRetainedStaticContext());
        return result;
    }

    /// <summary>Parses a union of patterns.</summary>
    /// <param name="topLevel">Whether this is the whole pattern.</param>
    /// <param name="env">The static context.</param>
    public MatchPattern ParseUnionPattern(bool topLevel, IStaticContext env)
    {
        var operand = ParseIntersectExceptPattern(topLevel, env);
        while (Tokenizer.CurrentToken == Token.VBar || IsKeyword("union"))
        {
            NextToken();
            var next = ParseIntersectExceptPattern(topLevel, env);
            var up = new UnionPattern(operand, next);
            operand = up;
            // In 3.0 the priority comes from the component patterns; in 4.0 it's the larger of theirs.
            operand.SetPriority(env.XPathVersion >= 40
                ? Math.Max(up.Lhs.DefaultPriority, up.Rhs.DefaultPriority)
                : double.NaN);
        }
        return operand;
    }

    /// <summary>Parses patterns joined by <c>intersect</c> and <c>except</c>.</summary>
    /// <param name="topLevel">Whether this is the whole pattern.</param>
    /// <param name="env">The static context.</param>
    public MatchPattern ParseIntersectExceptPattern(bool topLevel, IStaticContext env)
    {
        var operand = ParsePathExprP();
        while (IsKeyword("intersect") || IsKeyword("except"))
        {
            var first = operand;
            var keyword = Tokenizer.CurrentName();
            NextToken();
            var next = ParsePathExprP();
            operand = keyword == "intersect" ? new IntersectPattern(operand, next) : new ExceptPattern(operand, next);
            operand.SetPriority(first.DefaultPriority);
        }
        return operand;
    }

    /// <inheritdoc/>
    protected override void NotAllowedInPattern()
    {
        if (_inPredicate == 0)
        {
            Grumble("Pattern uses syntax that is allowed in expressions, but not in patterns");
        }
    }

    /// <summary>Parses a predicate pattern, <c>.</c> followed by predicates.</summary>
    public MatchPattern ParsePredicatePattern()
    {
        ReadToken(Token.Dot);
        if (Tokenizer.CurrentToken != Token.LSqB)
        {
            return new UniversalPattern();
        }
        var th = StaticContext.Configuration.TypeHierarchy;
        Expression? combinedCondition = null;
        while (Tokenizer.CurrentToken == Token.LSqB)
        {
            NextToken();
            var predicate = ParsePredicate();
            ReadToken(Token.RSqB);
            // Need to consider the possibility of a numeric predicate
            var filterType = predicate.ItemType;
            var rel = th.Relationship(filterType, NumericType.Instance);
            if (rel != Affinity.Disjoint)
            {
                if (rel is Affinity.SameType or Affinity.SubsumedBy)
                {
                    // the predicate IS numeric: rewrite as N eq 1, since other values don't match
                    predicate = new ValueComparison(predicate, OperatorSymbol.FEQ, Literal.MakeLiteral(Int64Value.PlusOne));
                }
                else
                {
                    // the predicate MIGHT BE numeric: rewrite as
                    // let $P := predicate return if ($P instance of xs:numeric) then ($P eq 1) else $P
                    var let = new LetExpression();
                    var varName = new StructuredQName("vv", NamespaceUri.SaxonGeneratedVariable, "v" + predicate.GetHashCode());
                    let.VariableQName = varName;
                    var condition = new InstanceOfExpression(new LocalVariableReference(let), SequenceType.SingleNumeric);
                    var reference = new LocalVariableReference(let);
                    reference.SetStaticType(SequenceType.AnySequence, null, 0);
                    var comparison = new ValueComparison(reference, OperatorSymbol.FEQ, Literal.MakeLiteral(Int64Value.PlusOne));
                    var choice = new Choose(
                        [condition, Literal.MakeLiteral(BooleanValue.True)],
                        [comparison, new LocalVariableReference(let)]);
                    let.Sequence = predicate;
                    let.Action = choice;
                    let.RequiredType = SequenceType.AnySequence;
                    let.SetRetainedStaticContext(StaticContext.MakeRetainedStaticContext());
                    predicate = let;
                }
            }
            combinedCondition = combinedCondition is null ? predicate : new AndExpression(combinedCondition, predicate);
        }
        return new BooleanExpressionPattern(combinedCondition!);
    }

    private MatchPattern ParseTypePattern()
    {
        ReadToken(Token.Tilde);
        var type = ParseItemType();
        MatchPattern result = new ItemTypePattern(type);
        while (Tokenizer.CurrentToken == Token.LSqB)
        {
            NextToken();
            var predicate = ParsePredicate();
            ReadToken(Token.RSqB);
            result = new BasePatternWithPredicate(result, predicate);
        }
        return result;
    }

    private MatchPattern ParsePathExprP()
    {
        // The grammar is a subset of XPath's, so the pattern is parsed as an expression and then
        // converted to a pattern. Where the syntax differs, this class overrides the parser's
        // methods, or the parser looks at the language being parsed.
        var env = StaticContext;
        var exp = ParseExpression();
        ExpressionTool.SetDeepRetainedStaticContext(exp, env.MakeRetainedStaticContext());
        // If we have a union pattern, check that neither operand is a predicate pattern
        if (exp is VennExpression venn)
        {
            CheckNoPredicatePattern(venn.LhsExpression);
            CheckNoPredicatePattern(venn.RhsExpression);
        }
        var visitor = ExpressionVisitor.Make(env);
        visitor.IsOptimizeForPatternMatching = true;
        IItemType contextItemType = IsAllowXPath40Syntax ? AnyGNodeType.Instance : AnyXNodeType.Instance;
        var cit = visitor.Configuration.MakeContextItemStaticInfo(contextItemType, Optionality.Optional);
        MatchPattern pat;
        try
        {
            pat = PatternMaker.FromExpression(exp.Simplify().TypeCheck(visitor, cit), env.Configuration, true);
        }
        catch (XPathException)
        {
            pat = PatternMaker.FromExpression(exp.Simplify(), env.Configuration, true);
        }
        if (exp is FilterExpression)
        {
            // the pattern has been simplified but keeps a default priority from its syntactic form (test match-058)
            pat.SetPriority(0.5);
        }
        return pat;
    }

    /// <inheritdoc/>
    public override Expression ParseParenthesizedExpression()
    {
        var exp = base.ParseParenthesizedExpression();
        if (_inPredicate > 0)
        {
            return exp;
        }
        // Unless within a predicate, a parenthesized pattern is allowed here, but not a predicate pattern
        CheckNoPredicatePattern(exp);
        return exp;
    }

    private void CheckNoPredicatePattern(Expression exp)
    {
        if (exp is ContextItemExpression)
        {
            Grumble("A PredicatePattern can appear only at the outermost level (parentheses and union operator are not allowed)");
        }
        if (exp is FilterExpression fe)
        {
            CheckNoPredicatePattern(fe.Base);
        }
        if (exp is VennExpression venn)
        {
            CheckNoPredicatePattern(venn.LhsExpression);
            CheckNoPredicatePattern(venn.RhsExpression);
        }
    }

    /// <inheritdoc/>
    protected override void CustomizeTokenizer(Tokenizer t)
    {
        // no action
    }

    /// <inheritdoc/>
    public override Expression ParseExpression()
    {
        if (_inPredicate > 0)
        {
            return base.ParseExpression();
        }
        return ParseBinaryExpression(ParsePathExpression(), 10);
    }

    /// <inheritdoc/>
    protected override Expression ParseBasicStep(bool firstInPattern)
    {
        if (_inPredicate > 0)
        {
            return base.ParseBasicStep(firstInPattern);
        }
        var t = Tokenizer;
        var tok = t.CurrentToken;
        if (tok == Token.Dollar)
        {
            if (!firstInPattern)
            {
                Grumble("In an XSLT pattern, a variable reference is allowed only as the first step in a path");
            }
            return base.ParseBasicStep(firstInPattern);
        }
        if (tok is NameToken)
        {
            if (t.PeekAhead() == Token.LCurly || t.PeekAhead() == Token.Hash)
            {
                Grumble("Token " + t.PeekAhead() + " not allowed here in an XSLT pattern");
            }
            return base.ParseBasicStep(firstInPattern);
        }
        if (tok is StringLiteralToken or NumericLiteralToken or StringTemplateToken or StringConstructorToken)
        {
            Grumble("Token " + CurrentTokenDisplay() + " not allowed here in an XSLT pattern");
        }
        return base.ParseBasicStep(firstInPattern);
    }

    /// <inheritdoc/>
    protected override void CheckAllowedFunctionArgument(Expression arg)
    {
        if (_inPredicate > 0)
        {
            return;
        }
        if (arg is not (VariableReference or Literal) || arg is FunctionLiteral || Literal.IsEmptySequence(arg))
        {
            Grumble("Expression " + arg + " is not allowed as a function argument in an XSLT pattern");
        }
    }

    /// <inheritdoc/>
    protected override void TestPermittedAxis(int axis, string errorCode)
    {
        base.TestPermittedAxis(axis, errorCode);
        if (_inPredicate == 0 && !AxisInfo.IsSubtreeAxis[axis])
        {
            Grumble("The " + AxisInfo.AxisName[axis] + " axis is not allowed in a pattern");
        }
    }

    /// <inheritdoc/>
    protected override Expression ParsePredicate()
    {
        ++_inPredicate;
        var exp = ParseExpression();
        --_inPredicate;
        return exp;
    }

    /// <inheritdoc/>
    protected override Expression ParseFunctionCall(string name, Expression? prefixArgument)
    {
        // The XSLT rules allow root() but not root(.). The XPath parser expands root() to
        // root(.), so the arguments actually parsed are counted.
        _argumentsParsed = 0;
        var offset = Tokenizer.CurrentTokenStartOffset;
        var fn = base.ParseFunctionCall(name, prefixArgument);
        if (_inPredicate <= 0 && !fn.IsCallOn<SuperId>() && !fn.IsCallOn<KeyFn>() && !fn.IsCallOn<Doc>() &&
            !(fn.IsCallOn<Root_1>() && _argumentsParsed == 0))
        {
            Grumble("The " + fn + " function is not allowed in a pattern (unless in a predicate)", "XTSE0340", offset);
        }
        if (fn is CurrentGroupCall)
        {
            Grumble("The current-group() function cannot be used in a pattern", "XTSE1060", offset);
            return new ErrorExpression();
        }
        if (fn is CurrentGroupingKeyCall)
        {
            Grumble("The current-grouping-key() function cannot be used in a pattern", "XTSE1070", offset);
            return new ErrorExpression();
        }
        return fn;
    }

    /// <inheritdoc/>
    public override Expression ParseFunctionArgument()
    {
        _argumentsParsed++;
        if (_inPredicate > 0)
        {
            return base.ParseFunctionArgument();
        }
        var tok = Tokenizer.CurrentToken;
        if (tok == Token.Dollar)
        {
            var offset = Tokenizer.CurrentTokenStartOffset;
            var variableName = ParseEQName();
            return ResolveVariableReference(offset, variableName);
        }
        if (tok is StringLiteralToken)
        {
            return ParseStringLiteral(true);
        }
        if (tok is NumericLiteralToken)
        {
            return ParseNumericLiteral(true);
        }
        Grumble("A function argument in an XSLT pattern must be a variable reference or literal");
        return null!;
    }

    /// <inheritdoc/>
    public override Expression MakeTracer(Expression exp, StructuredQName? qName) => exp; // no tracing of patterns
}
