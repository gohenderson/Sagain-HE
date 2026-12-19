// New in the port: tests that recursion too deep for the stack ends in an error and not in a
// stack overflow, which in .NET ends the process (ARCHITECTURE.md, "Deep recursion"). Each test
// runs on a thread of its own with a stack of a known size, so that the depth that is too deep
// is the same on every platform, and so that the depths can be small.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Runtime.ExceptionServices;
using System.Text;
using Sagain.Api;

namespace Sagain.Tests.Api;

public class DeepRecursionTests
{
    // Windows' default for a thread, and the smallest default of the platforms the port runs on
    private const int OneMegabyte = 1024 * 1024;

    // Deep enough to overflow a stack of several megabytes, and under the 32,767 levels a tiny tree holds
    private const int Deep = 30000;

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

    private static string Nested(int depth)
    {
        var sb = new StringBuilder(depth * 7 + 1);
        for (var i = 0; i < depth; i++)
        {
            sb.Append("<a>");
        }
        sb.Append('x');
        for (var i = 0; i < depth; i++)
        {
            sb.Append("</a>");
        }
        return sb.ToString();
    }

    private static string Stylesheet(string declarations) =>
        "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'" +
        " xmlns:xs='http://www.w3.org/2001/XMLSchema' xmlns:f='urn:f' exclude-result-prefixes='#all'>" +
        declarations + "</xsl:stylesheet>";

    // Transforms a document and serializes the result, as the command line does
    private string Transform(string declarations, string document, int stackSize = OneMegabyte) =>
        OnThread(stackSize, () =>
        {
            var transformer = _proc.NewXsltCompiler().Compile(new StringReader(Stylesheet(declarations))).Load30();
            var writer = new StringWriter();
            transformer.ApplyTemplates(new StringReader(document), new Uri("http://example.com/deep.xml"),
                _proc.NewSerializer(writer));
            return writer.ToString();
        });

    private string CallTemplate(string declarations) =>
        OnThread(OneMegabyte, () =>
        {
            var transformer = _proc.NewXsltCompiler().Compile(new StringReader(Stylesheet(declarations))).Load30();
            var writer = new StringWriter();
            transformer.CallTemplate(null, _proc.NewSerializer(writer));
            return writer.ToString();
        });

    private string Query(string query) =>
        OnThread(OneMegabyte, () =>
        {
            var writer = new StringWriter();
            _proc.NewXQueryCompiler().Compile(query).Load().Run(_proc.NewSerializer(writer));
            return writer.ToString();
        });

    private static void AssertTooDeep(Func<string> work, string message)
    {
        var e = Assert.Throws<SaxonApiException>(work);
        Assert.Equal("SXLM0001", e.ErrorCode?.LocalName);
        Assert.Contains(message, e.Message);
    }

    private const string TooManyApplyTemplates = "Too many nested apply-templates calls";
    private const string TooManyTemplateCalls = "Too many nested template or function calls";
    private const string TooManyFunctionCalls = "Too many nested function calls";
    private const string TreeTooDeep = "The tree of nodes is too deeply nested";

    [Theory]
    [InlineData("<xsl:mode on-no-match='shallow-copy'/>")]
    [InlineData("<xsl:mode on-no-match='shallow-skip'/>")]
    [InlineData("")] // the text-only-copy rules
    [InlineData("<xsl:template match='@*|node()'><xsl:copy><xsl:apply-templates select='@*|node()'/></xsl:copy></xsl:template>")]
    [InlineData("<xsl:template match='*'><e><xsl:apply-templates/></e></xsl:template>")]
    [InlineData("<xsl:template match='*'><xsl:variable name='v'><xsl:apply-templates/></xsl:variable><xsl:copy-of select='$v'/></xsl:template>")]
    [InlineData("<xsl:template match='*' priority='2'><e><xsl:next-match/></e></xsl:template><xsl:template match='*'><f><xsl:apply-templates/></f></xsl:template>")]
    public void ApplyingTemplatesDownADeepDocumentIsAnError(string declarations) =>
        // The review's case: the identity transformation of a deeply nested document. The Java
        // ends in StackOverflowError, or SXLM0001 where xsl:apply-templates catches it.
        AssertTooDeep(() => Transform(declarations, Nested(Deep)), TooManyApplyTemplates);

