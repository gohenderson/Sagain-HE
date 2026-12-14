// Ported from net/sf/saxon/lib/StandardEnvironmentVariableResolver.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Lib;

/// <summary>The process's environment variables (the Java's <c>System.getenv</c>).</summary>
internal class StandardEnvironmentVariableResolver : IEnvironmentVariableResolver
{
    /// <inheritdoc/>
    public ISet<string> GetAvailableEnvironmentVariables()
    {
        var names = new HashSet<string>();
        foreach (var k in Environment.GetEnvironmentVariables().Keys)
        {
            names.Add(k.ToString()!);
        }
        return names;
    }

    /// <inheritdoc/>
    public string? GetEnvironmentVariable(string name) => Environment.GetEnvironmentVariable(name);
}
