// New in the port: the benchmark workloads (bench/README.md). Not part of Saxon.
// Copyright (c) the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Benchmarks;

/// <summary>One line of <c>bench/workloads/workloads.txt</c>.</summary>
/// <param name="Name">The workload's name.</param>
/// <param name="Kind"><c>parse</c>, <c>xpath</c>, <c>xquery</c>, <c>xslt</c>, <c>compile-xquery</c> or <c>compile-xslt</c>.</param>
/// <param name="File">The query, expression or stylesheet, relative to the workloads folder; null for <c>parse</c>.</param>
/// <param name="Input">The input document (<c>auction</c> or <c>book</c>), or null.</param>
public sealed record Workload(string Name, string Kind, string? File, string? Input)
{
    /// <summary>The folder that holds <c>workloads.txt</c>: <c>SAGAIN_BENCH_WORKLOADS</c>, or
    /// <c>bench/workloads</c> found above the running program.</summary>
    public static string Folder { get; } = FindFolder();

    /// <summary>The workloads in <c>workloads.txt</c>, in order.</summary>
    public static IReadOnlyList<Workload> All { get; } = Load(Folder);

    /// <summary>The workload with this name.</summary>
    public static Workload Named(string name) =>
        All.FirstOrDefault(w => w.Name == name) ?? throw new ArgumentException($"No workload {name}", nameof(name));

    private static List<Workload> Load(string folder) =>
        System.IO.File.ReadLines(Path.Combine(folder, "workloads.txt"))
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith('#'))
            .Select(line => line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .Select(f => new Workload(f[0], f[1], f[2] == "-" ? null : f[2], f[3] == "-" ? null : f[3]))
            .ToList();

    private static string FindFolder()
    {
        var fromEnvironment = Environment.GetEnvironmentVariable("SAGAIN_BENCH_WORKLOADS");
        if (!string.IsNullOrEmpty(fromEnvironment))
        {
            return Path.GetFullPath(fromEnvironment);
        }
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "bench", "workloads");
            if (System.IO.File.Exists(Path.Combine(candidate, "workloads.txt")))
            {
                return candidate;
            }
        }
        throw new DirectoryNotFoundException("Can't find bench/workloads; set SAGAIN_BENCH_WORKLOADS");
    }
}
