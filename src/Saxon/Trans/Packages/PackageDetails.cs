// Ported from net/sf/saxon/trans/packages/PackageDetails.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Saxon.Lib;
using Saxon.Om;
using Saxon.Style;

namespace Saxon.Trans.Packages;

/// <summary>
/// What a package library knows of a package: its name and version, and where to get it (a
/// compiled package, or its source).
/// </summary>
public sealed class PackageDetails
{
    /// <summary>Makes the details of a package.</summary>
    /// <param name="nameAndVersion">The package's name and version.</param>
    public PackageDetails(VersionedPackageName nameAndVersion) =>
        NameAndVersion = nameAndVersion ?? throw new ArgumentNullException(nameof(nameAndVersion));

    /// <summary>The package's name and version.</summary>
    public VersionedPackageName NameAndVersion { get; }

    /// <summary>The name in the package's source, if it differs from the registered name; or null.</summary>
    public string? BaseName { get; set; }

    /// <summary>A short name for the package, or null.</summary>
    public string? ShortName { get; set; }

    /// <summary>The compiled package, once it has been compiled; or null.</summary>
    public StylesheetPackage? LoadedPackage { get; set; }

    /// <summary>The package's source, or null.</summary>
    public Source? SourceLocation { get; set; }

    /// <summary>The package exported as a SEF file, or null (loading one isn't ported).</summary>
    public Source? ExportLocation { get; set; }

    /// <summary>The priority among packages of the same name, or <see cref="int.MinValue"/>.</summary>
    public int Priority { get; set; } = int.MinValue;

    /// <summary>The static parameters to compile the package with, or null.</summary>
    public IDictionary<StructuredQName, IGroundedValue>? StaticParams { get; set; }

    /// <summary>The ID of the thread compiling the package, or 0 if none is.</summary>
    public int BeingProcessed { get; set; }
}