    [Fact]
    public void ADeepDocumentIsAnErrorOnASmallStackToo() =>
        // A quarter of a megabyte, as some servers give their request threads
        AssertTooDeep(() => Transform("<xsl:mode on-no-match='shallow-copy'/>", Nested(Deep), 256 * 1024),
            TooManyApplyTemplates);

    [Fact]
    public void ADocumentThatFitsTheStackIsTransformed()
    {
        var document = Nested(100);
        Assert.EndsWith(document, Transform("<xsl:mode on-no-match='shallow-copy'/>", document));
    }

    [Fact]
    public void ATransformerCanBeUsedAgainAfterTheError()
    {
        var result = OnThread(OneMegabyte, () =>
        {
            var transformer = _proc.NewXsltCompiler()
                .Compile(new StringReader(Stylesheet("<xsl:mode on-no-match='shallow-copy'/>"))).Load30();
            Assert.Throws<SaxonApiException>(() => transformer.ApplyTemplates(
                new StringReader(Nested(Deep)), new Uri("http://example.com/deep.xml"), _proc.NewSerializer(new StringWriter())));
            var writer = new StringWriter();
            transformer.ApplyTemplates(new StringReader("<a><b/></a>"), new Uri("http://example.com/a.xml"),
                _proc.NewSerializer(writer));
            return writer.ToString();
        });
        Assert.EndsWith("<a><b/></a>", result);
    }

    [Fact]
    public void CopyingADeepDocumentNodeByNodeIsAnError() =>
        // The deep-copy rule copies with Navigator.Copy, which recurses for each level
        AssertTooDeep(() => Transform("<xsl:mode on-no-match='deep-copy'/>", Nested(Deep)), TreeTooDeep);

    [Fact]
    public void ComparingDeepDocumentsIsAnError() =>
        AssertTooDeep(() => Transform(
            "<xsl:template match='/'><xsl:variable name='v'><xsl:copy-of select='.'/></xsl:variable>" +
            "<xsl:value-of select='deep-equal(., $v)'/></xsl:template>", Nested(Deep)), TreeTooDeep);

    [Fact]
    public void ADeepDocumentCanBeCopiedCountedAndSerialized()
    {
        // None of these recurses: the tiny tree copies, navigates and serializes in loops
        var document = Nested(Deep);
        Assert.EndsWith(document, Transform("<xsl:template match='/'><xsl:copy-of select='.'/></xsl:template>", document));
        Assert.Equal(Deep + " " + (Deep - 1) + " " + (Deep * 7 + 1),
            Transform("<xsl:output method='text'/><xsl:template match='/'><xsl:value-of select='count(//*), " +
                      "count((//*)[last()]/ancestor::*), string-length(serialize(.))'/></xsl:template>", document));
    }

