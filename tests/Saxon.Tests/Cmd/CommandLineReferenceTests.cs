// New in the port: checks the command line against Saxon-HE's own Java.
// tools/reference/CommandLineReference.java ran each command of CommandLineReference.inputs.txt
// (net.sf.saxon.Transform or net.sf.saxon.Query, in a JVM of its own, in the directory
// CommandLineReference) and wrote its exit code, standard output, standard error and output file
// to CommandLineReference.expected.txt (CI's Java job checks that file is still what the Java
// says). This runs the same commands in the port, in this process, and expects the same, apart
// from the Java bugs the port doesn't keep (SAXON-BUGS.md) and the differences named below.
//
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Saxon.Cmd;

namespace Saxon.Tests.Cmd;

// The commands resolve file names against the current directory, which this changes: so these
// tests run on their own, after the others.
[CollectionDefinition(nameof(CurrentDirectoryTests), DisableParallelization = true)]
public class CurrentDirectoryTests
{
}

[Collection(nameof(CurrentDirectoryTests))]
public class CommandLineReferenceTests
{
    // Where the port answers differently, and why: the port's answer, or a prefix of it ending
    // in "*" where only the start is compared.
    private static readonly Dictionary<string, string> Differences = new()
    {
        // Bug 105: the Java's Transform catches its own exit (CommandExitException) as an
        // unexpected exception, so it prints the stack trace and reports the message again as a
        // fatal error; the port reports it once.
        ["t.saxonSer"] = "exit=2|out=|err=Serialization parameter Q{.../saxon.sf.net/}indent-spaces is not available in Saxon-HE\\n|file=",
        ["t.badSer"] = "exit=2|out=|err=Serialization parameter {indent} must have the value yes|no, true|false, or 1|0\\n|file=",
        ["t.missingStylesheet"] = "exit=2|out=|err=Stylesheet file nope.xsl does not exist\\n|file=",
        ["t.dir"] = "exit=2|out=|err=To process a directory, -o must be specified\\n|file=",
        ["t.dirToFile"] = "exit=2|out=|err=Input is a directory, but output is not\\n|file=",
        // The port's parser puts an element at its name, not the end of its start tag
        // (ARCHITECTURE.md, tree.tiny), so the columns differ.
        ["t.staticError"] = "exit=2|out=|err=Error in {1 +} at char 4 in xsl:value-of/@select on line 3 column 6 of bad.xsl:\\n  XPST0003  Unexpected token <eof> before ...\\nErrors were reported during stylesheet compilation. Unexpected token <eof> before ...\\n|file=",
        ["t.nextInChain"] = "exit=2|out=|err=Error at xsl:output on line 2 column 4 of nic.xsl:\\n  XTSE0020  Serialization parameter Q{.../saxon.sf.net/}next-in-chain is not available in Saxon-HE\\nError at xsl:output on line 2 column 4 of nic.xsl:\\n  XTSE0020  Serialization parameter Q{.../saxon.sf.net/}next-in-chain-base-uri is not\\n  available in Saxon-HE\\nErrors were reported during stylesheet compilation. Serialization parameter Q{.../saxon.sf.net/}next-in-chain is not available in Saxon-HE\\n|file=",
        ["t.dynamicError"] = "exit=2|out=|err=Error at char 13 in expression in xsl:sequence/@select on line 3 column 6 of err.xsl:\\n  E01  It went wrong\\n  In template rule with match=\"document-node()\" on line 2 of err.xsl\\nIt went wrong\\n|file=",
        ["t.terminate"] = "exit=2|out=|err=Hello from xsl:message\\nStopping\\nError on line 5 column 48 of msg.xsl:\\n  XTMM9000  Processing terminated by xsl:message at line 5 in msg.xsl\\n  In template rule with match=\"document-node()\" on line 3 of msg.xsl\\nProcessing terminated by xsl:message at line 5 in msg.xsl\\n|file=",
        // Stack traces. The columns differ as above, and the port's user functions have no push
        // evaluator (push evaluation is ported only for node constructors: ARCHITECTURE.md,
        // expr.instruct), so a function called where its result is pushed, as by xsl:sequence or
        // in an enclosed expression, runs its body in a closure, which the trace shows as "During
        // lazy evaluation of ...", where the Java pushes the body directly.
        ["t.stackFunction"] = "exit=2|out=|err=Error at char 13 in expression in xsl:sequence/@select on line 48 column 6 of stack.xsl:\\n  E02  Failed in function 0\\nDuring lazy evaluation of fn:error(...) on line 48 of {dir}/stack.xsl\\nIn function f:fail on line 46 column 4 of stack.xsl:\\n     invoked by function call at {dir}/stack.xsl#44\\nDuring lazy evaluation of if(coercer{xs:anyAtomicType?}($n) gt 0) then ... else ... on line 44 of {dir}/stack.xsl\\nIn function f:f on line 42 column 4 of stack.xsl:\\n     invoked by function call at {dir}/stack.xsl#44\\nDuring lazy evaluation of if(coercer{xs:anyAtomicType?}($n) gt 0) then ... else ... on line 44 of {dir}/stack.xsl\\nIn function f:f on line 42 column 4 of stack.xsl:\\n     invoked by function call at {dir}/stack.xsl#17\\nIn template t on line 14 column 4 of stack.xsl:\\n     invoked by xsl:call-template at {dir}/stack.xsl#11\\n  In template rule with match=\"element(Q{}doc)\" on line 10 of stack.xsl\\n     invoked by xsl:apply-templates at {dir}/stack.xsl#7\\n  In template rule with match=\"document-node()\" on line 5 of stack.xsl\\nFailed in function 0\\n|file=",
        // Here only the columns differ.
        ["t.stackVariable"] = "exit=2|out=|err=Error at char 13 in expression in xsl:sequence/@select on line 48 column 6 of stack.xsl:\\n  E02  Failed in global variable\\nDuring lazy evaluation of fn:error(...) on line 48 of {dir}/stack.xsl\\nIn function f:fail on line 46 column 4 of stack.xsl:\\n     invoked by function call at {dir}/stack.xsl#4\\nIn variable g on line 4 column 4 of stack.xsl:\\n     invoked by global variable g at {dir}/stack.xsl#4\\nIn template t on line 14 column 4 of stack.xsl:\\n     invoked by xsl:call-template at {dir}/stack.xsl#11\\n  In template rule with match=\"element(Q{}doc)\" on line 10 of stack.xsl\\n     invoked by xsl:apply-templates at {dir}/stack.xsl#7\\n  In template rule with match=\"document-node()\" on line 5 of stack.xsl\\nFailed in global variable\\n|file=",
        ["t.stackBuiltIn"] = "exit=2|out=|err=Error at char 13 in expression in xsl:sequence/@select on line 48 column 6 of stack.xsl:\\n  E02  Failed in 1\\nDuring lazy evaluation of fn:error(...) on line 48 of {dir}/stack.xsl\\nIn function f:fail on line 46 column 4 of stack.xsl:\\n     invoked by function call at {dir}/stack.xsl#40\\n  In template rule with match=\"text()\" on line 39 of stack.xsl\\n     invoked by built-in template rule (shallow-skip)\\n  In template rule with match=\"element(Q{}doc)\" on line 10 of stack.xsl\\n     invoked by xsl:apply-templates at {dir}/stack.xsl#23\\nIn template t on line 14 column 4 of stack.xsl:\\n     invoked by xsl:call-template at {dir}/stack.xsl#11\\n  In template rule with match=\"element(Q{}doc)\" on line 10 of stack.xsl\\n     invoked by xsl:apply-templates at {dir}/stack.xsl#7\\n  In template rule with match=\"document-node()\" on line 5 of stack.xsl\\nFailed in 1\\n|file=",
        ["t.stackCaught"] = "exit=0|out=<?xml version=\"1.0\" encoding=\"UTF-8\"?><out><caught xmlns:err=\"http://www.w3.org/2005/xqt-errors\" code=\"E02\">During lazy evaluation of fn:error(...) on line 48 of {dir}/stack.xsl\\nIn function f:fail on line 46 column 4 of stack.xsl:\\n     invoked by function call at {dir}/stack.xsl#44\\nDuring lazy evaluation of if(coercer{xs:anyAtomicType?}($n) gt 0) then ... else ... on line 44 of {dir}/stack.xsl\\nIn function f:f on line 42 column 4 of stack.xsl:\\n     invoked by function call at {dir}/stack.xsl#44\\nDuring lazy evaluation of if(coercer{xs:anyAtomicType?}($n) gt 0) then ... else ... on line 44 of {dir}/stack.xsl\\nIn function f:f on line 42 column 4 of stack.xsl:\\n     invoked by function call at {dir}/stack.xsl#28\\nIn template t on line 14 column 4 of stack.xsl:\\nIn template t on line 14 column 4 of stack.xsl:\\n     invoked by xsl:call-template at {dir}/stack.xsl#11\\n  In template rule with match=\"element(Q{}doc)\" on line 10 of stack.xsl\\n     invoked by xsl:apply-templates at {dir}/stack.xsl#7\\n  In template rule with match=\"document-node()\" on line 5 of stack.xsl\\n</caught><end/></out>|err=|file=",
        // The port's parser doesn't give a receiver's error the location being parsed (the
        // Java's ReceivingContentHandler does), and the port's resolver reads only file: URIs (SECURITY.md).
        ["t.fixedNsMissing"] = "exit=2|out=|err=Error \\n  SXXP0003  I/O error reported by XML parser processing unknown:nope. Caused by\\n  System.IO.IOException: The default resource resolver reads only file: URIs (SECURITY.md):\\n  unknown:nope\\nI/O error reported by XML parser processing unknown:nope\\n|file=",
        // The catalog maps urn:example:missing to a file that isn't there, so (as in the Java)
        // the URI is read as it is, which fails: the columns differ as above, and the port's
        // resolver reads only file: URIs (SECURITY.md).
        ["t.catalogTarget"] = "exit=2|out=|err=Error at char 5 in expression in xsl:sequence/@select on line 3 column 11 of missing.xsl:\\n  FODC0002  I/O error reported by XML parser processing urn:example:missing. Caused by\\n  System.IO.IOException: The default resource resolver reads only file: URIs (SECURITY.md):\\n  urn:example:missing\\nIn template xsl:initial-template on line 2 column 4 of missing.xsl:\\nI/O error reported by XML parser processing urn:example:missing\\n|file=",
        // Bug 25: the Java reports a syntax error in a query that stands alone one column early.
        ["q.static"] = "exit=2|out=|err=Static error in {1+} at char 4 of {dir}/ \\n  XPST0003  Unexpected token <eof> before ...\\nStatic error(s) in query\\n|file=",
        // As t.stackFunction: the outermost call, in an enclosed expression, is pushed in the Java.
        ["q.stack"] = "exit=2|out=<?xml version=\"1.0\" encoding=\"UTF-8\"?>|err=Error on line 4 column 59 of stack.xq:\\n  E03  Failed at 0\\nDuring lazy evaluation of if(coercer{xs:anyAtomicType?}($n) gt 0) then ... else ... on line 4 of {dir}/stack.xq\\n     invoked by function call at {dir}/stack.xq#4\\nDuring lazy evaluation of if(coercer{xs:anyAtomicType?}($n) gt 0) then ... else ... on line 4 of {dir}/stack.xq\\n     invoked by function call at {dir}/stack.xq#4\\nDuring lazy evaluation of if(coercer{xs:anyAtomicType?}($n) gt 0) then ... else ... on line 4 of {dir}/stack.xq\\n     invoked by function call at {dir}/stack.xq#8\\nQuery failed with dynamic error: Failed at 0\\n|file=",
        ["q.stackCaught"] = "exit=0|out=<?xml version=\"1.0\" encoding=\"UTF-8\"?><caught code=\"E03\">During lazy evaluation of if(coercer{xs:anyAtomicType?}($n) gt 0) then ... else ... on line 4 of {dir}/stack.xq\\n     invoked by function call at {dir}/stack.xq#4\\nDuring lazy evaluation of if(coercer{xs:anyAtomicType?}($n) gt 0) then ... else ... on line 4 of {dir}/stack.xq\\n     invoked by function call at {dir}/stack.xq#4\\nDuring lazy evaluation of if(coercer{xs:anyAtomicType?}($n) gt 0) then ... else ... on line 4 of {dir}/stack.xq\\n     invoked by function call at {dir}/stack.xq#7\\n</caught>|err=|file=",
        // An unexpected exception's stack trace is .NET's.
        ["q.update"] = "exit=2|out=|err=System.NotSupportedException: XQuery Update is not supported in this Saxon Configuration\\n*",
        ["q.stream"] = "exit=2|out=|err=System.NotSupportedException: Streaming requires Saxon-EE\\n*",
        // (.NET Framework and .NET word the parameter name differently.)
        ["t.fixedNsDocument"] = "exit=2|out=|err=System.ArgumentException: XSLT 4.0 requires Saxon-PE or higher*",
    };

