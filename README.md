# Sagain-HE

A C#/.NET port of Saxon-HE 13.1, the open-source XSLT 3.0, XQuery 3.1 and XPath 3.1 processor
published by Saxonica. It runs Saxon's processing in a .NET process, without Java or GraalVM.

**Status:** Alpha. Every Java file of Saxon-HE 13.1 is either ported or left out with a
recorded reason, and the few Java members still to port are marked `Not ported yet:` on their
C# types. What's ported:
XPath 3.1 and its built-in functions, XQuery 3.1, XSLT 3.0 (including packages, accumulators,
`xsl:merge`, `xsl:evaluate` and `fn:transform`), serialization, the `Sagain.Api` API (which
follows SaxonCS's), and the `sagain` command line. The files left out, and why, are listed in
the [port report](https://gohenderson.github.io/Sagain-HE/).

## Scope: Saxon-HE 13.1, and nothing more

This project is a port of Saxon-HE 13.1. It commits to the following:

- **No new features.** The port does what Saxon-HE 13.1 does. It doesn't add functions,
  options, extensions or language features, and it doesn't bring in Saxon-PE or Saxon-EE
  features.
- **No reworked algorithms.** The port keeps Saxon's algorithms and data structures, including
  where a different design might be faster on .NET. Performance work means porting the Java's
  own code paths faithfully (for example, Saxon's push evaluation), not redesigning them.
- **Saxon's behaviour, exactly.** Results, error codes, and XPath's code-point strings match the
  Java. The port is checked against the Java, not against the specifications alone.
- **Differences are written down.** Where .NET forces a difference (a Java library that .NET
  hasn't got, a name that clashes, .NET's conventions for an API), it is listed with its reason
  under "Differences" in [ARCHITECTURE.md](ARCHITECTURE.md). Where a .NET library routine
  behaves differently from the Java one Saxon relies on, the port supplies the Java behaviour
  and says so there: for example, Java's `List.sort` merges runs already in order and .NET's
  `List.Sort` doesn't, so the port's document-order sort merges runs as Java's does.
- **Bugs in Saxon's Java are fixed, never silently.** Each one is listed in
  [SAXON-BUGS.md](SAXON-BUGS.md) with how it was confirmed against the Java, what the port does
  instead, and the test that covers it.

"Idiomatic" means .NET's conventions at the surface: C# naming, properties, nullable reference
types, `IEnumerable`, .NET exceptions, `System.Xml` and `System.Text`. It doesn't mean changing
what the code does.

## How the port is checked

These are the records and checks a reader can use to see how the port was made and to verify
it. All of them are public and rebuilt from the repository.

### Traceability to the Java

- `java/` holds Saxonica's Saxon-HE 13.1 source, unmodified. CI checks it is exactly the
  contents of Saxonica's source archive, and that the archive is byte for byte the one in
  [Saxonica's repository](https://github.com/Saxonica/Saxon-HE) (`tools/verify-upstream.sh`).
  CI also compiles it, as the reference implementation the port is tested against.
- Every C# file starts with `// Ported from <Java file> (Saxon-HE 13.1).` and Saxonica's
  copyright and MPL notice. A file with no Java original says `// New in the port:` and why.
- A Java member the port leaves out is named on the C# type, with the reason (`Not ported:`), in
  a form the port report reads.

### The port report

The [port report](https://gohenderson.github.io/Sagain-HE/) puts every Java file beside the C#
ported from it, rebuilt by CI whenever `main` changes. For each file it gives line counts, which
of the Java's types, constructors and methods have a C# counterpart, a score for how closely
each method's logic matches (both sides lowered to one pseudocode and compared), the Java bugs
the port fixes, and notes. Its Compare view shows both files side by side, aligned member by
member.

These links open the report on particular views:

- [Member coverage, one bar per file](https://gohenderson.github.io/Sagain-HE/?chart=members&width=files):
  the share of each Java file's members with a C# match, with a marker for each Java bug the
  port fixes.
- [Files where the port fixes a Java bug](https://gohenderson.github.io/Sagain-HE/?status=bug&sort=-jlines),
  largest first.
- [Java files not ported, with the reason](https://gohenderson.github.io/Sagain-HE/?show=beyond-he,jaxp,left-platform,left-adapter,left-transpile,left-superseded,java-replaced,java-unused,java-doc):
  Saxon-PE/EE code, JAXP, Java platform code and the rest.
- [Files by logic score, lowest first](https://gohenderson.github.io/Sagain-HE/?sort=logic):
  where the C# differs most from the Java, and whether each difference has been reviewed.
- [Compare: `Subsequence_3`](https://gohenderson.github.io/Sagain-HE/#compare?java=net/sf/saxon/functions/Subsequence_3.java&cs=src/Saxon/Functions/Subsequence_3.cs&view=logic),
  a file with a Java bug fixed (SAXON-BUGS.md, 26), in the logic view.

(tools/port-report/README.md, "Links to a view", lists the parameters these links use.)

![The port report's member coverage chart: one bar per ported file, green where every Java member has a C# match, with a black marker for each Java bug the port fixes](docs/images/port-report-coverage.png)

![The port report filtered to the files where the port fixes a Java bug, sorted by size](docs/images/port-report-bugs.png)

![The Compare view: Saxon's Subsequence_3.java beside the port's Subsequence_3.cs, aligned member by member](docs/images/port-report-compare.png)

### Checks on every pull request

- **Reference answers from the Java.** Programs in `tools/reference/` run Saxon's Java classes
  on lists of inputs and record their answers; the C# tests expect the same answers, and CI
  re-runs the Java to check the recorded answers are still the Java's (TESTING.md).
- **Tests** on .NET 6 through 11 and .NET Framework 4.6.2, 4.7.2 and 4.8, with warnings as
  errors and a code-style check (TESTING.md, "In CI").
- **The W3C test suites:** QT3 (XPath 3.1 and XQuery 3.1) and the XSLT 3.0 test suite, with
  pass rates in each run's job summary (TESTING.md, "Conformance").
- **The port report check:** a pull request may not lower a file's count of matched Java
  members, or leave a Java member unmatched without a note saying why
  (tools/port-report/README.md, "The check on pull requests").
- **Logic review:** a method whose C# logic differs from the Java's is reviewed and the reason
  recorded in `tools/port-report/logic-reviewed.json`; if either side changes later, it is due
  for review again.

### The record of the work

- Every change to `main` went through a pull request. The
  [merged pull requests](https://github.com/gohenderson/Sagain-HE/pulls?q=is%3Apr+is%3Amerged+sort%3Acreated-asc)
  are the full history of the port, in order, each with its reasoning and CI results.
- [SAXON-BUGS.md](SAXON-BUGS.md): every bug found in Saxon's Java while porting, with the pull
  request that found it. None has been reported to Saxonica yet; the file says so for each.
- [ARCHITECTURE.md](ARCHITECTURE.md), "Differences": every deliberate difference from the Java,
  package by package, with the reason.
- [bench/](bench/README.md): timings of the port against the Java Saxon-HE 13.1 on the same
  workloads, with the same output hash from both to show they did the same work.

### Timeline

How the time went, from the merged pull requests (dates in UTC; the
[full list](https://github.com/gohenderson/Sagain-HE/pulls?q=is%3Apr+is%3Amerged+sort%3Acreated-asc)
has every one). Each step was a pull request with CI on it.

- **5 December: setup and the foundations (11 pull requests).** The repository with Saxon-HE
  13.1's source, CI and security checks ([#1](https://github.com/gohenderson/Sagain-HE/pull/1)); one source for .NET Framework 4.8 and .NET 6
  to 11 ([#4](https://github.com/gohenderson/Sagain-HE/pull/4)); then Saxon's strings, atomic values, names and namespaces, sequences, nodes and
  axes, and the tiny tree ([#2](https://github.com/gohenderson/Sagain-HE/pull/2), [#5](https://github.com/gohenderson/Sagain-HE/pull/5), [#6](https://github.com/gohenderson/Sagain-HE/pull/6), [#7](https://github.com/gohenderson/Sagain-HE/pull/7), [#9](https://github.com/gohenderson/Sagain-HE/pull/9), [#10](https://github.com/gohenderson/Sagain-HE/pull/10), [#11](https://github.com/gohenderson/Sagain-HE/pull/11)). The first Java bugs were found here, and
  SAXON-BUGS.md started ([#8](https://github.com/gohenderson/Sagain-HE/pull/8)).
- **6 to 7 December: XPath 3.1 (19).** The core of XPath end to end ([#12](https://github.com/gohenderson/Sagain-HE/pull/12)), static typing and
  the optimizer ([#16](https://github.com/gohenderson/Sagain-HE/pull/16)), the built-in functions ([#19](https://github.com/gohenderson/Sagain-HE/pull/19)), the first QT3 test driver
  ([#20](https://github.com/gohenderson/Sagain-HE/pull/20)), higher-order functions, maps and arrays ([#21](https://github.com/gohenderson/Sagain-HE/pull/21), [#22](https://github.com/gohenderson/Sagain-HE/pull/22), [#23](https://github.com/gohenderson/Sagain-HE/pull/23)), the regular expression
  engine ([#24](https://github.com/gohenderson/Sagain-HE/pull/24), [#25](https://github.com/gohenderson/Sagain-HE/pull/25)), collations, sorting, and the formatting functions ([#27](https://github.com/gohenderson/Sagain-HE/pull/27), [#28](https://github.com/gohenderson/Sagain-HE/pull/28), [#30](https://github.com/gohenderson/Sagain-HE/pull/30), [#31](https://github.com/gohenderson/Sagain-HE/pull/31), [#32](https://github.com/gohenderson/Sagain-HE/pull/32)).
- **8 December: resources, serialization and XQuery (18).** JSON, `unparsed-text`, `doc` and
  the resource resolvers ([#35](https://github.com/gohenderson/Sagain-HE/pull/35), [#36](https://github.com/gohenderson/Sagain-HE/pull/36), [#41](https://github.com/gohenderson/Sagain-HE/pull/41), [#44](https://github.com/gohenderson/Sagain-HE/pull/44)), the serializer's output methods ([#46](https://github.com/gohenderson/Sagain-HE/pull/46), [#47](https://github.com/gohenderson/Sagain-HE/pull/47)), then
  XQuery: modules, FLWOR, node constructors, try/catch and typeswitch ([#49](https://github.com/gohenderson/Sagain-HE/pull/49), [#50](https://github.com/gohenderson/Sagain-HE/pull/50), [#51](https://github.com/gohenderson/Sagain-HE/pull/51), [#52](https://github.com/gohenderson/Sagain-HE/pull/52)).
- **8 to 9 December: XSLT 3.0 (18).** Match patterns and template rules ([#53](https://github.com/gohenderson/Sagain-HE/pull/53), [#54](https://github.com/gohenderson/Sagain-HE/pull/54)), the
  stylesheet compiler with an XSLT 3.0 test driver ([#56](https://github.com/gohenderson/Sagain-HE/pull/56)), the instructions
  ([#57](https://github.com/gohenderson/Sagain-HE/pull/57), [#58](https://github.com/gohenderson/Sagain-HE/pull/58), [#59](https://github.com/gohenderson/Sagain-HE/pull/59), [#60](https://github.com/gohenderson/Sagain-HE/pull/60), [#61](https://github.com/gohenderson/Sagain-HE/pull/61)), accumulators, `xsl:merge`, `xsl:evaluate` and packages
  ([#63](https://github.com/gohenderson/Sagain-HE/pull/63), [#64](https://github.com/gohenderson/Sagain-HE/pull/64), [#65](https://github.com/gohenderson/Sagain-HE/pull/65), [#67](https://github.com/gohenderson/Sagain-HE/pull/67)), the `Sagain.Api` API ([#68](https://github.com/gohenderson/Sagain-HE/pull/68), [#69](https://github.com/gohenderson/Sagain-HE/pull/69)) and `fn:transform` ([#71](https://github.com/gohenderson/Sagain-HE/pull/71)).
- **10 December: the remaining features, and SaxonCS's API (30).** The command line, the push
  API, trace listeners, catalogs, DTDs, tail calls ([#76](https://github.com/gohenderson/Sagain-HE/pull/76), [#77](https://github.com/gohenderson/Sagain-HE/pull/77), [#79](https://github.com/gohenderson/Sagain-HE/pull/79), [#95](https://github.com/gohenderson/Sagain-HE/pull/95), [#96](https://github.com/gohenderson/Sagain-HE/pull/96), [#97](https://github.com/gohenderson/Sagain-HE/pull/97)); the conformance
  tests the drivers had skipped ([#82](https://github.com/gohenderson/Sagain-HE/pull/82)); and seven pull requests that make the public API
  match SaxonCS's ([#100](https://github.com/gohenderson/Sagain-HE/pull/100) to [#106](https://github.com/gohenderson/Sagain-HE/pull/106)).
- **10 to 11 December: the port report (18).** A report that puts every Java file beside its C#
  ([#109](https://github.com/gohenderson/Sagain-HE/pull/109), [#110](https://github.com/gohenderson/Sagain-HE/pull/110)), aligns them member by member ([#112](https://github.com/gohenderson/Sagain-HE/pull/112)), marks the Java bugs the port fixes
  ([#122](https://github.com/gohenderson/Sagain-HE/pull/122)) and compares what matched methods do ([#126](https://github.com/gohenderson/Sagain-HE/pull/126)). It found Java overrides the port
  had dropped, and other gaps, which were ported ([#114](https://github.com/gohenderson/Sagain-HE/pull/114), [#115](https://github.com/gohenderson/Sagain-HE/pull/115), [#123](https://github.com/gohenderson/Sagain-HE/pull/123), [#124](https://github.com/gohenderson/Sagain-HE/pull/124), [#125](https://github.com/gohenderson/Sagain-HE/pull/125)).
- **12 December: the report becomes a check (32).** Left-out members and files are recorded with
  their reasons ([#131](https://github.com/gohenderson/Sagain-HE/pull/131), [#133](https://github.com/gohenderson/Sagain-HE/pull/133)), and CI fails a pull request that loses member coverage
  ([#132](https://github.com/gohenderson/Sagain-HE/pull/132)). The method-by-method review of logic differences begins, about 125 methods per
  pull request, porting the gaps it finds ([#134](https://github.com/gohenderson/Sagain-HE/pull/134) onwards). .NET Framework 4.6.2 is added
  ([#139](https://github.com/gohenderson/Sagain-HE/pull/139), [#144](https://github.com/gohenderson/Sagain-HE/pull/144)).
- **13 December: the logic review (52).** The review continues through batch 57 ([#216](https://github.com/gohenderson/Sagain-HE/pull/216)),
  then the leads it left are ported ([#217](https://github.com/gohenderson/Sagain-HE/pull/217), [#219](https://github.com/gohenderson/Sagain-HE/pull/219), [#221](https://github.com/gohenderson/Sagain-HE/pull/221), [#222](https://github.com/gohenderson/Sagain-HE/pull/222), [#223](https://github.com/gohenderson/Sagain-HE/pull/223), [#224](https://github.com/gohenderson/Sagain-HE/pull/224), [#225](https://github.com/gohenderson/Sagain-HE/pull/225)), and the out-of-date
  "not ported yet" notes are corrected ([#227](https://github.com/gohenderson/Sagain-HE/pull/227), [#229](https://github.com/gohenderson/Sagain-HE/pull/229)).
- **14 December: performance, the last Java files, and cleanup (23).** A benchmark against the
  Java ([#231](https://github.com/gohenderson/Sagain-HE/pull/231), [#233](https://github.com/gohenderson/Sagain-HE/pull/233)); Saxon's push evaluation, ported ([#232](https://github.com/gohenderson/Sagain-HE/pull/232), [#235](https://github.com/gohenderson/Sagain-HE/pull/235)); the document-order sort
  given Java's run-merging behaviour ([#236](https://github.com/gohenderson/Sagain-HE/pull/236)); more of the remaining Java: protocol
  restrictions, configuration files, `explain`, exported packages, Saxon-HE's optimizations
  and Gizmo ([#238](https://github.com/gohenderson/Sagain-HE/pull/238), [#239](https://github.com/gohenderson/Sagain-HE/pull/239), [#240](https://github.com/gohenderson/Sagain-HE/pull/240), [#242](https://github.com/gohenderson/Sagain-HE/pull/242), [#253](https://github.com/gohenderson/Sagain-HE/pull/253), [#255](https://github.com/gohenderson/Sagain-HE/pull/255)); only `Sagain.Api` made public ([#244](https://github.com/gohenderson/Sagain-HE/pull/244)); and LINQ
  written out of the port's internals, keeping it only where the Java uses its own library
  ([#245](https://github.com/gohenderson/Sagain-HE/pull/245) to [#250](https://github.com/gohenderson/Sagain-HE/pull/250)).

## The name

Sagain-HE: Saxon-HE for .NET. Again. There are already a few ports of Saxon-HE to C#; this is
one more, written in the open.

## In this repository

| Path | What |
| --- | --- |
| `src/Saxon/` | The C# port, distributed as the `Sagain-HE` package. Targets .NET Framework 4.6.2 and 4.8 and .NET 6 through 11. |
| `src/Saxon.Cmd/` | The `sagain` command line: `sagain transform`, `sagain query` and `sagain gizmo`, Saxon's `Transform`, `Query` and `Gizmo`. |
| `tests/Saxon.Tests/` | Automated tests (xUnit), many checked against answers recorded from the Java. |
| `tests/Saxon.Qt3/`, `tests/Saxon.Xslt30/` | Drivers for the W3C QT3 (XPath and XQuery) and XSLT 3.0 test suites. |
| `java/` | Saxon-HE 13.1 Java source, extracted from Saxonica's source archive. See [`java/SOURCE.txt`](java/SOURCE.txt). CI builds this source as the reference implementation. |
| `tools/` | Development scripts, including `extract-source.sh`, which downloads Saxonica's Saxon-HE 13.1 archives from the [`saxon-he-13.1-archive` release](https://github.com/gohenderson/Sagain-HE/releases/tag/saxon-he-13.1-archive) (they are not kept in git); `reference/`, the Java programs that record reference answers for tests; and `port-report/`, which builds the port report. |
| `bench/` | Benchmarks of the port against the Java on the same workloads. |

This repository is based on the [upstream Saxon-HE repository](https://github.com/Saxonica/Saxon-HE); see [UPSTREAM.md](UPSTREAM.md).

## Documentation

- [BUILDING.md](BUILDING.md): Building and testing locally.
- [ARCHITECTURE.md](ARCHITECTURE.md): Port organization, design decisions, implementation rules and differences from the Java.
- [TESTING.md](TESTING.md): Test strategy and coverage.
- [SAXON-BUGS.md](SAXON-BUGS.md): Bugs found in Saxon's Java while porting, and how the port handles them.
- [RELEASING.md](RELEASING.md): Release process.
- [SECURITY.md](SECURITY.md): Vulnerability reporting and repository security practices.
- [Port report](https://gohenderson.github.io/Sagain-HE/): Every Java file beside its C# port (built by `tools/port-report/`).
- [UPSTREAM.md](UPSTREAM.md): Saxonica's original README for the upstream repository.

## License

The project uses the Mozilla Public License 2.0 (MPL-2.0) for applicable source files. See
[LICENSE](LICENSE) and the notices at the top of each source file.

One folder has files under other licences. `src/Saxon/JavaText/` holds a C# port of the parts
of OpenJDK 21's `java.text` that Saxon's collations rely on (eight source files), with the JDK's
collation rules (`Data/collation-rules.txt`). Those files are derived from OpenJDK and are
under the GNU General Public License version 2 with the Classpath exception
([LICENSE-OpenJDK.txt](src/Saxon/JavaText/LICENSE-OpenJDK.txt)), as the source files' headers
say. The Classpath exception allows the compiled library to be used from, and distributed with,
code under any licence. The Unicode normalization data in the same folder
(`Data/normalization.txt`) is derived from the Unicode Character Database 15.0.0 and is under
the Unicode License ([LICENSE-Unicode.txt](src/Saxon/JavaText/LICENSE-Unicode.txt)).

## Project status and affiliation

Sagain-HE is an independent, community-developed .NET port based on the open-source Saxon-HE project.

This project is not affiliated with, sponsored by, maintained by, or endorsed by Saxonica Limited. Saxon and Saxon-HE are names associated with the original Saxon project and its publisher.

The project incorporates and adapts source code from Saxon-HE. Applicable copyright notices, license terms, and attribution requirements are retained in accordance with the Mozilla Public License 2.0 (MPL-2.0).

For the original Java implementation and upstream source, visit the [Saxonica/Saxon-HE repository](https://github.com/Saxonica/Saxon-HE).
