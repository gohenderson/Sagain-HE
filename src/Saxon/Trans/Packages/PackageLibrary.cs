// Ported from net/sf/saxon/trans/packages/PackageLibrary.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using System.Text;
using Sagain.Style;

namespace Sagain.Trans.Packages;

/// <summary>
/// The packages that <c>xsl:use-package</c> can find, by name and version: compiled packages,
/// and packages whose source is compiled the first time they are used.
/// </summary>
internal class PackageLibrary
{
    private readonly object _lock = new();
    private readonly Configuration _config;
    private readonly Dictionary<string, List<PackageVersion>> _packageVersions = [];
    private readonly Dictionary<VersionedPackageName, PackageDetails> _packages = [];

    /// <summary>Makes an empty library.</summary>
    /// <param name="compilerInfo">The options used to compile packages from source.</param>
    public PackageLibrary(CompilerInfo compilerInfo)
    {
        CompilerInfo = compilerInfo ?? throw new ArgumentNullException(nameof(compilerInfo));
        _config = compilerInfo.Configuration;
    }

    /// <summary>Makes a copy of a library.</summary>
    /// <param name="library">The library to copy.</param>
    public PackageLibrary(PackageLibrary library)
    {
        if (library is null)
        {
            throw new ArgumentNullException(nameof(library));
        }
        foreach (var entry in library._packageVersions)
        {
            _packageVersions[entry.Key] = entry.Value;
        }
        foreach (var entry in library._packages)
        {
            _packages[entry.Key] = entry.Value;
        }
        CompilerInfo = library.CompilerInfo;
        _config = library._config;
    }

    /// <summary>Makes a library of the packages in some files.</summary>
    /// <param name="info">The options used to compile the packages.</param>
    /// <param name="files">The packages' source files.</param>
    /// <exception cref="XPathException">A file gives no package name.</exception>
    public PackageLibrary(CompilerInfo info, IEnumerable<FileInfo> files)
        : this(info)
    {
        foreach (var file in files ?? throw new ArgumentNullException(nameof(files)))
        {
            AddPackage(file);
        }
    }

    /// <summary>The options used to compile packages from source.</summary>
    public CompilerInfo CompilerInfo { get; }

    /// <summary>Adds a compiled package.</summary>
    /// <param name="packageIn">The package.</param>
    public void AddPackage(StylesheetPackage packageIn)
    {
        if (packageIn is null)
        {
            throw new ArgumentNullException(nameof(packageIn));
        }
        var name = packageIn.PackageName;
        if (name is not null)
        {
            var details = new PackageDetails(new VersionedPackageName(name, packageIn.PackageVersion))
            {
                LoadedPackage = packageIn,
            };
            AddPackage(details);
        }
    }

    /// <summary>Adds a package, compiled or not.</summary>
    /// <param name="details">The package's details.</param>
    public void AddPackage(PackageDetails details)
    {
        if (details is null)
        {
            throw new ArgumentNullException(nameof(details));
        }
        lock (_lock)
        {
            var vp = details.NameAndVersion;
            if (!_packageVersions.TryGetValue(vp.PackageName, out var versions))
            {
                versions = [];
                _packageVersions[vp.PackageName] = versions;
            }
            versions.Add(vp.PackageVersion);
            _packages[vp] = details;
        }
    }

    /// <summary>Adds the package whose source is in a file.</summary>
    /// <param name="file">The file.</param>
    /// <exception cref="XPathException">The file gives no package name.</exception>
    public void AddPackage(FileInfo file)
    {
        if (file is null)
        {
            throw new ArgumentNullException(nameof(file));
        }
        var inspector = new PackageInspector();
        var details = inspector.GetPackageDetails(file, _config);
        if (details is null)
        {
            var message = "Unable to get package name and version for file " + file.Name;
            var diagnostics = inspector.Diagnostics;
            if (diagnostics is not null)
            {
                message += " (" + diagnostics + ")";
            }
            throw new XPathException(message);
        }
        AddPackage(details);
    }

    /// <summary>
    /// Finds the package of a name with a version in some ranges: of those with the highest
    /// priority, the highest version.
    /// </summary>
    /// <param name="name">The package's name.</param>
    /// <param name="ranges">The versions accepted.</param>
    /// <returns>The package's details, or null if there's none.</returns>
    public PackageDetails? FindPackage(string name, PackageVersionRanges ranges)
    {
        if (ranges is null)
        {
            throw new ArgumentNullException(nameof(ranges));
        }
        lock (_lock)
        {
            var candidates = new List<PackageDetails>();
            if (!_packageVersions.TryGetValue(name, out var available))
            {
                return null;
            }
            var maxPriority = int.MinValue;
            foreach (var pv in available)
            {
                var details = _packages[new VersionedPackageName(name, pv)];
                if (ranges.Contains(pv) && !candidates.Contains(details))
                {
                    candidates.Add(details);
                    if (details.Priority > maxPriority)
                    {
                        maxPriority = details.Priority;
                    }
                }
            }
            if (candidates.Count == 0)
            {
                return null;
            }
            if (candidates.Count == 1)
            {
                return candidates[0];
            }
            PackageDetails? highest = null;
            foreach (var details in candidates)
            {
                var pv = details.NameAndVersion.PackageVersion;
                var eligible = maxPriority == int.MinValue || (details.Priority != int.MinValue && details.Priority == maxPriority);
                if (eligible && (highest is null || pv.CompareTo(highest.NameAndVersion.PackageVersion) > 0))
                {
                    highest = details;
                }
            }
            return highest;
        }
    }

