// New in the port: checks fn:transform against Saxon-HE's own Java.
// tools/reference/TransformReference.java runs each expression of TransformReference.inputs.txt
// through the Java's XPath and wrote what it gives to TransformReference.expected.txt (CI's Java
// job checks that file is still what the Java says). This runs the same expressions, with the
// same stylesheet, document and base URI, through the port's XPath API and expects the same
// answers, apart from the Java bugs the port doesn't keep (SAXON-BUGS.md), each named below.
//
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Saxon.Api;
using Saxon.Lib;

namespace Saxon.Tests.Functions;

public class TransformReferenceTests
{
    private const string Stylesheet =
        "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform' xmlns:xs='http://www.w3.org/2001/XMLSchema' xmlns:f='urn:f' exclude-result-prefixes='#all'>"
        + "<xsl:param name='p' select='0'/><xsl:param name='s' static='yes' select='\"no\"'/>"
        + "<xsl:mode name='m' visibility='public'/>"
        + "<xsl:template name='xsl:initial-template'><r p='{$p}'/><xsl:result-document href='two.xml'><two/></xsl:result-document></xsl:template>"
        + "<xsl:template match='/'><n><xsl:value-of select='count(//b)'/></n></xsl:template>"
        + "<xsl:template match='b'><b2><xsl:value-of select='.'/></b2></xsl:template>"
        + "<xsl:template match='/' mode='m'><m/></xsl:template>"
        + "<xsl:template name='named' visibility='public'><xsl:param name='q' select='0'/><q><xsl:value-of select='$q'/></q></xsl:template>"
        + "<xsl:template name='gci' visibility='public'><g><xsl:value-of select='. + 1'/></g></xsl:template>"
        + "<xsl:template name='stat' visibility='public'><s><xsl:value-of select='$s'/></s></xsl:template>"
        + "<xsl:template name='msg' visibility='public'><xsl:message>hello</xsl:message><done/></xsl:template>"
        + "<xsl:template name='boom' visibility='public'><xsl:value-of select='error(xs:QName(\"f:BOOM\"), \"boom\")'/></xsl:template>"
        + "<xsl:template name='eval' visibility='public'><e><xsl:evaluate xpath='\"2 + 2\"'/></e></xsl:template>"
        + "<xsl:function name='f:f' visibility='public'><xsl:param name='x'/><xsl:sequence select='$x * 2'/></xsl:function>"
        + "</xsl:stylesheet>";

    private const string Document = "<a><b>t</b><b>u</b></a>";

    // Where the port answers differently, and why: the port's answer, or a prefix of it ending
    // in "*" where only the start is compared (a parser's own message).
    private static readonly Dictionary<string, string> Differences = new()
    {
        // Bug 95: the Java names the option vendor-url when refusing a product-name.
        ["tr.productName"] = "!FOXT0001 No XSLT processor is available with xsl:product-name = OTHER",
        // Bug 96: the Java disables xsl:evaluate in the caller's configuration, for every later compilation.
        ["tr.evalAfter"] = "<e>4</e>",
        // Bug 97: the Java's error has no code.
        ["tr.noStylesheet"] = "!FOXT0002 One of the following transform options must be present: stylesheet-location | stylesheet-node | stylesheet-text | package-name | package-node | package-location",
        // The port's parser is System.Xml's, whose messages differ from Xerces's.
        ["tr.notWellFormed"] = "!FOXT0002 *",
    };

    private static List<string> RunAll(IEnumerable<string> lines)
    {
        var proc = new Processor(false);
        var doc = proc.NewDocumentBuilder().Build(new StreamSource(new StringReader(Document), null));
        var xp = proc.NewXPathCompiler();
        xp.BaseUri = new Uri("file:///base/q.xpath");
        xp.DeclareNamespace("map", "http://www.w3.org/2005/xpath-functions/map");
        xp.DeclareVariable(new QName("ss"));
        var output = new List<string>();
        foreach (var line in lines)
        {
            if (line.Length == 0)
            {
                continue;
            }
            var tab = line.IndexOf('\t', StringComparison.Ordinal);
            var name = line.Substring(0, tab);
            string result;
            try
            {
                var s = xp.Compile(line.Substring(tab + 1)).Load();
                s.SetVariable(new QName("ss"), new XdmAtomicValue(Stylesheet));
                s.ContextItem = doc;
                result = s.Evaluate().ToString();
            }
            catch (SaxonApiException e)
            {
                result = "!" + (e.ErrorCode is null ? "SaxonApiException" : e.ErrorCode.LocalName) + " " + e.Message;
            }
            catch (Exception e)
            {
                result = "!" + e.GetType().Name + " " + e.Message;
            }
            output.Add(name + ": " + result.Replace("\r\n", "\n").Replace("\n", "\\n"));
        }
        return output;
    }

    [Fact]
    public void FnTransformAnswersAsTheJavaDoes()
    {
        var dir = System.IO.Path.Combine(TestFiles.RepoRoot(), "tests", "Saxon.Tests", "Functions");
        var got = RunAll(File.ReadAllLines(System.IO.Path.Combine(dir, "TransformReference.inputs.txt")));
        var expected = File.ReadAllLines(System.IO.Path.Combine(dir, "TransformReference.expected.txt"));
        Assert.Equal(expected.Length, got.Count);
        var failures = new List<string>();
        for (var i = 0; i < expected.Length; i++)
        {
            var key = expected[i].Substring(0, expected[i].IndexOf(": ", StringComparison.Ordinal));
            var want = expected[i];
            if (Differences.TryGetValue(key, out var diff))
            {
                Assert.NotEqual(want, key + ": " + diff.TrimEnd('*'));
                want = key + ": " + diff;
            }
            var ok = want.EndsWith("*", StringComparison.Ordinal)
                ? got[i].StartsWith(want.TrimEnd('*'), StringComparison.Ordinal)
                : got[i] == want;
            if (!ok)
            {
                failures.Add("expected " + want + "\n     got " + got[i]);
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }
}
