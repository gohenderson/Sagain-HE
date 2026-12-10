// New in the port: tests of collection() and uri-collection() that FunctionReferenceTests
// can't make: collections registered with the processor, a collection finder, the default
// collection, XPath with no stylesheet, and xsl:strip-space. The xsl:strip-space answers were
// checked against the Java (s9api, the same stylesheets on FunctionReference/coll).
//
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Saxon.Api;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Resource;
using Saxon.Sxpath;
using Saxon.Trans;
using Saxon.Value;
using IResource = Saxon.Lib.IResource;

namespace Saxon.Tests.Functions;

public class CollectionTests
{
    private static readonly string BaseUri = new Uri(System.IO.Path.Combine(TestFiles.RepoRoot(),
        "tests", "Saxon.Tests", "Functions", "FunctionReference", "x.xsl")).AbsoluteUri;

    private static string Transform(Processor proc, string body, string strip = "") =>
        proc.NewXsltCompiler().Compile(new StreamSource(new StringReader(
                "<xsl:stylesheet xmlns:xsl='http://www.w3.org/1999/XSL/Transform' version='3.0'>" + strip
                + "<xsl:template name='xsl:initial-template'><xsl:sequence select=\"" + body + "\"/></xsl:template></xsl:stylesheet>"),
                BaseUri))
            .Load30().CallTemplate(null).ToString().Replace("\r\n", "\n").Replace("\n", "\\n");

    private static ExplicitCollection Explicit(Configuration config, string uri, params string[] values) =>
        new(config, uri, values.Select((v, i) =>
            (IResource)new SuppliedItemResource(() => new StringValue(v), uri + "/" + i)).ToList());

    [Fact]
    public void StripSpaceAppliesToCollectionDocuments()
    {
        var proc = new Processor(false);
        Assert.Equal("\"<b><c/></b>\"\\n\"<b><c/></b>\"\\n\"<a>1</a>\"\\ntrue()\\ntrue()",
            Transform(proc,
                "collection('coll/d?select=b.xml')!serialize(.), collection('coll/z.zip?select=b.xml')!serialize(.),"
                + " collection('coll/catalog.xml')[1]!serialize(.),"
                + " let $c := collection('coll/d?select=b.xml;stable=yes')"
                + " return ($c is collection('coll/d?select=b.xml;stable=yes'), $c is doc('coll/d/b.xml'))",
                "<xsl:strip-space elements='*'/>"));
        Assert.Equal("\"<b> <c/> </b>\"\\n\"<b> <c/> </b>\"",
            Transform(proc, "collection('coll/d?select=b.xml;strip-space=yes')!serialize(.), collection('coll/d?select=b.xml')!serialize(.)",
                "<xsl:strip-space elements='c'/>"));
    }

    [Fact]
    public void RegisteredCollectionsComeFirst()
    {
        var proc = new Processor(false);
        var config = proc.UnderlyingConfiguration;
        proc.RegisterCollection("http://example.com/c", Explicit(config, "http://example.com/c", "x", "y"));
        Assert.Equal("x y", Transform(proc, "string-join(collection('http://example.com/c'), ' ')"));
        Assert.Equal("http://example.com/c/0 http://example.com/c/1", Transform(proc, "string-join(uri-collection('http://example.com/c'), ' ')"));
        config.DefaultCollection = "http://example.com/c";
        Assert.Equal("x y", Transform(proc, "string-join(collection(), ' ')"));
        Assert.Equal("x y", Transform(proc, "string-join(collection(()), ' ')"));
        Assert.Equal("http://example.com/c/0 http://example.com/c/1", Transform(proc, "string-join(uri-collection(), ' ')"));
        config.RegisterCollection("http://example.com/c", null);
        Assert.Throws<SaxonApiException>(() => Transform(proc, "collection()"));
    }

    [Fact]
    public void AFinderFindsTheRest()
    {
        var proc = new Processor(false);
        var config = proc.UnderlyingConfiguration;
        var asked = new List<string>();
        config.CollectionFinder = (context, uri) =>
        {
            asked.Add(uri);
            return uri.EndsWith("/none", StringComparison.Ordinal) ? null : Explicit(config, uri, "z");
        };
        Assert.Equal("z", Transform(proc, "string(collection('http://example.com/f'))"));
        // No collection: collection() is empty, uri-collection() is an error.
        Assert.Equal("", Transform(proc, "collection('http://example.com/none')"));
        var e = Assert.Throws<SaxonApiException>(() => Transform(proc, "uri-collection('http://example.com/none')"));
        Assert.Equal("FODC0002", e.ErrorCode?.LocalName);
        Assert.Equal(["http://example.com/f", "http://example.com/none", "http://example.com/none"], asked);
    }

    [Fact]
    public void CollectionsWorkInXPath()
    {
        var evaluator = new XPathEvaluator(new Configuration());
        evaluator.StaticContext.BaseUri = BaseUri;
        var xpe = evaluator.CreateExpression("count(collection('coll/d')), count(uri-collection('coll/d'))");
        var got = xpe.Evaluate(xpe.CreateDynamicContext(null)).Select(i => i.StringValue).ToList();
        Assert.Equal(["4", "4"], got);
    }

    [Fact]
    public void RelativeUriWithNoBaseIsAnError()
    {
        var e = Assert.Throws<XPathException>(() =>
            Saxon.Functions.CollectionFn.GetAbsoluteCollectionUri(null, "x", new XPathEvaluator(new Configuration()).CreateExpression("1").CreateDynamicContext(null).XPathContextObject));
        Assert.Equal("FODC0002", e.ErrorCodeQName?.LocalPart);
    }
}
