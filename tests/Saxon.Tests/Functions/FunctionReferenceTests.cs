// New in the port: checks fn:path, stream-available, saxon:doc and saxon:map-untyped-contains
// against Saxon-HE's own Java. tools/reference/FunctionReference.java evaluates each expression
// of FunctionReference.inputs.txt in an XSLT stylesheet with the Java and wrote what it gives to
// FunctionReference.expected.txt (CI's Java job checks that file is still what the Java says).
// This evaluates the same expressions, in the same stylesheet with the same base URI, in the
// port and expects the same answers, apart from the Java bugs the port doesn't keep
// (SAXON-BUGS.md) and the differences named below.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Api;
using Sagain.Lib;

namespace Sagain.Tests.Functions;

public class FunctionReferenceTests
{
    // Where the port answers differently, and why: the port's answer, or a prefix of it ending
    // in "*" where only the start is compared.
    private static readonly Dictionary<string, string> Differences = new()
    {
        // Bug 98: the Java fails with a NullPointerException for an empty sequence.
        ["sa.empty"] = "false",
        // Bug 99: the Java fails with a NullPointerException for an empty sequence of maps.
        ["muc.noMaps"] = "false",
        // Bug 100: the Java keeps the key types of the first map it sees, so 1 isn't found in the second.
        ["muc.loop"] = "false()\\ntrue()",
        // The port's parser is System.Xml's, whose messages differ from Xerces's.
        ["coll.badParse"] = "!SXXP0003 collection(): failed to parse XML file DIR/coll/e/bad.xml: *",
        ["coll.badParseFail"] = "!SXXP0003 collection(): failed to parse XML file DIR/coll/e/bad.xml: *",
        ["coll.badOnError"] = "!SXXP0003 collection(): failed to parse XML file DIR/coll/e/bad.xml: *",
        ["coll.notXml"] = "!SXXP0003 *",
        // System.Xml has no XInclude, so the port refuses xinclude=yes (as SaxonCS does).
        ["coll.xinclude"] = "!SaxonApiException XInclude is not supported by this port's XML parser",
        // Bug 101: the Java fails with a NullPointerException for content of a media type with
        // no resource factory (here PNG); the port reads it as binary.
        ["coll.unknownType"] = "\"xs:base64Binary(\"\"cGxhaW4K\"\")\"\\n\"xs:base64Binary(\"\"iVBORw0KGgoAAAANSUhEUg==\"\")\"",
        // Bug 102: the Java skips every other entry of a ZIP file in uri-collection().
        ["coll.zipUris"] = "\"jar:DIR/coll/z.zip!/a.xml\"\\n\"jar:DIR/coll/z.zip!/b.xml\"\\n\"jar:DIR/coll/z.zip!/t.txt\"\\n\"jar:DIR/coll/z.zip!/j.json\"\\n\"jar:DIR/coll/z.zip!/sub/s.xml\"\\n\"jar:DIR/coll/z.zip!/big.xml\"",
        ["coll.zipUrisSelect"] = "\"jar:DIR/coll/z.zip!/a.xml\"\\n\"jar:DIR/coll/z.zip!/b.xml\"\\n\"jar:DIR/coll/z.zip!/sub/s.xml\"\\n\"jar:DIR/coll/z.zip!/big.xml\"",
        ["coll.zipDescriptorUris"] = "\"jar:DIR/coll/dd.zip!/p.xml\"\\n\"jar:DIR/coll/dd.zip!/q.txt\"",
        ["coll.jarNestedUris"] = "\"jar:DIR/coll/n.zip!/inner.zip!/i.xml\"\\n\"jar:DIR/coll/n.zip!/inner.zip!/j.txt\"",
        ["coll.zip64Uris"] = "\"jar:DIR/coll/z64.zip!/x.xml\"\\n\"jar:DIR/coll/z64.zip!/y.txt\"",
        // Bug 103: the Java's IllegalArgumentException escapes; the port raises FODC0002.
        ["coll.fileAuthority"] = "!FODC0002 URI has an authority component",
        ["coll.fileOpaque"] = "!FODC0002 URI is not hierarchical",
        ["coll.fileFragment"] = "!FODC0002 URI has a fragment component",
    };

    // The Java's reporters print nothing for these tests either.
    private static string Stylesheet(string expr) =>
        "<xsl:stylesheet version='3.0' xmlns:xsl='http://www.w3.org/1999/XSL/Transform'"
        + " xmlns:xs='http://www.w3.org/2001/XMLSchema' xmlns:saxon='http://saxon.sf.net/'"
        + " xmlns:map='http://www.w3.org/2005/xpath-functions/map' exclude-result-prefixes='#all'>"
        + "<xsl:template name='xsl:initial-template'><xsl:sequence select=\""
        + expr.Replace("&", "&amp;").Replace("<", "&lt;").Replace("\"", "&quot;") + "\"/></xsl:template>"
        + "</xsl:stylesheet>";

    private static List<string> RunAll(IEnumerable<string> lines, string dir)
    {
        var proc = new Processor(false);
        var baseUri = new Uri(System.IO.Path.Combine(dir, "FunctionReference", "x.xsl")).AbsoluteUri;
        var dirUri = baseUri.Substring(0, baseUri.Length - "x.xsl".Length);
        var output = new List<string>();
        foreach (var line in lines)
        {
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
            {
                continue;
            }
            var tab = line.IndexOf('\t');
            var name = line.Substring(0, tab);
            string result;
            try
            {
                var comp = proc.NewXsltCompiler();
                comp.ErrorReporter = _ => { };
                var exec = comp.Compile(new StreamSource(new StringReader(Stylesheet(line.Substring(tab + 1))), baseUri));
                var t = exec.Load30();
                t.ErrorReporter = _ => { };
                result = t.CallTemplate(null).ToString();
            }
            catch (SaxonApiException e)
            {
                result = "!" + (e.ErrorCode is null ? "SaxonApiException" : e.ErrorCode.LocalName) + " " + e.Message;
            }
            catch (Exception e)
            {
                result = "!" + e.GetType().Name + " " + e.Message;
            }
            result = result.Replace(dirUri.Replace("file:///", "file:/"), "DIR/").Replace(dirUri, "DIR/");
            output.Add(name + ": " + result.Replace("\r\n", "\n").Replace("\n", "\\n"));
        }
        return output;
    }

    [Fact]
    public void FunctionsAnswerAsTheJavaDoes()
    {
        var dir = System.IO.Path.Combine(TestFiles.RepoRoot(), "tests", "Saxon.Tests", "Functions");
        var got = RunAll(File.ReadAllLines(System.IO.Path.Combine(dir, "FunctionReference.inputs.txt")), dir);
        var expected = File.ReadAllLines(System.IO.Path.Combine(dir, "FunctionReference.expected.txt"));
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
