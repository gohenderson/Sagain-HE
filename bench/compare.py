#!/usr/bin/env python3
"""Compares the Java and .NET results of the benchmarks (bench/README.md).

    python3 bench/compare.py java.tsv dotnet.tsv > results.md

Reads the tab-separated output of bench/java/SaxonBench.java and of
`Saxon.Benchmarks compare`, checks both engines gave the same output for each workload (its
SHA-256), and prints a Markdown table of the median times, the ratio .NET / Java and the memory each run
allocates.
"""
import sys


def read(path):
    engine, rows = "", {}
    with open(path, encoding="utf-8") as f:
        for line in f:
            line = line.rstrip("\n")
            if line.startswith("# engine\t"):
                engine = line.split("\t", 1)[1]
            elif line and not line.startswith("#"):
                name, first, median, mean, low, runs, alloc, size, sha = line.split("\t")
                rows[name] = dict(first=float(first), median=float(median), runs=int(runs), alloc=float(alloc),
                                  size=int(size), sha=sha)
    return engine, rows


def ms(value):
    return f"{value:,.1f}" if value >= 10 else f"{value:.2f}"


def mb(kb):
    return f"{kb / 1024:,.1f}"


def main(java_path, dotnet_path):
    java_engine, java = read(java_path)
    net_engine, net = read(dotnet_path)
    print(f"Java: {java_engine}  \n.NET: {net_engine}\n")
    print("| Workload | Java median ms | .NET median ms | .NET / Java | Java first ms | .NET first ms "
          "| Java MB/run | .NET MB/run | Same output |")
    print("|---|--:|--:|--:|--:|--:|--:|--:|:-:|")
    ratios = []
    for name, j in java.items():
        n = net.get(name)
        if n is None:
            continue
        ratio = n["median"] / j["median"]
        ratios.append(ratio)
        same = "yes" if n["sha"] == j["sha"] and n["size"] == j["size"] else "**no**"
        print(f"| {name} | {ms(j['median'])} | {ms(n['median'])} | {ratio:.2f} | {ms(j['first'])} | {ms(n['first'])} "
              f"| {mb(j['alloc'])} | {mb(n['alloc'])} | {same} |")
    if ratios:
        product = 1.0
        for r in ratios:
            product *= r
        print(f"\nGeometric mean of .NET / Java over {len(ratios)} workloads: {product ** (1 / len(ratios)):.2f}")


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    main(sys.argv[1], sys.argv[2])
