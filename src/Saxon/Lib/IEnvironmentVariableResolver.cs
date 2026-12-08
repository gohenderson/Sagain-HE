// Ported from net/sf/saxon/lib/EnvironmentVariableResolver.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Lib;

/// <summary>Gives <c>fn:environment-variable</c> and <c>fn:available-environment-variables</c> their answers.</summary>
public interface IEnvironmentVariableResolver
{
    /// <summary>The names of the environment variables.</summary>
    /// <returns>The names.</returns>
    ISet<string> GetAvailableEnvironmentVariables();

    /// <summary>An environment variable's value.</summary>
    /// <param name="name">The variable's name.</param>
    /// <returns>The value, or null if there is no such variable.</returns>
    string? GetEnvironmentVariable(string name);
}
