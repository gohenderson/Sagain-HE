// Ported from net/sf/saxon/query/XQueryParser.java (Saxon-HE 13.1) (in part).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Saxon.Expr;
using Saxon.Expr.Instruct;
using Saxon.Expr.Parser;
using Saxon.Functions;
using Saxon.Om;
using Saxon.Pattern;
using Saxon.Pattern.QName;
using Saxon.Str;
using Saxon.Trans;
using Saxon.Value;

namespace Saxon.Query;

// The XQuery-only expressions: typeswitch, switch, validate, extension expressions, try/catch
// and string constructors.
internal partial class XQueryParser
{
    /// <summary>Parses a <c>typeswitch</c> expression.</summary>
    /// <returns>The expression.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    /// <remarks>
    /// The expression is compiled to
    /// <c>let $zz := operand return if ($zz instance of t1) then action1 else if ... else default</c>;
    /// a case clause that binds a variable has <c>let $v := $zz return action</c> as its action.
    /// </remarks>
    protected override Expression ParseTypeswitchExpression()
    {
        NextToken();
        ReadToken(Token.LParen);
        var operand = ParseExpression();
        var types = new List<List<SequenceType>>(10);
        var actions = new List<Expression>(10);
        ReadToken(Token.RParen);

        // The Java made "let $v as type := $zzz return action-n", but that gives a compile-time
        // error when a case clause has an impossible type.
        var outerLet = MakeLetExpression();
        outerLet.RequiredType = SequenceType.AnySequence;
        outerLet.VariableQName = new StructuredQName("zz", NamespaceUri.Saxon, "zz_typeswitchVar");
        outerLet.Sequence = operand;

        var braced = false;
        if (Tokenizer.CurrentToken == Token.LCurly)
        {
            CheckLanguageVersion40("braces in a typeswitch expression");
            braced = true;
            NextToken();
        }

        while (IsKeyword("case"))
        {
            List<SequenceType> typeList;
            Expression action;
            NextToken();
            if (Tokenizer.CurrentToken == Token.Dollar)
            {
                NextToken();
                var var = ReadName();
                var varQName = MakeStructuredQName(var, NamespaceUri.Null);
                ReadKeyword("as");
                typeList = ParseSequenceTypeList();
                action = MakeTracer(ParseTypeswitchReturnClause(varQName, outerLet), varQName);
            }
            else
            {
                typeList = ParseSequenceTypeList();
                action = MakeTracer(ParseExprSingle(), null);
            }
            types.Add(typeList);
            actions.Add(action);
        }
        if (types.Count == 0)
        {
            Grumble("At least one case clause is required in a typeswitch");
        }
        ReadKeyword("default");
        Expression defaultAction;
        if (Tokenizer.CurrentToken == Token.Dollar)
        {
            NextToken();
            var var = ReadName();
            var varQName = MakeStructuredQName(var, NamespaceUri.Null);
            ReadKeyword("return");
            defaultAction = MakeTracer(ParseTypeswitchReturnClause(varQName, outerLet), varQName);
        }
        else
        {
            ReadKeyword("return");
            defaultAction = MakeTracer(ParseExprSingle(), null);
        }

        var lastAction = defaultAction;
        // The ragged "choose" is later flattened into a single-level choose, saving stack space
        for (var i = types.Count - 1; i >= 0; i--)
        {
            var var = new LocalVariableReference(outerLet);
            SetLocation(var);
            Expression ioe = new InstanceOfExpression(var, types[i][0]);
            for (var j = 1; j < types[i].Count; j++)
            {
                ioe = new OrExpression(ioe, new InstanceOfExpression(var.Copy(new RebindingMap()), types[i][j]));
            }
            SetLocation(ioe);
            var ife = Choose.MakeConditional(ioe, actions[i], lastAction);
            SetLocation(ife);
            lastAction = ife;
        }
        outerLet.Action = lastAction;
        if (braced)
        {
            ReadToken(Token.RCurly);
        }
        return MakeTracer(outerLet, null);
    }

