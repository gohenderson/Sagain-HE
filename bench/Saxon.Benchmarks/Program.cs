// New in the port: the benchmarks' entry point (bench/README.md). Not part of Saxon.
// Copyright (c) the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using BenchmarkDotNet.Running;

namespace Sagain.Benchmarks;

/// <summary>
/// <c>compare [--warmup s] [--measure s] [workload ...]</c> times the workloads the way the Java
/// harness does; anything else goes to BenchmarkDotNet (for example <c>--filter *</c>), in process
/// (BenchmarkDotNet 0.15 can't yet build a separate process for .NET 11).
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "compare")
        {
            return Compare.Run(args[1..]);
        }
        if (!args.Contains("--inProcess", StringComparer.OrdinalIgnoreCase) && !args.Contains("-i"))
        {
            args = [.. args, "--inProcess"];
        }
        BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
        return 0;
    }
}
