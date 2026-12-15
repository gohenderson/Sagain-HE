#!/usr/bin/env python3
"""Compares the Java and .NET results of the benchmarks (bench/README.md).

    python3 bench/compare.py java.tsv dotnet.tsv > results.md
    python3 bench/compare.py java.tsv dotnet.tsv saxoncs.tsv daxon.tsv > results.md

Reads the tab-separated output of bench/java/SaxonBench.java and of
`Saxon.Benchmarks compare`, checks both engines gave the same output for each workload (its
SHA-256), and prints a Markdown table of the median times, the ratio .NET / Java and the memory each run
allocates. With more files (the other engines' harnesses, bench/engines), it prints each one's
median and its ratio to the first file's, and marks the workloads whose output isn't the first's.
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


def geomean(values):
    product = 1.0
    for v in values:
        product *= v
    return product ** (1 / len(values))


def short(engine):
    """The engine's name, from its harness's "# engine" line."""
    # The port's assembly is "Sagain.HE" ("Saxon" in results from before it was renamed).
    for name in ("SaxonCS-HE", "OutSmart.DAXon", "Sagain.HE ", "Saxon "):
        if name in engine:
            return {"Sagain.HE ": "port", "Saxon ": "port"}.get(name, name)
    return "Java" if "Java" in engine or "java" in engine.lower() else engine.split(";")[0]


def main_many(paths):
    runs = [read(p) for p in paths]
    names = [short(e) for e, _ in runs]
    base = runs[0][1]
    for (engine, _), name in zip(runs, names):
        print(f"{name}: {engine}  ")
    print()
    print("| Workload | " + " | ".join(f"{n} ms" for n in names) + " | "
          + " | ".join(f"{n} / {names[0]}" for n in names[1:]) + " |")
    print("|---|" + "--:|" * (2 * len(names) - 1))
    ratios = [[] for _ in names[1:]]
    different = []
    for workload, b in base.items():
        cells, factors = [ms(b["median"])], []
        for i, (_, rows) in enumerate(runs[1:]):
            r = rows.get(workload)
            if r is None:
                cells.append("")
                factors.append("")
                continue
            ratio = r["median"] / b["median"]
            ratios[i].append(ratio)
            mark = ""
            if r["sha"] != b["sha"] or r["size"] != b["size"]:
                mark = " ‡"
                different.append(f"{workload} ({names[i + 1]})")
            cells.append(ms(r["median"]) + mark)
            factors.append(f"{ratio:.2f}")
        print(f"| {workload} | " + " | ".join(cells) + " | " + " | ".join(factors) + " |")
    print()
    for name, rs in zip(names[1:], ratios):
        if rs:
            print(f"Geometric mean of {name} / {names[0]} over {len(rs)} workloads: {geomean(rs):.2f}  ")
    if different:
        print(f"\n‡ Output not the same as {names[0]}'s: " + ", ".join(different) + ".")
    else:
        print(f"\nEvery engine gave the same output as {names[0]} on every workload.")


if __name__ == "__main__":
    if len(sys.argv) == 3:
        main(sys.argv[1], sys.argv[2])
    elif len(sys.argv) > 3:
        main_many(sys.argv[1:])
    else:
        sys.exit(__doc__)
