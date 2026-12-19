// Ported from net/sf/saxon/trans/packages/VersionedPackageName.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Style;

namespace Sagain.Trans.Packages;

/// <summary>A package's name and version.</summary>
internal sealed class VersionedPackageName : IEquatable<VersionedPackageName>
{
    /// <summary>Makes the name.</summary>
    /// <param name="packageName">The package's name (a URI).</param>
    /// <param name="version">The version.</param>
    public VersionedPackageName(string packageName, PackageVersion version)
    {
        PackageName = packageName ?? throw new ArgumentNullException(nameof(packageName));
        PackageVersion = version ?? throw new ArgumentNullException(nameof(version));
    }

    /// <summary>Makes the name, parsing the version.</summary>
    /// <param name="packageName">The package's name (a URI).</param>
    /// <param name="version">The version.</param>
    /// <exception cref="XPathException">The version isn't valid (XTSE0020).</exception>
    public VersionedPackageName(string packageName, string version)
        : this(packageName, new PackageVersion(version))
    {
    }

    /// <summary>The package's name.</summary>
    public string PackageName { get; }

    /// <summary>The package's version.</summary>
    public PackageVersion PackageVersion { get; }

    /// <inheritdoc/>
    public override string ToString() => PackageName + " (" + PackageVersion + ")";

    /// <summary>Whether the names are the same and the versions' numbers are.</summary>
    /// <param name="other">The other name.</param>
    public bool EqualsIgnoringSuffix(VersionedPackageName other) =>
        PackageName == (other ?? throw new ArgumentNullException(nameof(other))).PackageName
        && PackageVersion.EqualsIgnoringSuffix(other.PackageVersion);

    /// <inheritdoc/>
    public bool Equals(VersionedPackageName? other) =>
        other is not null && PackageName == other.PackageName && PackageVersion.Equals(other.PackageVersion);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as VersionedPackageName);

    /// <inheritdoc/>
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(PackageName) ^ PackageVersion.GetHashCode();
}
