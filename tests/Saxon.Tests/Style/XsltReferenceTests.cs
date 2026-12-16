// New in the port: checks the stylesheet compiler and XsltController against Saxon-HE's own Java.
// tools/reference/XsltReference.java compiled and ran each stylesheet in XsltReference.inputs.txt
// with Saxon's Java classes and wrote what each gave to XsltReference.expected.txt (CI's Java
// job checks that file is still what the Java says). This does the same on the port and expects
// the same answers, except where SAXON-BUGS.md records a Java bug the port doesn't keep. Keep the
// two in step: the format of the inputs is described in XsltReference.java.
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Sagain.Api;
using Sagain.Expr.Instruct;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Serialize;
using Sagain.Str;
using Sagain.Style;
using Sagain.Trans;
using Sagain.Value;
using ResourceRequest = Sagain.Lib.ResourceRequest;

namespace Sagain.Tests.Style;

public class XsltReferenceTests
{
    private static readonly Configuration Config = new() { ResourceResolver = new InputResolver() };

    // An input document for xsl:source-document and doc(), served from memory so that the
    // stylesheets need no files: file:///reference/in/a.xml. XsltReference.java has the same.
    private const string InputA = "<doc>\n  <a n=\"1\">x</a>\n  <a n=\"2\">y</a>\n</doc>";

    private sealed class InputResolver : IResourceResolver
    {
        public Source? Resolve(ResourceRequest request) =>
            request.Uri is not null && System.Text.RegularExpressions.Regex.IsMatch(request.Uri, "^file:/+reference/in/a\\.xml$")
                ? new StreamSource(new StringReader(InputA), request.Uri)
                : null;
    }

    private static string Esc(string s) =>
        s.Replace("\\", "\\\\").Replace("\n", "\\n").Replace("\r", "\\r").Replace("\t", "\\t");

    private static string Err(string? code, string message) => "!" + (code ?? "") + " " + message;

    // Remembers the first error reported.
    private sealed class FirstError : IErrorReporter
    {
        public string? Code { get; private set; }

        public string? Message { get; private set; }

        public void Report(IXmlProcessingError processingError)
        {
            if (!processingError.IsWarning && Message is null)
            {
                Code = processingError.ErrorCode?.LocalPart;
                Message = processingError.Message;
            }
        }
    }

    private sealed class SecondaryResults : IResultDocumentResolver
    {
        public List<(string Uri, StringWriter Writer)> Results { get; } = [];

        public Event.IReceiver Resolve(Expr.IXPathContext context, string href, string? baseUri, SerializationProperties properties)
        {
            var uri = StandardResultDocumentResolver.ResolveUri(href, baseUri);
            var writer = new StringWriter();
            Results.Add((uri, writer));
            var receiver = Config.SerializerFactory.GetReceiver(new UnicodeWriterToWriter(writer), properties,
                context.Controller!.MakePipelineConfiguration());
            receiver.SystemId = uri;
            return receiver;
        }
    }

    private static string Run(string xsl, string? docText, List<string> libs)
    {
        var first = new FirstError();
        try
        {
            var info = new CompilerInfo(Config) { ErrorReporter = first };
            for (var i = 0; i < libs.Count; i++)
            {
                var lib = new Compilation(Config, info).CompilePackage(
                    new StreamSource(new StringReader(libs[i]), "file:///reference/lib" + i + ".xsl")).StylesheetPackage;
                info.PackageLibrary.AddPackage(lib);
            }
            var pss = Compilation.CompileSingletonPackage(Config, info,
                new StreamSource(new StringReader(xsl), "file:///reference/s.xsl"));
            var controller = pss.NewController();
            controller.MessageHandler = _ => { };
            // Secondary results (xsl:result-document) are kept in memory and shown after the
            // principal result.
            controller.BaseOutputUri = "file:///reference/out/principal.xml";
            var secondary = new SecondaryResults();
            controller.ResultDocumentResolver = secondary;
            var parameters = new GlobalParameterSet();
            parameters.Put(new StructuredQName("", NamespaceUri.Null, "p"), Int64Value.MakeIntegerValue(42));
            INodeInfo? doc = null;
            if (docText is not null)
            {
                doc = controller.MakeSourceTree(new StreamSource(new StringReader(docText), "file:///reference/d.xml"));
                controller.SetGlobalContextItem(doc);
            }
            controller.InitializeController(parameters);
            var sw = new StringWriter();
            var output = Config.SerializerFactory.GetReceiver(new UnicodeWriterToWriter(sw),
                pss.DeclaredSerializationProperties, controller.MakePipelineConfiguration());
            if (doc is not null)
            {
                controller.ApplyTemplates(doc, output);
            }
            else
            {
                controller.CallTemplate(new StructuredQName("xsl", NamespaceUri.Xslt, "initial-template"), output);
            }
            var result = new StringBuilder(sw.ToString());
            foreach (var (uri, writer) in secondary.Results)
            {
                result.Append("\n[").Append(uri).Append("]\n").Append(writer);
            }
            return result.ToString().Replace("\r", "");
        }
        catch (XPathException e)
        {
            return first.Message is not null ? Err(first.Code, first.Message) : Err(e.ErrorCodeQName?.LocalPart, e.Message);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // The Java says "!other" for anything else; the port's detail shows in the mismatch.
            return "!other " + e.GetType().Name + ": " + e.Message;
        }
    }