    /// <summary>Finds the package with a short name.</summary>
    /// <param name="shortName">The short name.</param>
    /// <returns>The package's details, or null.</returns>
    /// <exception cref="InvalidOperationException">Two packages have the short name.</exception>
    public PackageDetails? FindDetailsForAlias(string shortName)
    {
        if (shortName is null)
        {
            throw new ArgumentNullException(nameof(shortName));
        }
        lock (_lock)
        {
            PackageDetails? selected = null;
            foreach (var details in _packages.Values)
            {
                if (shortName == details.ShortName)
                {
                    if (selected is not null)
                    {
                        throw new InvalidOperationException("Non-unique shortName in package library: " + shortName);
                    }
                    selected = details;
                }
            }
            return selected;
        }
    }

    /// <summary>The compiled package, compiling it from its source if need be.</summary>
    /// <param name="details">The package's details.</param>
    /// <param name="disallowed">The packages that use this one, directly or not (to catch cycles).</param>
    /// <returns>The package, or null if there's no way to get it.</returns>
    /// <exception cref="XPathException">The package has errors, or
    /// there is a cycle of dependencies (XTSE3005).</exception>
    public StylesheetPackage? ObtainLoadedPackage(PackageDetails details, IList<VersionedPackageName> disallowed)
    {
        if (details is null)
        {
            throw new ArgumentNullException(nameof(details));
        }
        if (details.LoadedPackage is not null)
        {
            return details.LoadedPackage;
        }
        if (details.ExportLocation is not null)
        {
            TestForCycles(details, disallowed);
            details.BeingProcessed = Environment.CurrentManagedThreadId;
            var input = details.ExportLocation;
            var loader = _config.MakePackageLoader();
            var pack = loader.LoadPackage(input);
            CheckNameAndVersion(pack, details);
            details.LoadedPackage = pack;
            details.BeingProcessed = 0;
            return pack;
        }
        if (details.SourceLocation is not null)
        {
            TestForCycles(details, disallowed);
            details.BeingProcessed = Environment.CurrentManagedThreadId;
            var compilation = new Compilation(_config, CompilerInfo);
            compilation.UsingPackages = disallowed;
            compilation.ExpectedNameAndVersion = details.NameAndVersion;
            compilation.ClearParameters();
            compilation.IsLibraryPackage = true;
            if (details.StaticParams is not null)
            {
                foreach (var entry in details.StaticParams)
                {
                    compilation.SetParameter(entry.Key, entry.Value);
                }
            }
            PrincipalStylesheetModule psm;
            try
            {
                psm = compilation.CompilePackage(details.SourceLocation);
            }
            finally
            {
                details.BeingProcessed = 0;
            }
            if (compilation.ErrorCount > 0)
            {
                throw new XPathException("Errors found in package " + details.NameAndVersion.PackageName);
            }
            var styPack = psm.StylesheetPackage;
            CheckNameAndVersion(styPack, details);
            details.LoadedPackage = styPack;
            return styPack;
        }
        return null;
    }

    private static void TestForCycles(PackageDetails details, IList<VersionedPackageName> disallowed)
    {
        if (details.BeingProcessed == Environment.CurrentManagedThreadId)
        {
            var buffer = new StringBuilder(1024);
            foreach (var n in disallowed)
            {
                buffer.Append(n.PackageName);
                buffer.Append(", ");
            }
            buffer.Append("and ");
            buffer.Append(details.NameAndVersion.PackageName);
            throw new XPathException("There is a cycle of package dependencies involving " + buffer, "XTSE3005");
        }
    }

    private static void CheckNameAndVersion(StylesheetPackage pack, PackageDetails details)
    {
        var storedName = pack.PackageName;
        if (details.BaseName is not null)
        {
            if (details.BaseName != storedName)
            {
                throw new XPathException("Base name of package (" + details.BaseName +
                                         ") does not match the value in the XSLT source (" + storedName + ")");
            }
        }
        else if (details.NameAndVersion.PackageName != storedName)
        {
            throw new XPathException("Registered name of package (" + details.NameAndVersion.PackageName +
                                     ") does not match the value in the XSLT source (" + storedName + ")");
        }
        var actualVersion = pack.PackageVersion;
        if (!actualVersion.Equals(details.NameAndVersion.PackageVersion))
        {
            throw new XPathException("Registered version number of package (" + details.NameAndVersion.PackageVersion +
                                     ") does not match the value in the XSLT source (" + actualVersion + ")");
        }
    }

    /// <summary>The packages compiled so far.</summary>
    public IList<StylesheetPackage> Packages
    {
        get
        {
            lock (_lock)
            {
                var result = new List<StylesheetPackage>();
                foreach (var details in _packages.Values)
                {
                    if (details.LoadedPackage is not null)
                    {
                        result.Add(details.LoadedPackage);
                    }
                }
                return result;
            }
        }
    }
}
