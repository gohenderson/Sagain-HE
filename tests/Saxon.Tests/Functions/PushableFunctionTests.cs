// New in the port: tests of the functions that push their result (Java PushableFunction:
// concat, string-join, unparsed-text and xml-to-json) and of the outputters' string receivers
// (Java Outputter.getStringReceiver), each checked against the Java reference build.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Saxon.Api;
using Saxon.Event;
using Saxon.Expr;
using Saxon.Expr.Parser;
using Saxon.Functions;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Str;
using Saxon.Value;

namespace Saxon.Tests.Functions;

public sealed class PushableFunctionTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sagain-push-" + Guid.NewGuid().ToString("N"));

    public PushableFunctionTests()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, "text.txt"), "line one\nline two & <three>");
    }

    public void Dispose() => Directory.Delete(_dir, true);

    private const string Stylesheet = """
        <xsl:stylesheet version="3.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform" xmlns:xs="http://www.w3.org/2001/XMLSchema">
        <xsl:param name="a" select="'x'"/>
        <xsl:param name="b" select="'y'"/>
        <xsl:param name="seq" select="('p','q','r')"/>
        <xsl:param name="file" select="'text.txt'"/>
        <xsl:template name="xsl:initial-template">
        <out>
        <one><xsl:sequence select="concat($a, $b)"/></one>
        <two><xsl:sequence select="1, string-join($seq, '-'), 2"/></two>
        <three><xsl:sequence select="1"/><xsl:value-of select="string-join($seq, '-')"/></three>
        <four><xsl:sequence select="xml-to-json(parse-xml('&lt;map xmlns=&quot;http://www.w3.org/2005/xpath-functions&quot;>&lt;string key=&quot;k&quot;>v/w&lt;/string>&lt;/map>'))"/></four>
        <five><xsl:sequence select="unparsed-text($file)"/></five>
        <six><xsl:variable name="v" as="xs:string*"><xsl:sequence select="concat($a, $b)"/><xsl:sequence select="string-join($seq)"/></xsl:variable><xsl:value-of select="count($v), $v" separator="|"/></six>
        <seven><xsl:sequence select="string-join((), '-'), concat($a, ''), 3"/></seven>
        </out>
        </xsl:template>
        </xsl:stylesheet>
        """;

    // What the Java reference build's net.sf.saxon.Transform -it writes for the stylesheet, with
    // stableUnparsedText false (the default) and true.
    private const string Expected =
        "<out xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"><one>xy</one><two>1 p-q-r 2</two><three>1p-q-r</three>"
        + "<four>{\"k\":\"v\\/w\"}</four><five>line one\nline two &amp; &lt;three&gt;</five>"
        + "<six>2|xy|pqr</six><seven> x 3</seven></out>";

    private string Transform(string xsl, bool stableUnparsedText)
    {
        var processor = new Processor(false);
        processor.SetConfigurationProperty(Saxon.Lib.Feature.StableUnparsedText, stableUnparsedText);
        var baseUri = new Uri(Path.Combine(_dir, "t.xsl")).AbsoluteUri;
        var exec = processor.NewXsltCompiler().Compile(new StreamSource(new StringReader(xsl), baseUri));
        var t = exec.Load30();
        var sw = new StringWriter();
        var serializer = t.NewSerializer(sw);
        serializer.SetOutputProperty(Serializer.Property.OmitXmlDeclaration, "yes");
        t.CallTemplate(null, serializer);
        return sw.ToString();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PushedFunctionsWriteWhatTheJavaWrites(bool stableUnparsedText)
    {
        // Java PushableFunction.process on Concat31, StringJoin, UnparsedText and XMLToJsonFn,
        // ComplexContentOutputter's string receiver (with the space after an atomic value) and
        // ValueOf's TextNodeOutputStreamer (no space: the string is a text node).
        Assert.Equal(Expected, Transform(Stylesheet, stableUnparsedText));
    }

    [Fact]
    public void APushedUnparsedTextThatCantBeReadFails()
    {
        // As on the Java: FOUT1170 for a resource that doesn't exist, with the encoding given.
        var xsl = Stylesheet.Replace("unparsed-text($file)", "unparsed-text('missing.txt', 'utf-8')", StringComparison.Ordinal);
        var e = Assert.ThrowsAny<SaxonApiException>(() => Transform(xsl, false));
        Assert.Equal("FOUT1170", e.ErrorCode?.LocalName);
    }

    // An outputter that counts the string receivers asked for, and otherwise passes everything on.
    private sealed class CountingOutputter(IOutputter next) : ProxyOutputter(next)
    {
        public int StringReceivers { get; private set; }

        public override IUniStringConsumer GetStringReceiver(bool asTextNode, ILocation loc)
        {
            StringReceivers++;
            return base.GetStringReceiver(asTextNode, loc);
        }
    }

    [Fact]
    public void ACallOnAPushableFunctionIsPushedThroughAStringReceiver()
    {
        // Java SystemFunctionCallElaborator.elaborateForPush: the function's process method.
        var config = new Configuration();
        var rsc = new RetainedStaticContext(config);
        var call = (SystemFunctionCall)SystemFunction.MakeCall("string-join", rsc,
            Literal.MakeLiteral(SequenceExtent.MakeSequenceExtent<IItem>([new StringValue("a"), new StringValue("b")])),
            new StringLiteral(","));
        var context = new Controller(config).NewXPathContext();
        var collector = new SequenceCollector(config.MakePipelineConfiguration());
        var counter = new CountingOutputter(new ComplexContentOutputter(collector));
        counter.Open();
        Assert.Null(call.MakeElaborator().ElaborateForPush()(counter, context));
        counter.Close();
        Assert.Equal(1, counter.StringReceivers);
        var result = Assert.IsType<StringValue>(Assert.Single(collector.List), false);
        Assert.Equal("a,b", result.StringValue);
    }

    [Fact]
    public void AStringReceiverAtTheTopLevelBuffersTheString()
    {
        // Java AbstractOutputter.getStringReceiver: a string item, or a text node for asTextNode.
        var config = new Configuration();
        foreach (var asTextNode in new[] { false, true })
        {
            var collector = new SequenceCollector(config.MakePipelineConfiguration());
            var cco = new ComplexContentOutputter(collector);
            cco.Open();
            var receiver = cco.GetStringReceiver(asTextNode, Loc.None);
            receiver.Open();
            receiver.Accept(StringView.Of("ab")).Accept(StringView.Of("cd"));
            Assert.Empty(collector.List);
            receiver.Close();
            cco.Close();
            var item = Assert.Single(collector.List);
            Assert.Equal("abcd", item.StringValue);
            if (asTextNode)
            {
                Assert.Equal(Saxon.Type.SaxonType.Text, Assert.IsAssignableFrom<INodeInfo>(item).NodeKind);
            }
            else
            {
                Assert.IsType<StringValue>(item, false);
            }
        }
    }

    [Fact]
    public void StringConsumersCollectTheirFragments()
    {
        // Java StringValue.Builder and UnicodeBuilder as UniStringConsumers.
        var builder = new StringValue.Builder();
        builder.Open();
        builder.Accept(StringView.Of("x")).Accept(StringView.Of("yz"));
        builder.Close();
        Assert.Equal("xyz", builder.StringValue.ToString());
        IUniStringConsumer ub = new UnicodeBuilder();
        ub.Open();
        ub.Accept(StringView.Of("1")).Accept(StringView.Of("2"));
        ub.Close();
        Assert.Equal("12", ub.ToString());
    }
}
