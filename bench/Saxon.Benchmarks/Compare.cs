// New in the port: times the workloads the way bench/java/SaxonBench.java does, so the port
// and the Java can be compared (bench/README.md). Not part of Saxon.
// Copyright (c) the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;

namespace Sagain.Benchmarks;

/// <summary>
/// For each workload: set it up, run it once into memory (its time is "first"; the output's
/// SHA-256 shows both engines did the same work), warm up for at least <c>warmup</c> seconds
/// and 5 runs, then time runs for at least <c>measure</c> seconds and 10 runs (and count the bytes
/// they allocate). Prints one tab-separated line per workload. bench/java/SaxonBench.java does exactly the same.
/// </summary>
internal static class Compare
{
    public static int Run(string[] args)
    {
        double warmup = 3, measure = 5;
        var only = new List<string>();
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--warmup": warmup = double.Parse(args[++i], CultureInfo.InvariantCulture); break;
                case "--measure": measure = double.Parse(args[++i], CultureInfo.InvariantCulture); break;
                default: only.Add(args[i]); break;
            }
        }
        Console.WriteLine($"# engine\t.NET {Environment.Version} {WorkloadRunner.Engine}; {Environment.ProcessorCount} CPUs; {System.Runtime.InteropServices.RuntimeInformation.OSDescription}");
        Console.WriteLine("# workload\tfirst_ms\tmedian_ms\tmean_ms\tmin_ms\truns\talloc_kb\toutput_bytes\toutput_sha256");
        foreach (var workload in Workload.All.Where(w => only.Count == 0 || only.Contains(w.Name)))
        {
            var runner = new WorkloadRunner(workload);
            runner.Setup();
            var memory = new MemoryStream();
            var clock = Stopwatch.StartNew();
            runner.Run(memory);
            var first = clock.Elapsed.TotalMilliseconds;
            var sha = Convert.ToHexString(SHA256.HashData(memory.ToArray())).ToLowerInvariant();

            Loop(runner, warmup, 5);
            var allocated = GC.GetAllocatedBytesForCurrentThread();
            var times = Loop(runner, measure, 10);
            var allocKb = (GC.GetAllocatedBytesForCurrentThread() - allocated) / 1024.0 / times.Count;
            times.Sort();
            Console.WriteLine(string.Join("\t",
                workload.Name, F(first), F(times[times.Count / 2]), F(times.Average()), F(times[0]),
                times.Count, F(allocKb), memory.Length, sha));
        }
        return 0;
    }

    private static List<double> Loop(WorkloadRunner runner, double seconds, int minRuns)
    {
        var times = new List<double>();
        var total = Stopwatch.StartNew();
        while (times.Count < minRuns || total.Elapsed.TotalSeconds < seconds)
        {
            var clock = Stopwatch.StartNew();
            runner.Run(Stream.Null);
            times.Add(clock.Elapsed.TotalMilliseconds);
        }
        return times;
    }

    private static string F(double ms) => ms.ToString("0.000", CultureInfo.InvariantCulture);
}