    private static IEnumerable<string> RunAll(IEnumerable<string> lines)
    {
        string? doc = null;
        var libs = new List<string>();
        foreach (var line in lines)
        {
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
            {
                continue;
            }
            if (line.StartsWith("doc\t", StringComparison.Ordinal))
            {
                doc = line.Substring(4).Replace("\\n", "\n");
                continue;
            }
            if (line == "nodoc")
            {
                doc = null;
                continue;
            }
            if (line.StartsWith("lib\t", StringComparison.Ordinal))
            {
                libs.Add(line.Substring(4).Replace("\\n", "\n"));
                continue;
            }
            if (line == "nolib")
            {
                libs.Clear();
                continue;
            }
            yield return Esc(line) + "\t" + Esc(Run(line.Replace("\\n", "\n"), doc, libs));
        }
    }

    // SAXON-BUGS.md 79: the Java's XTSE0530 message shows the priority field (still 0.0), not
    // the attribute value that was wrong; the port shows the value. And 82, 84 and 85, below.
    private static string Corrected(string javaLine) =>
        javaLine.EndsWith("!XTSE0530 Invalid numeric value for priority (0.0)", StringComparison.Ordinal)
        && javaLine.IndexOf("priority=\"x\"", StringComparison.Ordinal) >= 0
            ? javaLine.Replace("(0.0)", "(x)")
            : javaLine.EndsWith("\t!other", StringComparison.Ordinal)
              && javaLine.IndexOf("<xsl:character-map name=\"c\"><xsl:sequence", StringComparison.Ordinal) >= 0
                // SAXON-BUGS.md 82: the Java casts the xsl:sequence child to XSLOutputCharacter and
                // fails; the port reports it as validation does.
                ? javaLine.Substring(0, javaLine.Length - "!other".Length)
                  + "!XTSE0010 Only xsl:output-character is allowed within xsl:character-map"
                // SAXON-BUGS.md 84: the Java reports text in xsl:merge with the error code XXXX
                : javaLine.EndsWith("\t!XXXX No character data is allowed within xsl:merge", StringComparison.Ordinal)
                    ? javaLine.Replace("\t!XXXX ", "\t!XTSE0010 ")
                    // SAXON-BUGS.md 85: after reporting component="*" with a name that isn't a
                    // wildcard, the Java fails making a message for a component of kind -1
                    : javaLine.EndsWith("\t!other", StringComparison.Ordinal)
                      && javaLine.IndexOf("component=\"*\" names=\"l:v\"", StringComparison.Ordinal) >= 0
                        ? javaLine.Substring(0, javaLine.Length - "!other".Length)
                          + (javaLine.IndexOf("xsl:accept", StringComparison.Ordinal) >= 0 ? "!XTSE3032" : "!XTSE3022")
                          + " When component='*' is specified, all names must be wildcards"
                        : javaLine;

    [Fact]
    public void ThePortAnswersAsTheJavaDoes()
    {
        var dir = Path.Combine(TestFiles.RepoRoot(), "tests/Saxon.Tests/Style");
        var expected = File.ReadAllLines(Path.Combine(dir, "XsltReference.expected.txt"), Encoding.UTF8);
        var inputs = File.ReadAllLines(Path.Combine(dir, "XsltReference.inputs.txt"), Encoding.UTF8);
        var actual = RunAll(inputs).ToList();
        var mismatches = new List<string>();
        var count = 0;
        for (var i = 0; i < Math.Max(expected.Length, actual.Count); i++)
        {
            var e = i < expected.Length ? Corrected(expected[i]) : "(nothing)";
            var a = i < actual.Count ? actual[i] : "(nothing)";
            if (e != a)
            {
                count++;
                if (mismatches.Count < 60)
                {
                    mismatches.Add($"line {i + 1}\n  Java: {e}\n  port: {a}");
                }
            }
        }
        Assert.True(count == 0, $"{count} differences from the Java:\n" + string.Join("\n", mismatches));
    }
}
