# Building

## The port (C#)

Needs the .NET 11 SDK (`global.json`). It builds every target (`net462`, `net48`, `net6.0` … `net11.0`:
ARCHITECTURE.md, "Targets"); running the tests also needs the .NET 6, 7, 8, 9 and 10 runtimes, and
Windows for net462, net472 and net48. To build or test fewer targets, set them in the environment, for example
`SaxonLibraryTargets="net10.0;net11.0" SaxonTestTargets="net11.0"`.

```sh
dotnet build Saxon.slnx            # warnings are errors
dotnet test --solution Saxon.slnx   # Microsoft.Testing.Platform (global.json): net8.0 and up
dotnet tests/Saxon.Tests/bin/Debug/net6.0/Saxon.Tests.dll   # net6.0 and net7.0 (below)
dotnet format Saxon.slnx --verify-no-changes   # code style (.editorconfig)
dotnet pack src/Saxon/Saxon.csproj -c Release -o artifacts
```

A change to the public API (a public member added, removed or changed) fails the build with
RS0016 or RS0017 until `src/Saxon/PublicAPI.Unshipped.txt` says so (ARCHITECTURE.md, "Public
API"). Check that the change is meant, then let the analyzer write the lines:

```sh
SaxonLibraryTargets=net11.0 dotnet format analyzers src/Saxon/Saxon.csproj --diagnostics RS0016 RS0017 --severity warn
```

The net6.0 and net7.0 tests use older xUnit packages (the newest need .NET 8;
`Directory.Packages.props`), whose Microsoft.Testing.Platform the .NET 10 and 11 SDKs'
`dotnet test` can't talk to, so `dotnet test` leaves them out and they run as programs, as
above (xUnit's own runner; `-?` lists its options).

The net462 tests use xUnit v2 (no xUnit v3 supports .NET Framework 4.6.2), so they're a library
that xUnit v2's console runner runs, on Windows (CI's *.NET Framework 4.6.2+ tests* job):

```powershell
dotnet build tests/Saxon.Tests/Saxon.Tests.csproj -c Release -f net462
~/.nuget/packages/xunit.runner.console/2.9.3/tools/net462/xunit.console.exe tests/Saxon.Tests/bin/Release/net462/Saxon.Tests.dll
```

## The Java reference

Needs Java 17 or later (CI uses 21) and Maven.

```sh
mvn -f java/pom.xml package
mvn -q -f java/pom.xml dependency:build-classpath -Dmdep.outputFile=/tmp/cp.txt
java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" net.sf.saxon.Query -qs:'1+1'
```

### Trusted checksums

CI's Maven fetches through Google's mirror of Maven Central (`.github/maven-settings.xml`), as
Maven Central answers CI's bursts of requests with 429. Maven only compares a download with the
`.sha1` the same server sends, so CI also gives Maven the SHA-256 of every artifact the build
uses, plugins included, in `.github/maven-checksums/checksums.sha256` (Maven Resolver's
"trusted checksums", set in `MAVEN_ARGS` in `build.yml` and `warm-caches.yml`). An artifact
whose SHA-256 differs, or isn't listed, fails the build, whichever server sent it.

Which plugins Maven runs by default depends on Maven's version, so CI runs Maven 3.9.11 through
`tools/mvn.sh` (it downloads that version once, checked by Apache's SHA-512) rather than the
runner's own Maven.

After changing `java/pom.xml` (a new Saxon version), regenerate the file and commit it.
`tools/update-maven-checksums.sh` builds into an empty local repository, records each
artifact's SHA-256, then downloads each one from Maven Central itself and checks it matches;
`--check` only checks the committed file.

Running the Java and the C# on the same input is how a ported part is checked (TESTING.md).
After changing a reference program in `tools/reference/` or its inputs, regenerate its answers
with the Java and commit them:

```sh
java -cp java/target/saxon-he-reference-13.1.jar tools/reference/StrReference.java \
    tests/Saxon.Tests/Str/StrReference.inputs.txt > tests/Saxon.Tests/Str/StrReference.expected.txt
java -cp java/target/saxon-he-reference-13.1.jar tools/reference/ValueReference.java \
    tests/Saxon.Tests/Value/ValueReference.inputs.txt > tests/Saxon.Tests/Value/ValueReference.expected.txt
java -cp java/target/saxon-he-reference-13.1.jar tools/reference/CalendarReference.java \
    tests/Saxon.Tests/Value/CalendarReference.inputs.txt > tests/Saxon.Tests/Value/CalendarReference.expected.txt
java -cp java/target/saxon-he-reference-13.1.jar tools/reference/OmReference.java \
    tests/Saxon.Tests/Om/OmReference.inputs.txt > tests/Saxon.Tests/Om/OmReference.expected.txt
java -cp java/target/saxon-he-reference-13.1.jar tools/reference/SequenceReference.java \
    tests/Saxon.Tests/Om/SequenceReference.inputs.txt > tests/Saxon.Tests/Om/SequenceReference.expected.txt
# NodeReference builds Saxon's tiny tree too, which needs Saxon's dependencies (/tmp/cp.txt above)
java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/NodeReference.java \
    tests/Saxon.Tests/Om/NodeReference.inputs.txt > tests/Saxon.Tests/Om/NodeReference.expected.txt
java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/TinyTreeReference.java \
    tests/Saxon.Tests/Tree/TinyTreeReference.inputs.txt > tests/Saxon.Tests/Tree/TinyTreeReference.expected.txt
java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/LinkedTreeReference.java \
    tests/Saxon.Tests/Tree/LinkedTreeReference.inputs.txt > tests/Saxon.Tests/Tree/LinkedTreeReference.expected.txt
java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/XPathReference.java \
    tests/Saxon.Tests/Sxpath/XPathReference.inputs.txt > tests/Saxon.Tests/Sxpath/XPathReference.expected.txt
java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/QueryReference.java \
    tests/Saxon.Tests/Query/QueryReference.inputs.txt > tests/Saxon.Tests/Query/QueryReference.expected.txt
java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/RegexReference.java \
    tests/Saxon.Tests/Regex/RegexReference.inputs.txt > tests/Saxon.Tests/Regex/RegexReference.expected.txt
java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/PatternReference.java \
    tests/Saxon.Tests/Pattern/PatternReference.inputs.txt > tests/Saxon.Tests/Pattern/PatternReference.expected.txt
java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/ModeReference.java \
    tests/Saxon.Tests/Trans/ModeReference.inputs.txt > tests/Saxon.Tests/Trans/ModeReference.expected.txt
java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/XsltReference.java \
    tests/Saxon.Tests/Style/XsltReference.inputs.txt > tests/Saxon.Tests/Style/XsltReference.expected.txt
java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/ApiReference.java \
    tests/Saxon.Tests/Api/ApiReference.inputs.txt > tests/Saxon.Tests/Api/ApiReference.expected.txt
java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/TransformReference.java \
    tests/Saxon.Tests/Functions/TransformReference.inputs.txt > tests/Saxon.Tests/Functions/TransformReference.expected.txt
java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/FunctionReference.java \
    tests/Saxon.Tests/Functions/FunctionReference.inputs.txt > tests/Saxon.Tests/Functions/FunctionReference.expected.txt
java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/FeatureReference.java \
    tests/Saxon.Tests/Api/FeatureReference.inputs.txt > tests/Saxon.Tests/Api/FeatureReference.expected.txt
java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/ConfigurationReaderReference.java \
    tests/Saxon.Tests/Trans/ConfigurationReaderReference.inputs.txt > tests/Saxon.Tests/Trans/ConfigurationReaderReference.expected.txt
java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/ExplainReference.java \
    tests/Saxon.Tests/Trace/ExplainReference.inputs.txt > tests/Saxon.Tests/Trace/ExplainReference.expected.txt
java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/ConfigurationReference.java \
    > tests/Saxon.Tests/ConfigurationReference.expected.txt
java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/PushReference.java \
    tests/Saxon.Tests/Api/PushReference.inputs.txt > tests/Saxon.Tests/Api/PushReference.expected.txt
java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/SaplingReference.java \
    tests/Saxon.Tests/Sapling/SaplingReference.inputs.txt > tests/Saxon.Tests/Sapling/SaplingReference.expected.txt
java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/ExternalReference.java \
    tests/Saxon.Tests/Api/ExternalReference.inputs.txt > tests/Saxon.Tests/Api/ExternalReference.expected.txt
java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/SefReference.java \
    tests/Saxon.Tests/Trans/SefReference.inputs.txt tests/Saxon.Tests/Trans/SefReference \
    > tests/Saxon.Tests/Trans/SefReference.expected.txt
java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/JavaTextReference.java \
    tests/Saxon.Tests/JavaText/JavaTextReference.inputs.txt > tests/Saxon.Tests/JavaText/JavaTextReference.expected.txt
java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/CommandLineReference.java \
    tests/Saxon.Tests/Cmd/CommandLineReference.inputs.txt tests/Saxon.Tests/Cmd/CommandLineReference \
    > tests/Saxon.Tests/Cmd/CommandLineReference.expected.txt
java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" tools/reference/CommandLineReference.java \
    tests/Saxon.Tests/Trace/TraceReference.inputs.txt tests/Saxon.Tests/Trace/TraceReference \
    > tests/Saxon.Tests/Trace/TraceReference.expected.txt
```

CommandLineReference runs each command in a new JVM, in the folder given as its second
argument, so it takes a minute or so. The trace commands use it too. SefReference writes the SEF
files (exported packages) that the port's loader is tested on into the folder given as its
second argument, with Saxon-HE's own export code.

### Java's collation rules and the Unicode normalization data

The library carries the JDK's collation rules and Unicode normalization data
(`src/Saxon/JavaText/Data/`; ARCHITECTURE.md, "`java.text`"). CI checks that both committed
files are what their generators write.

`collation-rules.txt` is read out of a JDK 21 by `tools/reference/JavaTextData.java` (only a
different Java version would change it):

```bash
java tools/reference/JavaTextData.java src/Saxon/JavaText/Data
```

`normalization.txt` is derived from the Unicode Character Database 15.0.0 (Java 21's Unicode
version) by `tools/unicode/normalization-data.py`, which needs only Python's standard library.
`tools/unicode/fetch-ucd.sh` downloads the two files it reads from unicode.org into `.ucd/`
(git-ignored) and prints the directory:

```bash
python3 tools/unicode/normalization-data.py "$(tools/unicode/fetch-ucd.sh)"
```

Then regenerate `JavaTextReference.expected.txt` (above) with the same JDK.

## The command line

`src/Saxon.Cmd` builds the `sagain` program, the port's `net.sf.saxon.Transform` and
`net.sf.saxon.Query`:

```sh
dotnet build src/Saxon.Cmd -f net10.0
dotnet src/Saxon.Cmd/bin/Debug/net10.0/sagain.dll transform -s:in.xml -xsl:style.xsl -o:out.xml
dotnet src/Saxon.Cmd/bin/Debug/net10.0/sagain.dll query -q:query.xq
```

The options are Saxon's (`-?` lists them); ARCHITECTURE.md ("The command line") lists the
few that aren't available.

## Benchmarks

`bench/` times the port against the Java on the same XPath, XQuery and XSLT workloads, with
BenchmarkDotNet and a matching Java harness: bench/README.md says how to run them, and
`bench/results/` has the results.

## The port report

`python3 tools/port-report/port-report.py` writes `artifacts/port-report.html`: every Java file
beside the C# ported from it, with line counts, differences, a side-by-side compare and notes
(tools/port-report/README.md). The latest from `main` is at
https://gohenderson.github.io/Sagain-HE/.

## A new Saxon-HE release

When Saxonica publishes a new Saxon-HE (the weekly Security report says so):

1. Download its zips from [Saxonica's Saxon-HE repository](https://github.com/Saxonica/Saxon-HE)
   and publish them as a release of this repository tagged `saxon-he-13.2-archive` (say; the
   `-archive` suffix is what `tools/extract-source.sh` downloads from): the source zip (`saxon13-2source.zip`), the Java zip
   (`SaxonHE13-2J.zip`) and, when it changed, the resources zip. Binaries stay out of git history.
2. On a new branch, add the version and the Saxonica commit that published its zips to
   `tools/saxon-upstream.txt`.
3. `tools/extract-source.sh 13.2`: it downloads the zips into `.saxon/`, replaces `java/` with
   the new source and records the zips' SHA-256 and the Saxonica commit in `java/SOURCE.txt`.
   `tools/verify-upstream.sh` (CI runs it too) checks the release's zips are byte for byte
   Saxonica's.
4. Commit, open a pull request, and port what changed (`git diff` on `java/src` shows it).

Never edit `java/src` by hand: CI checks it's exactly the zip's content.