    [Theory]
    // a call that isn't a tail call, inside an element, a variable, an attribute, and instructions that have a catch block
    [InlineData("<e><xsl:call-template name='r'><xsl:with-param name='n' select='$n - 1'/></xsl:call-template></e>")]
    [InlineData("<xsl:variable name='v'><xsl:call-template name='r'><xsl:with-param name='n' select='$n - 1'/></xsl:call-template></xsl:variable><xsl:copy-of select='$v'/><x/>")]
    [InlineData("<e><xsl:attribute name='a'><xsl:call-template name='r'><xsl:with-param name='n' select='$n - 1'/></xsl:call-template></xsl:attribute></e>")]
    [InlineData("<xsl:for-each-group select='1, 2' group-by='.'><xsl:sort select='.'/><e><xsl:call-template name='r'><xsl:with-param name='n' select='$n - 1'/></xsl:call-template></e></xsl:for-each-group>")]
    [InlineData("<xsl:iterate select='1'><e><xsl:call-template name='r'><xsl:with-param name='n' select='$n - 1'/></xsl:call-template></e></xsl:iterate>")]
    [InlineData("<xsl:try><e><xsl:call-template name='r'><xsl:with-param name='n' select='$n - 1'/></xsl:call-template></e><xsl:catch errors='*' select='0'/></xsl:try>")]
    public void RunawayNamedTemplateRecursionIsAnError(string body) =>
        // The Java catches StackOverflowError in CallTemplate and raises SXLM0001, which
        // xsl:try doesn't catch
        AssertTooDeep(() => CallTemplate(
            "<xsl:template name='xsl:initial-template'><xsl:call-template name='r'><xsl:with-param name='n' select='1000000'/></xsl:call-template></xsl:template>" +
            "<xsl:template name='r'><xsl:param name='n'/><xsl:if test='$n gt 0'>" + body + "</xsl:if></xsl:template>"),
            TooManyTemplateCalls);

    [Fact]
    public void TailRecursionThroughANamedTemplateStillUsesNoStack() =>
        Assert.EndsWith("done", CallTemplate(
            "<xsl:output method='text'/>" +
            "<xsl:template name='xsl:initial-template'><xsl:call-template name='r'><xsl:with-param name='n' select='200000'/></xsl:call-template></xsl:template>" +
            "<xsl:template name='r'><xsl:param name='n'/><xsl:choose><xsl:when test='$n gt 0'>" +
            "<xsl:call-template name='r'><xsl:with-param name='n' select='$n - 1'/></xsl:call-template></xsl:when>" +
            "<xsl:otherwise>done</xsl:otherwise></xsl:choose></xsl:template>"));

    [Theory]
    [InlineData("declare function local:f($n) { if ($n = 0) then 0 else 1 + local:f($n - 1) }; local:f(1000000)")]
    // through an element constructor, whose evaluator has a catch block
    [InlineData("declare function local:f($n) { if ($n = 0) then () else <e>{local:f($n - 1)}</e> }; count(local:f(1000000))")]
    // through a try expression that catches everything: SXLM0001 isn't caught, as in the Java
    [InlineData("declare function local:f($n) { try { if ($n = 0) then 0 else 1 + local:f($n - 1) } catch * { -1 } }; local:f(1000000)")]
    // through a predicate, a higher-order function and a dynamic call
    [InlineData("declare function local:f($n) { if ($n = 0) then 0 else (1 to 3)[local:f($n - 1) ge 0][1] }; local:f(1000000)")]
    [InlineData("declare function local:f($n) { if ($n = 0) then 0 else sort((1, 2), (), function($x) { local:f($n - 1) })[1] }; local:f(1000000)")]
    [InlineData("declare function local:f($n) { if ($n = 0) then 0 else 1 + apply(local:f#1, [$n - 1]) }; local:f(1000000)")]
    // an inline function that calls itself: no UserFunctionCall, so the Java has nothing to catch the overflow
    [InlineData("let $f := function($f, $n) { if ($n = 0) then 0 else 1 + $f($f, $n - 1) } return $f($f, 1000000)")]
    public void RunawayFunctionRecursionIsAnError(string query) =>
        AssertTooDeep(() => Query(query), TooManyFunctionCalls);

    [Theory]
    [InlineData("count(data(fold-left(1 to 100000, [1], function($a, $i) { [$a] })))")]
    [InlineData("string-length(serialize(fold-left(1 to 100000, [], function($a, $i) { [$a] }), map { 'method': 'adaptive' }))")]
    public void AtomizingOrSerializingDeeplyNestedArraysIsAnError(string query) =>
        AssertTooDeep(() => Query(query), "The arrays or maps are too deeply nested");

