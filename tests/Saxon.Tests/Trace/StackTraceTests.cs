// New in the port: tests of the stack-trace diagnostics (StandardDiagnostics, LazyString,
// ContextStackIterator) that the reference answers (QueryReference, CommandLineReference)
// don't reach: the API's view of the context stack, and a lazy string's laziness.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Api;
using Sagain.Expr;
using Sagain.Lib;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Tests.Trace;

public class StackTraceTests
{
    private readonly Processor _proc = new(false);

    private sealed class ListLogger : Logger
    {
        public List<string> Lines { get; } = [];

        public override void Println(string message, int severity) => Lines.Add(message);
    }

    // The dynamic context of the error a stylesheet raises.
    private IXPathContext ErrorContext(string xsl)
    {
        var tr = _proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(xsl), "file:///s.xsl")).Load30();
        var e = Assert.Throws<SaxonApiException>(() => tr.CallTemplate(new QName("main")));
        var xpe = Assert.IsAssignableFrom<XPathException>(e.InnerException);
        return Assert.IsAssignableFrom<IXPathContext>(xpe.XPathContext);
    }

    [Fact]
    public void TheContextStackHoldsTheFunctionAndTemplateCalls()
    {
        var context = ErrorContext("""
            <xsl:stylesheet version="3.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform"
                xmlns:f="urn:f" xmlns:xs="http://www.w3.org/2001/XMLSchema">
              <xsl:template name="main">
                <xsl:call-template name="t"/>
                <end/>
              </xsl:template>
              <xsl:template name="t">
                <xsl:sequence select="1 + f:f(2)"/>
              </xsl:template>
              <xsl:function name="f:f" as="xs:integer">
                <xsl:param name="n" as="xs:integer"/>
                <xsl:sequence select="if ($n = 0) then error() else 1 + f:f($n - 1)"/>
              </xsl:function>
            </xsl:stylesheet>
            """);
        var frames = context.IterateStackFrames().ToList();
        var logger = new ListLogger();
        foreach (var frame in frames)
        {
            frame.Print(logger);
        }
        Assert.IsType<ContextStackFrame.CallingApplication>(frames[frames.Count - 1]);
        Assert.Equal(3, frames.OfType<ContextStackFrame.FunctionCall>().Count());
        Assert.All(frames.OfType<ContextStackFrame.FunctionCall>(), f => Assert.Equal("f:f", f.FunctionName!.DisplayName));
        Assert.Contains("  at xsl:call-template name=\"t\" (file:///s.xsl#4)", logger.Lines);
        Assert.Contains("  at f:f() (file:///s.xsl#8)", logger.Lines);
        Assert.Contains("  at f:f() (file:///s.xsl#12)", logger.Lines);
    }

    [Fact]
    public void TheErrorReporterWritesTheStackTrace()
    {
        var context = ErrorContext("""
            <xsl:stylesheet version="3.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
              <xsl:template name="main">
                <xsl:call-template name="t"/>
                <end/>
              </xsl:template>
              <xsl:template name="t">
                <xsl:sequence select="error()"/>
              </xsl:template>
            </xsl:stylesheet>
            """);
        var logger = new ListLogger();
        new StandardDiagnostics().LogStackTrace(context, logger, 1);
        Assert.Equal(["In template t on line 6 column 4 of s.xsl:", "     invoked by xsl:call-template at file:///s.xsl#3", "In template main on line 2 column 4 of s.xsl:"], logger.Lines);
        var none = new ListLogger();
        new StandardDiagnostics().LogStackTrace(context, none, 0);
        Assert.Empty(none.Lines);
        Assert.Equal(string.Join("\n", logger.Lines) + "\n", StandardDiagnostics.StackTrace(context));
    }

    [Fact]
    public void ALazyStringIsComputedOnceWhenFirstRead()
    {
        var calls = 0;
        var s = new LazyString(() => "abc" + ++calls);
        Assert.Equal(0, calls);
        Assert.Equal(1, s.Length);
        Assert.Equal(0, calls);
        Assert.Equal("abc1", s.StringValue);
        Assert.Equal("abc1", s.Head()!.StringValue);
        Assert.Null(s.ItemAt(1));
        Assert.Same(EmptySequence.Instance, s.Subsequence(1, 5));
        Assert.Equal("abc1", ((StringValue)s.Subsequence(0, 1)).StringValue);
        Assert.Equal(1, calls);
    }
}
