// Ported from net/sf/saxon/trans/packages/UsePack.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Api;
using Sagain.Style;

namespace Sagain.Trans.Packages;

/// <summary>What an <c>xsl:use-package</c> asks for: a package name and the versions it accepts.</summary>
internal sealed class UsePack
{
    /// <summary>Makes the request.</summary>
    /// <param name="name">The package's name.</param>
    /// <param name="version">The <c>package-version</c> attribute, or null for any.</param>
    /// <param name="location">Where the request is.</param>
    /// <exception cref="XPathException">A version isn't valid (XTSE0020).</exception>
    public UsePack(string name, string? version, ILocation location)
    {
        PackageName = name;
        Ranges = new PackageVersionRanges(version ?? "*");
        Location = location;
    }

    /// <summary>The package's name.</summary>
    public string PackageName { get; }

    /// <summary>The versions accepted.</summary>
    public PackageVersionRanges Ranges { get; }

    /// <summary>Where the request is.</summary>
    public ILocation Location { get; }
}