    // An error raised deep in a recursion that fits the stack. Each level's evaluators add
    // their location to the error as it passes; when they did that by catching it and
    // throwing it again, every level used several kilobytes of stack on the way out (.NET
    // doesn't unwind the stack until a catch block completes), and an error 300 calls deep
    // overflowed a one-megabyte stack.
    private const int FitsTheStack = 300;

    [Theory]
    [InlineData("declare function local:f($n) { if ($n = 0) then error(xs:QName('local:boom')) else <e>{local:f($n - 1)}</e> }; count(local:f(300))")]
    [InlineData("declare function local:f($n) { if ($n = 0) then error(xs:QName('local:boom')) else 1 + local:f($n - 1) }; local:f(300)")]
    [InlineData("declare function local:f($n) { if ($n = 0) then error(xs:QName('local:boom')) else <e a='{local:f($n - 1)}'/> }; count(local:f(300))")]
    [InlineData("declare function local:f($n) { if ($n = 0) then error(xs:QName('local:boom')) else (1 to 3)[local:f($n - 1) ge 0][1] }; local:f(300)")]
    // a try expression that doesn't catch the error must let it pass, not catch it and throw it again
    [InlineData("declare function local:f($n) { if ($n = 0) then error(xs:QName('local:boom')) else try { <e>{local:f($n - 1)}</e> } catch local:other { 1 } }; count(local:f(300))")]
    public void AnErrorRaisedDeepInARecursionComesOut(string query)
    {
        Assert.Contains("(" + FitsTheStack + ")", query);
        var e = Assert.Throws<SaxonApiException>(() => Query(query));
        Assert.Equal("boom", e.ErrorCode?.LocalName);
    }

    [Fact]
    public void AnErrorCaughtAndRaisedAgainAtEachLevelComesOut()
    {
        // The catch clause is evaluated after the .NET catch block completes, not inside it
        var e = Assert.Throws<SaxonApiException>(() => Query(
            "declare function local:f($n) { if ($n = 0) then error(xs:QName('local:boom')) else " +
            "try { <e>{local:f($n - 1)}</e> } catch * { error(xs:QName('local:again'), string($n)) } }; count(local:f(300))"));
        Assert.Equal("again", e.ErrorCode?.LocalName);
        Assert.Contains("300", e.Message);
    }

    [Fact]
    public void AnErrorCaughtDeepInARecursionIsCaught() =>
        Assert.EndsWith(">1</e>" + string.Concat(Enumerable.Repeat("</e>", 298)), Query(
            "declare function local:f($n) { if ($n = 0) then error(xs:QName('local:boom')) else " +
            "try { <e>{local:f($n - 1)}</e> } catch * { $n } }; local:f(300)"));

    [Fact]
    public void AnErrorRaisedDeepInTemplatesComesOut()
    {
        var e = Assert.Throws<SaxonApiException>(() => Transform(
            "<xsl:template match='*'><e><xsl:apply-templates/></e></xsl:template>" +
            "<xsl:template match='text()'><xsl:sequence select=\"error(xs:QName('f:boom'))\"/></xsl:template>",
            Nested(FitsTheStack)));
        Assert.Equal("boom", e.ErrorCode?.LocalName);
    }

    [Fact]
    public void ADocumentNestedDeeperThanATinyTreeHoldsIsAnError()
    {
        // SAXON-BUGS.md 156: the Java holds a node's depth in 16 bits and lets it wrap round,
        // so the tree is silently wrong: count(//*) is 32767 for this document, its string
        // value is empty, and copying it writes start tags with no end tags.
        var builder = _proc.NewDocumentBuilder();
        // 32,766 elements and the text in the innermost one, at depth 32,767, are the most that fit
        Assert.Equal(32767, builder.Build(new StringReader(Nested(32766))).Select(Steps.Descendant()).Count());
        var e = Assert.Throws<SaxonApiException>(() => builder.Build(new StringReader(Nested(32767))));
        Assert.Contains("32,767 levels deep", e.Message);
    }
}