    private List<SequenceType> ParseSequenceTypeList()
    {
        var typeList = new List<SequenceType>();
        while (true)
        {
            typeList.Add(ParseSequenceType());
            if (Tokenizer.CurrentToken == Token.VBar)
            {
                NextToken();
            }
            else
            {
                break;
            }
        }
        ReadKeyword("return");
        return typeList;
    }

    private LetExpression ParseTypeswitchReturnClause(StructuredQName varQName, LetExpression outerLet)
    {
        var innerLet = MakeLetExpression();
        innerLet.RequiredType = SequenceType.AnySequence;
        innerLet.VariableQName = varQName;
        innerLet.Sequence = new LocalVariableReference(outerLet);
        DeclareRangeVariable(innerLet);
        var action = ParseExprSingle();
        UndeclareRangeVariable();
        innerLet.Action = action;
        return innerLet;
    }

    /// <summary>Parses a <c>switch</c> expression.</summary>
    /// <returns>The expression.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    /// <remarks>
    /// The expression is compiled to
    /// <c>let $zz := zero-or-one(atomize(operand)) return if ($zz eq c1) then action1 else ...</c>,
    /// using <see cref="SwitchCaseComparison"/> for the tests. (XQuery 4.0's forms without an
    /// operand or with braces need Saxon-PE.)
    /// </remarks>
    protected override Expression ParseSwitchExpression()
    {
        Expression comparand;
        var braced = false;
        NextToken();
        ReadToken(Token.LParen);
        if (Tokenizer.CurrentToken == Token.RParen)
        {
            NextToken();
            CheckLanguageVersion40("a switch expression with no explicit operand");
            comparand = Literal.MakeLiteral(BooleanValue.True);
        }
        else
        {
            comparand = ParseExpression();
            ReadToken(Token.RParen);
        }
        if (Tokenizer.CurrentToken == Token.LCurly)
        {
            CheckLanguageVersion40("a switch expression with braces");
            braced = true;
            NextToken();
        }
        else
        {
            ExpectKeyword("case");
        }

        var conditions = new List<Expression>(10);
        var actions = new List<Expression>(10);

        // The optimizer turns this into a switch when all the cases are literal constants.
        var outerLet = MakeLetExpression();
        outerLet.RequiredType = SequenceType.OptionalAtomic;
        outerLet.VariableQName = new StructuredQName("zz", NamespaceUri.Saxon, "zz_switchVar");
        outerLet.Sequence = Atomizer.MakeAtomizer(comparand, null);

        do
        {
            var caseExpressions = new List<Expression>(4);
            ExpectKeyword("case");
            do
            {
                NextToken();
                caseExpressions.Add(ParseExprSingle());
            }
            while (IsKeyword("case"));

            ReadKeyword("return");

            var action = ParseExprSingle();
            for (var i = 0; i < caseExpressions.Count; i++)
            {
                var vc = new SwitchCaseComparison(
                    new LocalVariableReference(outerLet),
                    OperatorSymbol.FEQ,
                    caseExpressions[i],
                    LanguageVersion >= 40);
                if (i == 0)
                {
                    conditions.Add(vc);
                    actions.Add(action);
                }
                else
                {
                    var last = conditions[conditions.Count - 1];
                    conditions.RemoveAt(conditions.Count - 1);
                    conditions.Add(new OrExpression(last, vc));
                }
            }
        }
        while (IsKeyword("case"));

        ReadKeyword("default");
        ReadKeyword("return");
        var defaultExpr = ParseExprSingle();
        conditions.Add(Literal.MakeLiteral(BooleanValue.True));
        actions.Add(defaultExpr);

        outerLet.Action = new Choose(conditions.ToArray(), actions.ToArray());

        if (braced)
        {
            ReadToken(Token.RCurly);
        }
        return MakeTracer(outerLet, null);
    }

    /// <summary>Parses a <c>validate</c> expression, which needs a schema-aware processor.</summary>
    /// <returns>Never returns in Saxon-HE.</returns>
    /// <exception cref="XPathException">Always: <c>XQST0009</c>.</exception>
    /// <remarks>The rest of the Java method (which Saxon-HE never reaches) isn't ported.</remarks>
    protected override Expression ParseValidateExpression()
    {
        ReadKeyword("validate");
        EnsureSchemaAware("validate expression");
        return new ErrorExpression();
    }

