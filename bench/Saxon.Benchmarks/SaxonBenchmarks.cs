// New in the port: the BenchmarkDotNet benchmarks (bench/README.md). Not part of Saxon.
// Copyright (c) the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using BenchmarkDotNet.Attributes;

namespace Sagain.Benchmarks;

/// <summary>Each workload in <c>bench/workloads/workloads.txt</c> as a BenchmarkDotNet case.</summary>
[MemoryDiagnoser]
public class SaxonBenchmarks
{
    private WorkloadRunner? _runner;

    /// <summary>The workloads' names.</summary>
    public static IEnumerable<string> Names => Benchmarks.Workload.All.Select(w => w.Name);

    /// <summary>The workload this case runs.</summary>
    [ParamsSource(nameof(Names))]
    public string Workload { get; set; } = "";

    /// <summary>Compiles the workload and builds its input.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _runner = new WorkloadRunner(Benchmarks.Workload.Named(Workload));
        _runner.Setup();
    }

    /// <summary>Runs the workload, serializing any result to nowhere.</summary>
    [Benchmark]
    public void Run() => _runner!.Run(Stream.Null);
}
