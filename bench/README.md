# Benchmarks

How fast the port is, against the Java Saxon-HE 13.1 on the same work. Two harnesses run the
same workloads through the same API calls (`Sagain.Api`, which has the shapes of SaxonCS's
`Saxon.Api`, here; s9api in the Java):

- `Saxon.Benchmarks/`: a BenchmarkDotNet project (timings, GC counts, allocations per run), with
  a `compare` mode that times the workloads exactly the way the Java harness does;
- `java/SaxonBench.java`: the Java harness, a single source file run by `java`;
- `engines/`: the same `compare` harness on two other .NET engines, for comparison and as a
  check of the port's output: `SaxonCS/` runs Saxonica's
  [SaxonCS-HE 13.1.0](https://www.nuget.org/packages/SaxonCS-HE/) (the Java translated to C# by
  Saxonica, through the same `WorkloadRunner`, as its API is the port's), and `DAXon/` runs
  Outbridge's [OutSmart.DAXon 1.5.0](https://www.nuget.org/packages/OutSmart.DAXon/) (another
  C# port, of Saxon-HE 12.9, with an s9api-like API and its own `WorkloadRunner`). Both are
  MPL-2.0 packages from NuGet. They aren't in `Saxon.slnx`, so building and testing the port
  doesn't download them.

Results, and what profiling found, are in `results/`. The first baseline is
[results/2026-12-14.md](results/2026-12-14.md); after push evaluation of `for` and FLWOR
expressions, [results/2026-12-14-push.md](results/2026-12-14-push.md); and the port against the
Java, SaxonCS-HE and DAXon, [results/2026-12-14-engines.md](results/2026-12-14-engines.md); after
push evaluation of function calls and type checks,
[results/2026-12-14-push2.md](results/2026-12-14-push2.md); after the document-order sort,
[results/2026-12-14-sort.md](results/2026-12-14-sort.md).

## The workloads

`workloads/workloads.txt` lists them: a name, a kind, a file and an input.

| Kind | Setup (not timed) | Timed |
|---|---|---|
| `parse` | | build a tiny tree from the input's bytes |
| `xpath` | compile; build the input | `XPathSelector.Evaluate`, serialized |
| `xquery` | compile; build the input | `XQueryEvaluator.Run` to a `Serializer` |
| `xslt` | compile; build the input | `Xslt30Transformer.ApplyTemplates` to a `Serializer` (with the stylesheet's `xsl:output`) |
| `compile-xquery`, `compile-xslt` | read the file | compile it |

Serialized output goes nowhere (`Stream.Null`, `OutputStream.nullOutputStream()`), except on the
first run, which goes to memory so the harnesses can print its SHA-256: the same hash from both
engines shows they did the same work (and the port gave the Java's answer).

The inputs are made by queries, so nothing large is committed: `gen-auction.xq` makes a 10 MB
auction document shaped like XMark's (people, items in six regions, open and closed auctions,
categories), and `gen-book.xq` a 4 MB DocBook-like book. Their "random" numbers are a hash of the
position, so both engines make the same bytes. They are made once into `bench/.data/` (ignored
by git), which both harnesses then read. Delete it after changing a generator.

The XPath and XQuery workloads are in the style of XMark's queries (exact match, ordered access,
value joins, sorting, aggregation, text search) plus XQuery 3.1 (group by, maps and arrays,
recursion, element construction). The XSLT ones are the identity transform (by `xsl:mode` and by
template rules), grouping and sorting with keys, functions and `xsl:iterate`, and the book to
HTML (modes, `xsl:number`, a table of contents, cross-references). `xquery-gen-book` times the
book generator itself.

## Running them

Build the Java reference first (BUILDING.md), then, from the repository root:

```sh
# Java (about 5 minutes)
mvn -q -f java/pom.xml dependency:build-classpath -Dmdep.outputFile=/tmp/cp.txt
java -cp "java/target/saxon-he-reference-13.1.jar:$(cat /tmp/cp.txt)" bench/java/SaxonBench.java > java.tsv

# .NET (about 5 minutes)
dotnet run -c Release --project bench/Saxon.Benchmarks -- compare > dotnet.tsv

python3 bench/compare.py java.tsv dotnet.tsv

# Other engines (about 5 minutes each), then all four side by side
dotnet run -c Release --project bench/engines/SaxonCS > saxoncs.tsv
dotnet run -c Release --project bench/engines/DAXon > daxon.tsv
python3 bench/compare.py java.tsv dotnet.tsv saxoncs.tsv daxon.tsv
```

Both take `--warmup <seconds>` (default 3), `--measure <seconds>` (default 5) and workload names
to run only those. For each workload they set it up, run it once (the "first" time, which
includes JIT compiling that path), warm up for the warmup time and at least 5 runs, then time runs
for the measure time and at least 10 runs, and print the median, mean and fastest. Run them one
after the other on a quiet machine, not at the same time.

BenchmarkDotNet, for allocations and steadier numbers on the port alone:

```sh
dotnet run -c Release --project bench/Saxon.Benchmarks -- --filter '*'              # all, long
dotnet run -c Release --project bench/Saxon.Benchmarks -- --filter '*' --job short  # quicker
dotnet run -c Release --project bench/Saxon.Benchmarks -- --filter '*' --anyCategories x --list flat
```

It runs in process (`--inProcess` is added): BenchmarkDotNet 0.15 doesn't know .NET 11, so it
can't build the separate benchmark process it normally uses.

To try a query or stylesheet without adding it, point `SAGAIN_BENCH_WORKLOADS` at a folder with
its own `workloads.txt` (file paths are relative to it; the inputs stay in `bench/.data`).

## Profiling

`dotnet-trace` (a .NET global tool) samples the port:

```sh
dotnet tool install -g dotnet-trace
dotnet-trace collect --profile dotnet-sampled-thread-time -o run.nettrace -- \
    dotnet bench/Saxon.Benchmarks/bin/Release/net11.0/Saxon.Benchmarks.dll compare --measure 10 xpath-axes
dotnet-trace report run.nettrace topN -n 30            # exclusive time
dotnet-trace report run.nettrace topN -n 30 --inclusive
```

Treat a profile with care: in one of element construction in a `for` loop, 90% of the samples
landed in `Stack.PushWithResize` and `TinyTree.Condense`, which can't be right (the stack stays
a few entries deep). Timing variants of the query (a folder for `SAGAIN_BENCH_WORKLOADS`) and
BenchmarkDotNet's allocation column found the cause instead (results/2026-12-14.md).
