// New in the port: the entry point of the other engines' harnesses (bench/README.md). Not part
// of Saxon.
// Copyright (c) the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Benchmarks;

/// <summary>
/// <c>[--warmup s] [--measure s] [workload ...]</c> times the workloads on another .NET engine
/// the way the port's and the Java's harnesses do (Compare.cs).
/// </summary>
internal static class Program
{
    private static int Main(string[] args) => Compare.Run(args.Length > 0 && args[0] == "compare" ? args[1..] : args);
}