    // The port names itself and its commands as SaxonCS does ("SaxonCS-HE 13.1 from Saxonica"),
    // and its commands as "xsltsharp transform" and "xsltsharp query", where the Java has
    // "SaxonJ-HE" and its class names.
    private static string Rename(string javaLine) =>
        javaLine.Replace("SaxonJ-HE 13.1 from Saxonica", "SaxonCS-HE 13.1 from Saxonica")
            .Replace("Format: net.sf.saxon.Transform options", "Format: xsltsharp transform options")
            .Replace("Format: net.sf.saxon.Query options", "Format: xsltsharp query options");

    internal static string Show(string s, string dir)
    {
        var uri = Resource.JavaFile.ToUri(dir);
        s = s.Replace(uri, "{dir}/").Replace(dir + Path.DirectorySeparatorChar, "{dir}/").Replace(dir, "{dir}");
        return s.Replace("\\", "\\\\").Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t");
    }

    // Messages end their lines with Environment.NewLine, as the Java's println ends them with
    // line.separator, so on Windows both write "\r\n"; the answers were made on Linux.
    internal static string NormalizeNewLines(string s) =>
        Environment.NewLine == "\n" ? s : s.Replace(Environment.NewLine, "\n");

    // Copies a directory and what it holds.
    private static void CopyDirectory(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from))
        {
            File.Copy(f, Path.Combine(to, Path.GetFileName(f)));
        }
        foreach (var d in Directory.GetDirectories(from))
        {
            CopyDirectory(d, Path.Combine(to, Path.GetFileName(d)));
        }
    }

    // Runs the commands in a copy of the directory, as the test runs for each target framework
    // at once and the commands write out.xml there.
    internal static List<string> RunAll(IEnumerable<string> lines, string source)
    {
        // Under the test build's own folder (one for each framework), not the temp folder, whose
        // path can be a short (8.3) name on Windows.
        var dir = Path.Combine(AppContext.BaseDirectory, "runs", Guid.NewGuid().ToString("N"), Path.GetFileName(source));
        CopyDirectory(source, dir);
        try
        {
            return RunAllIn(lines, dir);
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(dir)!, true);
        }
    }

    private static List<string> RunAllIn(IEnumerable<string> lines, string dir)
    {
        var output = new List<string>();
        var saved = Environment.CurrentDirectory;
        Environment.CurrentDirectory = dir;
        try
        {
            foreach (var line in lines)
            {
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                {
                    continue;
                }
                var f = line.Split('\t');
                var args = f.Skip(2).ToArray();
                var outFile = Path.Combine(dir, "out.xml");
                File.Delete(outFile);
                var stdout = new MemoryStream();
                var stderr = new StringWriter();
                var code = 0;
                try
                {
                    if (f[1] == "transform")
                    {
                        new Transform { Output = stdout, ErrorOutput = stderr }.DoTransform(args);
                    }
                    else
                    {
                        new Saxon.Cmd.Query { Output = stdout, ErrorOutput = stderr }.DoQuery(args);
                    }
                }
                catch (CommandExitException e)
                {
                    code = e.Code;
                }
                var file = "";
                if (File.Exists(outFile))
                {
                    file = File.ReadAllText(outFile, Encoding.UTF8);
                    File.Delete(outFile);
                }
                output.Add(f[0] + ": exit=" + code
                           + "|out=" + Show(Encoding.UTF8.GetString(stdout.ToArray()), dir)
                           + "|err=" + Show(NormalizeNewLines(stderr.ToString()), dir)
                           + "|file=" + Show(file, dir));
            }
        }
        finally
        {
            Environment.CurrentDirectory = saved;
        }
        return output;
    }

    [Fact]
    public void CommandsDoAsTheJavaDoes()
    {
        var dir = Path.Combine(TestFiles.RepoRoot(), "tests", "Saxon.Tests", "Cmd");
        var got = RunAll(File.ReadAllLines(Path.Combine(dir, "CommandLineReference.inputs.txt")),
                         Path.Combine(dir, "CommandLineReference"));
        var expected = File.ReadAllLines(Path.Combine(dir, "CommandLineReference.expected.txt"));
        Assert.Equal(expected.Length, got.Count);
        var failures = new List<string>();
        for (var i = 0; i < expected.Length; i++)
        {
            var key = expected[i].Substring(0, expected[i].IndexOf(": ", StringComparison.Ordinal));
            var want = Rename(expected[i]);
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