    /// <summary>Parses an extension expression: one or more pragmas, then <c>{ expr }</c>.</summary>
    /// <returns>The expression (the braced expression, as Saxon-HE recognizes no pragmas).</returns>
    /// <exception cref="XPathException">A static error, such as <c>XQST0079</c> for an empty fallback.</exception>
    /// <remarks>
    /// Saxon-HE ignores every pragma: <c>saxon:validate-type</c> needs Saxon-EE, and a warning is
    /// given for it and for any other pragma in the Saxon namespace, so the validating branches
    /// of the Java method aren't ported.
    /// </remarks>
    protected override Expression ParseExtensionExpression()
    {
        var pragmaContent = Tokenizer.CurrentToken.ToString();
        StringValue? qname = null;
        foreach (var token in Whitespace.Tokens(pragmaContent.Substring(2, pragmaContent.Length - 4)))
        {
            qname = token;
            break;
        }
        if (qname is null)
        {
            Grumble("Missing EQName in pragma");
            return new ErrorExpression();
        }
        var pragmaName = MakeStructuredQName(qname.StringValue, NamespaceUri.Null);
        if (ReferenceEquals(pragmaName.NamespaceUri, NamespaceUri.Saxon))
        {
            if (pragmaName.LocalPart == "validate-type")
            {
                Warning("Ignoring saxon:validate-type. To use this feature " +
                        "you need the Saxon-EE processor from https://www.saxonica.com/", "SXWN9042");
            }
            else
            {
                Warning("Ignored pragma " + qname + " (unrecognized Saxon pragma)", "SXWN9042");
            }
        }

        NextToken();
        Expression expr;
        if (Tokenizer.CurrentToken is PragmaToken)
        {
            // multiple pragmas are allowed in an extension expression
            expr = ParseExtensionExpression();
        }
        else
        {
            ReadToken(Token.LCurly);
            if (Tokenizer.CurrentToken == Token.RCurly)
            {
                NextToken();
                Grumble("Unrecognized pragma, with no fallback expression", "XQST0079");
            }
            expr = ParseExpression();
            ReadToken(Token.RCurly);
        }
        return expr;
    }

    /// <summary>
    /// Parses a <c>try</c>/<c>catch</c> expression:
    /// <c>try { Expr } catch NameTest ('|' NameTest)* { Expr }</c>, repeated.
    /// </summary>
    /// <returns>The expression.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    protected override Expression ParseTryCatchExpression()
    {
        if (LanguageVersion < 30)
        {
            Grumble("try/catch requires XQuery 3.0");
        }
        ReadKeyword("try");
        ReadToken(Token.LCurly);
        var offset = Tokenizer.CurrentTokenStartOffset;
        var tryExpr = Tokenizer.CurrentToken == Token.RCurly && LanguageVersion >= 31
            ? Literal.MakeEmptySequence()
            : ParseExpression();
        var tryCatch = new TryCatch(tryExpr);
        SetLocation(tryCatch, offset);
        ReadToken(Token.RCurly);
        var foundOneCatch = false;
        var tests = new List<IQNameTest>();
        while (IsKeyword("catch"))
        {
            tests.Clear();
            foundOneCatch = true;
            do
            {
                NextToken();
                var tok = Tokenizer.CurrentToken;
                if (tok is WildcardToken wildcard)
                {
                    tests.Add(wildcard.Prefix == "*"
                        ? MakeLocalQNameTest(wildcard.Suffix)
                        : MakeNamespaceQNameTest(wildcard.Prefix));
                }
                else if (tok is NameToken nameToken)
                {
                    tests.Add(MakeQNameTest(nameToken.Value));
                }
                else if (tok == Token.Star)
                {
                    tests.Add(AnyQNameTest.Instance);
                }
                else
                {
                    Grumble("Unrecognized name test in catch clause at " + Tokenizer.CurrentToken);
                    return new ErrorExpression();
                }
                NextToken();
            }
            while (Tokenizer.CurrentToken == Token.VBar);
            var test = tests.Count == 1 ? tests[0] : new UnionQNameTest(tests);
            CatchDepth++;
            ReadToken(Token.LCurly);
            var catchExpr = Tokenizer.CurrentToken == Token.RCurly && LanguageVersion >= 31
                ? Literal.MakeEmptySequence()
                : ParseExpression();
            tryCatch.AddCatchExpression(test, catchExpr);
            ReadToken(Token.RCurly);
            CatchDepth--;
        }
        if (IsKeyword("finally"))
        {
            foundOneCatch = true;
            NextToken();
            ReadToken(Token.LCurly);
            var finallyExpr = Tokenizer.CurrentToken == Token.RCurly
                ? Literal.MakeEmptySequence()
                : ParseExpression();
            ReadToken(Token.RCurly);
            tryCatch.SetFinallyExpression(finallyExpr);
        }
        if (!foundOneCatch)
        {
            Grumble("After try{}, expected 'catch'" + (LanguageVersion >= 40 ? " or 'finally'" : ""));
        }
        return tryCatch;
    }

