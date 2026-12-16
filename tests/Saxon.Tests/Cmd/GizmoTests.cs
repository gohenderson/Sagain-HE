// New in the port: tests of Gizmo (net.sf.saxon.Gizmo and net.sf.saxon.gizmo), checked against
// the Java reference build (GizmoReference/README.md).
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Gizmo;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Linked;

namespace Sagain.Tests.Cmd;

public sealed class GizmoTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sagain-gizmo-" + Guid.NewGuid().ToString("N"));

    public GizmoTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, true);

    private static string Reference(string name) =>
        File.ReadAllText(Path.Combine(TestFiles.RepoRoot(), "tests", "Sagain.Tests", "Cmd", "GizmoReference", name));

    private static string Lines(string text) => text.Replace("\r\n", "\n");

    // Writes a file in the test's directory and returns its path.
    private string Write(string name, string content)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, content);
        return path;
    }

    // Runs a script with -s and -q, as "sagain gizmo" does, and returns the exit code and output.
    private (int Code, string Output) Run(string source, string script)
    {
        var sw = new StringWriter();
        try
        {
            _ = new Sagain.Cmd.Gizmo(["-s:" + source, "-q:" + Write("script.txt", script)], sw);
            return (0, Lines(sw.ToString()));
        }
        catch (Sagain.CommandExitException e)
        {
            return (e.Code, Lines(sw.ToString()));
        }
    }

    private static Sagain.Cmd.Gizmo WithDocument(string xml)
    {
        var gizmo = new Sagain.Cmd.Gizmo();
        var options = new ParseOptions().WithModel(TreeModel.LinkedTree);
        gizmo.CurrentDoc = (DocumentImpl)gizmo.Configuration
            .BuildDocumentTree(new StreamSource(new StringReader(xml), null), options).RootNode;
        return gizmo;
    }

    [Fact]
    public void AScriptGivesWhatTheJavaGives()
    {
        // Every command but call, load, schema and validate (below), on GizmoReference/doc.xml.
        var dir = _dir.Replace('\\', '/');
        var doc = Write("doc.xml", Reference("doc.xml"));
        Write("style.xsl", Reference("style.xsl"));
        // doc() takes a URI, which a Windows path with a drive letter isn't.
        var script = Reference("script.txt")
            .Replace("doc(\"/tmp/gz/out.xml\")", "doc(\"" + new Uri(Path.Combine(_dir, "out.xml")).AbsoluteUri + "\")")
            .Replace("/tmp/gz", dir);
        var expected = Lines(Reference("expected.txt")).Replace("/tmp/gz/out.xml", Path.Combine(_dir, "out.xml"));
        var (code, output) = Run(doc, script);
        Assert.Equal(expected, output);
        Assert.Equal(0, code);
    }

    // Saxon bug (SAXON-BUGS.md, 153): the Java's message is the text of its own code,
    // "Unknown command " + cmd + ".
    [Fact]
    public void AnUnknownCommandInAScriptIsNamedAndEndsGizmo()
    {
        var doc = Write("doc.xml", "<r/>");
        var (code, output) = Run(doc, "show 1\nbogus\nshow 2\n");
        Assert.Equal(2, code);
        Assert.Equal("Saxon Gizmo 13.1\n1\nno_error_code: Unknown command bogus\n", output);
        var gizmo = new Sagain.Cmd.Gizmo();
        Assert.Equal("Unknown command bogus", Assert.Throws<XPathException>(() => gizmo.ExecuteTestCommand("bogus x")).Message);
    }

    [Theory]
    [InlineData("schema foo.xsd")]
    [InlineData("validate")]
    public void SchemaCommandsFailInSaxonHE(string command)
    {
        // As on the Java's Saxon-HE: the message, and exit code 2.
        var doc = Write("doc.xml", "<r/>");
        var (code, output) = Run(doc, command + "\n");
        Assert.Equal(2, code);
        Assert.Equal("Saxon Gizmo 13.1\nno_error_code: Schema processing is not supported in this Saxon configuration\n", output);
    }

    [Fact]
    public void AMissingSourceEndsGizmo()
    {
        var (code, _) = Run(Path.Combine(_dir, "missing.xml"), "show 1\n");
        Assert.Equal(2, code);
    }

    // Saxon bug (SAXON-BUGS.md, 154): the Java removes the attribute and then asks for its
    // parent, which it no longer has, so replacing an attribute fails with a NullPointerException.
    [Fact]
    public void AnAttributeCanBeReplaced()
    {
        var gizmo = WithDocument("<r a='1'><b x='2'/></r>");
        gizmo.ExecuteTestCommand("replace //@a with attribute z {'9'}");
        gizmo.ExecuteTestCommand("replace //@x with ()");
        Assert.Equal("<r z=\"9\">\n   <b/>\n</r>\n\n", Lines(gizmo.ExecuteTestCommand("show /")));
        var e = Assert.Throws<XPathException>(() => gizmo.ExecuteTestCommand("replace //@z with 'text'"));
        Assert.Equal("Replacement for an attribute must be an attribute", e.Message);
    }

    [Fact]
    public void ACalledScriptRunsItsCommands()
    {
        var gizmo = WithDocument("<r><a/></r>");
        var script = Write("called.txt", "rename //a as 'b'\nshow /\n");
        Assert.Equal("<r>\n   <b/>\n</r>\n\n", Lines(gizmo.ExecuteTestCommand("call " + script)));
        var e = Assert.Throws<XPathException>(() => gizmo.ExecuteTestCommand("call " + Path.Combine(_dir, "none.txt")));
        Assert.StartsWith("Script not found: ", e.Message, StringComparison.Ordinal);
    }

    // Saxon bug (SAXON-BUGS.md, 152): the Java's DefaultTalker() leaves its input and output
    // null, so exchange fails with a NullPointerException.
    [Fact]
    public void TheDefaultTalkerTalksOnTheConsole()
    {
        var oldIn = Console.In;
        var oldOut = Console.Out;
        var sw = new StringWriter();
        try
        {
            Console.SetIn(new StringReader("  yes  \n"));
            Console.SetOut(sw);
            var talker = new DefaultTalker();
            Assert.Equal("yes", talker.Exchange("Question?"));
            Assert.Equal("", talker.Exchange(null));
        }
        finally
        {
            Console.SetIn(oldIn);
            Console.SetOut(oldOut);
        }
        Assert.Equal("Question?" + Environment.NewLine, sw.ToString());
    }

    [Fact]
    public void CompletionOffersKeywordsAndNames()
    {
        // Java JLine2Talker.XPathCompleter: the words that start with the one before the cursor.
        // A space counts as part of the word, as in the Java, so a name completes only after a
        // delimiter such as '/', or as the whole line.
        var completer = new ConsoleTalker.XPathCompleter(["@id", "ancestor::", "ancestor-or-self::", "child::", "item"]);
        var candidates = new List<string>();
        Assert.Equal(6, completer.Complete("show /anc", 9, candidates));
        Assert.Equal(["ancestor-or-self::", "ancestor::"], candidates);
        candidates.Clear();
        Assert.Equal(-1, completer.Complete("show zz", 7, candidates));
        Assert.Empty(candidates);
        candidates.Clear();
        Assert.Equal(7, completer.Complete("show a/@", 8, candidates));
        Assert.Equal(["@id"], candidates);
    }

    [Fact]
    public void CompletionAfterLoadOffersFileNames()
    {
        // Java JLine2Talker.XPathCompleter with JLine's FileNameCompleter.
        Write("doc1.xml", "<a/>");
        Write("doc2.xml", "<a/>");
        Directory.CreateDirectory(Path.Combine(_dir, "sub"));
        var completer = new ConsoleTalker.XPathCompleter([]);
        var sep = Path.DirectorySeparatorChar;
        var candidates = new List<string>();
        var buffer = "load " + _dir + sep + "doc";
        Assert.Equal(buffer.LastIndexOf(sep) + 1, completer.Complete(buffer, buffer.Length, candidates));
        Assert.Equal(["doc1.xml ", "doc2.xml "], candidates);
        candidates.Clear();
        buffer = "load " + _dir + sep + "su";
        completer.Complete(buffer, buffer.Length, candidates);
        Assert.Equal(["sub" + sep], candidates);
    }
}
