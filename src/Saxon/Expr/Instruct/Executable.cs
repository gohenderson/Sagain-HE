// Ported from net/sf/saxon/expr/instruct/Executable.java (in part) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Api;

namespace Saxon.Expr.Instruct;

/// <summary>
/// A compiled query, stylesheet or XPath expression as a whole: the run-time information
/// shared by all its parts.
/// </summary>
/// <remarks>
/// Not yet ported: the function library, character maps, output properties, query library
/// modules, global parameters and the global context requirement, which come with functions,
/// serialization, XQuery and XSLT.
/// </remarks>
public class Executable
{
    private readonly List<PackageData> _packages = [];

    /// <summary>An executable for a configuration.</summary>
    /// <param name="config">The configuration.</param>
    public Executable(Configuration config)
    {
        Configuration = config ?? throw new ArgumentNullException(nameof(config));
    }

    /// <summary>The configuration.</summary>
    public Configuration Configuration { get; set; }

    /// <summary>The top-level package.</summary>
    public PackageData? TopLevelPackage { get; set; }

    /// <summary>Adds a package.</summary>
    /// <param name="data">The package.</param>
    public void AddPackage(PackageData data) => _packages.Add(data);

    /// <summary>The packages added.</summary>
    public IEnumerable<PackageData> Packages => _packages;

    /// <summary>The library containing all the functions available at run time (for <c>function-lookup()</c>, for example).</summary>
    public Functions.FunctionLibraryList? FunctionLibrary { get; set; }

    /// <summary>The host language.</summary>
    public HostLanguage HostLanguage { get; set; }

    /// <summary>Whether the executable is schema-aware.</summary>
    public bool IsSchemaAware { get; set; }
}