    /// <summary>
    /// Parses a string constructor (XQuery 3.1): <c>``[ ... ]``</c>, with embedded expressions
    /// written <c>`{ Expr? }`</c>.
    /// </summary>
    /// <returns>A call on <c>concat()</c> of the literal parts and the embedded expressions,
    /// each joined with single spaces.</returns>
    /// <exception cref="XPathException">A static error.</exception>
    protected override Expression ParseStringConstructor()
    {
        var t = Tokenizer;
        var offset = t.CurrentTokenStartOffset;
        var constructor = (StringConstructorToken)t.CurrentToken;
        var components = new List<Expression>();
        var currentPart = new StringBuilder();
        var finished = false;
        // Absorb the leading ``[` identified by the tokenizer
        t.InputOffset += 2;
        do
        {
            var c = t.NextChar();
            switch (c)
            {
                case (char)0:
                    Grumble("Unclosed string template");
                    return new ErrorExpression();
                case '`':
                    if (t.PeekChar() == '{')
                    {
                        if (currentPart.Length > 0)
                        {
                            components.Add(new StringLiteral(currentPart.ToString()));
                            currentPart.Clear();
                        }
                        t.NextChar();
                        t.StartEmbeddedExpression();
                        if (t.CurrentToken != Token.Eof)
                        {
                            var exp = ParseExpression();
                            var rscSJ = new RetainedStaticContext(StaticContext);
                            var fnSJ = SystemFunction.MakeCall("string-join", rscSJ, exp, new StringLiteral(StringValue.SingleSpace));
                            ExpressionTool.CopyLocationInfo(exp, fnSJ);
                            components.Add(fnSJ);
                            Expect(Token.Eof);
                        }
                        t.EndEmbeddedExpression();
                        var beyond = t.NextChar();
                        if (beyond != '`')
                        {
                            Grumble("In string constructor, an embedded expression must end with \"}`\"");
                        }
                    }
                    else
                    {
                        currentPart.Append(c);
                    }
                    break;
                case ']':
                    if (t.PeekChar() == '`' && t.PeekChar2() == '`')
                    {
                        if (currentPart.Length > 0)
                        {
                            components.Add(new StringLiteral(currentPart.ToString()));
                            currentPart.Clear();
                        }
                        t.NextChar();
                        t.NextChar();
                        finished = true;
                        constructor.Close();
                    }
                    else
                    {
                        currentPart.Append(c);
                    }
                    break;
                default:
                    currentPart.Append(c);
                    break;
            }
        }
        while (!finished);

        var result = SystemFunction.MakeCall("concat", StaticContext.MakeRetainedStaticContext(), components.ToArray());
        SetLocation(result, offset);
        return result;
    }
    /// <summary>
    /// Makes a let expression: an <see cref="EagerLetExpression"/> when compiling with tracing,
    /// so that the trace shows the variable evaluated where it is declared.
    /// </summary>
    protected LetExpression MakeLetExpression() =>
        Module.UserQueryContext!.IsCompileWithTracing ? new EagerLetExpression() : new LetExpression();
}
