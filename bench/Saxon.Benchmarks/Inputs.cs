// New in the port: the benchmarks' input documents (bench/README.md). Not part of Saxon.
// Copyright (c) the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Api;

namespace Saxon.Benchmarks;

/// <summary>
/// The input documents, made by <c>gen-auction.xq</c> and <c>gen-book.xq</c> and kept in
/// <c>bench/.data</c>, which the Java harness shares, so both read the same bytes (and both
/// engines generate the same bytes anyway: the harnesses print their SHA-256).
/// </summary>
public static class Inputs
{
    private static readonly Dictionary<string, byte[]> Cache = [];

    /// <summary>The input's bytes, generating them the first time.</summary>
    public static byte[] Bytes(string name)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(name, out var cached))
            {
                return cached;
            }
            var dataFolder = Path.Combine(Workload.Folder, "..", ".data");
            var path = Path.Combine(dataFolder, name + ".xml");
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(dataFolder);
                var processor = new Processor(false);
                var query = processor.NewXQueryCompiler()
                    .Compile(File.ReadAllText(Path.Combine(Workload.Folder, $"gen-{name}.xq")));
                var temp = path + ".tmp";
                using (var output = File.Create(temp))
                {
                    query.Load().Run(processor.NewSerializer(output));
                }
                File.Move(temp, path, overwrite: true);
            }
            var bytes = File.ReadAllBytes(path);
            Cache[name] = bytes;
            return bytes;
        }
    }
}
