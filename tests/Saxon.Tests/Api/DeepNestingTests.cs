// New in the port: tests that a stylesheet, a query or an expression nested too deeply for the
// stack to compile ends in an error and not in a stack overflow, which in .NET ends the process
// (ARCHITECTURE.md, "Deep recursion"). Each test runs on a thread of its own with a stack of a
// known size, so that the depth that is too deep is the same on every platform.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Runtime.ExceptionServices;
using System.Security;
using System.Text;
using Saxon.Api;

namespace Saxon.Tests.Api;

public class DeepNestingTests
{
    // Windows' default for a thread, and the smallest default of the platforms the port runs on
    private const int OneMegabyte = 1024 * 1024;

    // Too deep for a stack of a megabyte, whichever of the compiler's passes meets it first
    private const int Deep = 5000;

    // Deeper than people write, and well within a megabyte
    private const int Moderate = 25;

    private const string TooDeep = "too deeply nested to compile: the stack is nearly full";

    private readonly Processor _proc = new(false);

    private static T OnThread<T>(int stackSize, Func<T> work)
    {
        T result = default!;
        ExceptionDispatchInfo? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                result = work();
            }
            catch (Exception e)
            {
                error = ExceptionDispatchInfo.Capture(e);
            }
        }, stackSize);
        thread.Start();
        thread.Join();
        error?.Throw();
        return result;
    }

    // before, repeated; then the middle; then after, repeated
    private static string Nest(string before, string middle, string after, int depth)
    {
        var sb = new StringBuilder((before.Length + after.Length) * depth + middle.Length);
        for (var i = 0; i < depth; i++)
        {
            sb.Append(before);
        }
        sb.Append(middle);
        for (var i = 0; i < depth; i++)
        {
            sb.Append(after);
        }
        return sb.ToString();
    }

    private static string Stylesheet(string declarations) =>
        "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'" +
        " xmlns:xs='http://www.w3.org/2001/XMLSchema' xmlns:f='urn:f' exclude-result-prefixes='#all'>" +
        declarations + "</xsl:stylesheet>";

    private static string Template(string body) =>
        "<xsl:template name='xsl:initial-template'>" + body + "</xsl:template>";

    private static string ValueOf(string expression) =>
        Template("<xsl:value-of select=\"" + SecurityElement.Escape(expression) + "\"/>");

    // Compiles and runs a stylesheet, as the command line does; the compiler's errors go to the list
    private string CallTemplate(string declarations, IList<IXmlProcessingError> errors, int stackSize = OneMegabyte) =>
        OnThread(stackSize, () =>
        {
            var compiler = _proc.NewXsltCompiler();
            compiler.SetErrorList(errors);
            var transformer = compiler.Compile(new StringReader(Stylesheet(declarations))).Load30();
            var writer = new StringWriter();
            transformer.CallTemplate(null, _proc.NewSerializer(writer));
            return writer.ToString();
        });

    private string Query(string query, IList<IXmlProcessingError> errors, int stackSize = OneMegabyte) =>
        OnThread(stackSize, () =>
        {
            var compiler = _proc.NewXQueryCompiler();
            compiler.SetErrorList(errors);
            var writer = new StringWriter();
            compiler.Compile(query).Load().Run(_proc.NewSerializer(writer));
            return writer.ToString();
        });

    // The error is the one the compiler reported or the one that came out, whichever says more
    private static void AssertTooDeep(Func<IList<IXmlProcessingError>, string> work, string errorCode = "SXLM0001", string text = TooDeep)
    {
        var errors = new List<IXmlProcessingError>();
        var e = Assert.Throws<SaxonApiException>(() => work(errors));
        var messages = errors.Select(error => error.ErrorCode?.LocalPart + ": " + error.Message).ToList();
        messages.Add(e.ErrorCode?.LocalName + ": " + e.Message);
        Assert.Contains(messages, message => message.StartsWith(errorCode + ": ", StringComparison.Ordinal) && message.Contains(text));
    }

    private static void AssertCompiles(Func<IList<IXmlProcessingError>, string> work)
    {
        var errors = new List<IXmlProcessingError>();
        work(errors);
        Assert.DoesNotContain(errors, error => !error.IsWarning);
    }

    // Expressions of XPath: what is repeated before the middle, the middle, what is repeated after it
    public static TheoryData<string, string, string> Expressions => new()
    {
        { "(", "1", ")" },
        { "", "1", " + 1" }, // parsed in a loop, and a deep tree all the same
        { "", "1", " ! 1" },
        { "", "'a'", " || 'a'" },
        { "", "true()", " and true()" },
        { "abs(", "1", ")" },
        { "[", "1", "]" },
        { "map{1:", "1", "}" },
        { "(", "1", ")[1]" },
        { "", "(1)", "[1]" },
        { "if (current-date() lt xs:date('2000-01-01')) then 0 else ", "1", "" },
        { "for $x in 1 return ", "1", "" },
        { "let $x := ", "1", " return $x" },
        { "some $x in 1 satisfies ", "true()", "" },
        { "function() { ", "1", " }" },
        { "", "1", " treat as item()" },
    };

    [Theory]
    [MemberData(nameof(Expressions))]
    public void AnExpressionNestedTooDeeplyIsAnErrorInAStylesheet(string before, string middle, string after) =>
        // The Java ends in StackOverflowError
        AssertTooDeep(errors => CallTemplate(ValueOf(Nest(before, middle, after, Deep)), errors));

    [Theory]
    [MemberData(nameof(Expressions))]
    public void AnExpressionNestedTooDeeplyIsAnErrorInAQuery(string before, string middle, string after) =>
        AssertTooDeep(errors => Query(Nest(before, middle, after, Deep), errors));

    [Theory]
    [MemberData(nameof(Expressions))]
    public void AnExpressionNestedModeratelyCompiles(string before, string middle, string after)
    {
        var expression = "count(" + Nest(before, middle, after, Moderate) + ")";
        Assert.Contains(">1<", CallTemplate(Template("<r><xsl:value-of select=\"" + SecurityElement.Escape(expression) + "\"/></r>"), []));
        Assert.EndsWith("1", Query(expression, []));
    }

    [Theory]
    [InlineData("array(", "xs:integer", ")")]
    [InlineData("function(", "item()", ") as item()")]
    [InlineData("map(xs:string, ", "item()", ")")]
    public void ATypeNestedTooDeeplyIsAnError(string before, string middle, string after)
    {
        AssertTooDeep(errors => Query("1 instance of " + Nest(before, middle, after, Deep), errors));
        Assert.EndsWith("false", Query("1 instance of " + Nest(before, middle, after, Moderate), []));
    }

    [Fact]
    public void UnaryMinusNestedDeeplyIsAnErrorOrFits()
    {
        // .NET Framework's 64-bit compiler makes the parser's recursion for a unary operator a
        // tail call, and the rest fits a megabyte there; elsewhere it is too deep to compile
        var expression = Nest("-", "1", "", Deep);
        try
        {
            Assert.EndsWith("1", Query(expression, []));
        }
        catch (SaxonApiException e)
        {
            Assert.Equal("SXLM0001", e.ErrorCode?.LocalName);
            Assert.Contains(TooDeep, e.Message);
        }
        Assert.EndsWith("-1", Query(Nest("-", "1", "", Moderate), []));
    }

    [Fact]
    public void AnExpressionNestedTooDeeplyIsAnErrorOnASmallStackToo() =>
        // A quarter of a megabyte, as some servers give their request threads
        AssertTooDeep(errors => Query(Nest("(", "1", ")", Deep), errors, 256 * 1024));

    [Fact]
    public void AnExpressionNestedTooDeeplyIsAnErrorInXslEvaluate() =>
        // Compiled as the stylesheet runs; xsl:evaluate reports any static error as XTDE3160
        AssertTooDeep(errors => CallTemplate(Template(
                "<xsl:evaluate xpath=\"string-join((1 to " + Deep + ")!'(') || '1' || string-join((1 to " + Deep + ")!')')\"/>"), errors),
            "XTDE3160");

    [Fact]
    public void ARegularExpressionNestedTooDeeplyIsAnError()
    {
        var errors = new List<IXmlProcessingError>();
        var e = Assert.Throws<SaxonApiException>(() =>
            Query("matches('a', string-join((1 to " + Deep + ")!'(') || 'a' || string-join((1 to " + Deep + ")!')'))", errors));
        Assert.Equal("SXRE0001", e.ErrorCode?.LocalName);
        Assert.Contains("The regular expression is too deeply nested to compile", e.Message);
    }

    [Theory]
    [InlineData("(/)/", "a", "[", "]")]
    [InlineData("", "a", "[", "]")]
    [InlineData("", "a", "/a", "")]
    [InlineData("", "a", " | a", "")]
    public void APatternNestedTooDeeplyIsAnError(string start, string middle, string before, string after) =>
        AssertTooDeep(errors => CallTemplate(
            "<xsl:template match=\"" + start + Nest(middle + before, middle, after, Deep) + "\"/>" + Template("<a/>"), errors));

    // Instructions of XSLT: the start tag and the end tag
    public static TheoryData<string, string> Instructions => new()
    {
        { "<a>", "</a>" },
        { "<xsl:if test='current-date() gt xs:date(\"2000-01-01\")'>", "</xsl:if>" },
        { "<xsl:if test='true()'>", "</xsl:if>" },
        { "<xsl:choose><xsl:when test='current-date() lt xs:date(\"2000-01-01\")'/><xsl:otherwise>", "</xsl:otherwise></xsl:choose>" },
        { "<xsl:for-each select='1'>", "</xsl:for-each>" },
        { "<xsl:variable name='v'>", "</xsl:variable><xsl:copy-of select='$v'/>" },
        { "<xsl:element name='a'>", "</xsl:element>" },
        { "<xsl:sequence>", "</xsl:sequence>" },
        { "<xsl:try>", "<xsl:catch/></xsl:try>" },
    };

    [Theory]
    [MemberData(nameof(Instructions))]
    public void AStylesheetNestedTooDeeplyIsAnError(string start, string end) =>
        // The Java ends in StackOverflowError
        AssertTooDeep(errors => CallTemplate(Template(Nest(start, "x", end, Deep)), errors));

    [Theory]
    [MemberData(nameof(Instructions))]
    public void AStylesheetNestedModeratelyCompiles(string start, string end) =>
        Assert.Contains("x", CallTemplate(Template(Nest(start, "x", end, Moderate)), []));

    [Fact]
    public void AStylesheetNestedTooDeeplyIsAnErrorOnASmallStackToo() =>
        AssertTooDeep(errors => CallTemplate(Template(Nest("<a>", "x", "</a>", Deep)), errors, 256 * 1024));

    // Expressions of XQuery
    public static TheoryData<string, string, string> QueryExpressions => new()
    {
        { "<a>", "x", "</a>" },
        { "<a>{", "1", "}</a>" },
        { "<a b=\"{", "1", "}\"/>" },
        { "element a {", "1", "}" },
        { "switch (1) case 2 return 0 default return ", "1", "" },
        { "typeswitch (1) case xs:string return 0 default return ", "1", "" },
        { "try { ", "1", " } catch * { 0 }" },
        { "for $x in 1 where $x return ", "1", "" },
    };

    [Theory]
    [MemberData(nameof(QueryExpressions))]
    public void AQueryNestedTooDeeplyIsAnError(string before, string middle, string after) =>
        // The Java ends in StackOverflowError
        AssertTooDeep(errors => Query(Nest(before, middle, after, Deep), errors));

    [Theory]
    [MemberData(nameof(QueryExpressions))]
    public void AQueryNestedModeratelyCompiles(string before, string middle, string after) =>
        Assert.NotEqual("", Query(Nest(before, middle, after, Moderate), []));

    [Theory]
    [InlineData("", "$v", " + 1")]
    [InlineData("-", "$v", "")]
    [InlineData("abs(", "$v", ")")]
    [InlineData("", "(1 to $v)", "[. gt 0]")]
    [InlineData("if ($v gt 0) then ", "$v", " else 0")]
    [InlineData("<a>{", "$v", "}</a>")]
    [InlineData("[", "$v", "]")]
    [InlineData("string(", "$v", ") => string-length()")]
    public void AQueryCompiledOnALargeStackAndRunOnASmallOneIsAnErrorOrFits(string before, string middle, string after)
    {
        // Nothing here is too deep to compile with 64 MB. With a quarter of a megabyte it is too
        // deep to evaluate on .NET, which is found when the expression is first prepared for
        // evaluation; .NET Framework's frames are smaller, and some of these fit.
        var executable = OnThread(64 * OneMegabyte, () => _proc.NewXQueryCompiler().Compile(
            "declare variable $v external := 1; " + Nest(before, middle, after, 1000)));
        try
        {
            Assert.NotEqual("", OnThread(256 * 1024, () =>
            {
                var writer = new StringWriter();
                executable.Load().Run(_proc.NewSerializer(writer));
                return writer.ToString();
            }));
        }
        catch (SaxonApiException e)
        {
            Assert.Equal("SXLM0001", e.ErrorCode?.LocalName);
            Assert.Contains("too deeply nested", e.Message);
        }
    }

    [Fact]
    public void VariablesInlinedIntoADeepExpressionAreAnError() =>
        // Each variable is used once, so the optimizer puts its value in place of the reference:
        // no nesting in the source, and an expression as deep as the list of variables is long
        AssertTooDeep(errors => Query(
            "declare variable $v external := 1; let $x0 := $v " +
            string.Concat(Enumerable.Range(1, Deep).Select(i => "let $x" + i + " := $x" + (i - 1) + " + 1 ")) +
            "return $x" + Deep, errors));

    [Fact]
    public void GlobalVariablesThatEachNeedTheNextAreAnError() =>
        // Which check meets the nearly full stack first (the compiler's, on inlining the
        // variables, or the evaluator's) depends on the platform's frames
        AssertTooDeep(errors => CallTemplate(
            "<xsl:param name='p' select='1'/><xsl:variable name='v0' select='$p'/>" +
            string.Concat(Enumerable.Range(1, Deep).Select(i =>
                "<xsl:variable name='v" + i + "' select='$v" + (i - 1) + " + 1'/>")) +
            ValueOf("$v" + Deep), errors), text: "the stack is nearly full");
}
