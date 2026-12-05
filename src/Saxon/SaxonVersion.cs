// Ported from net/sf/saxon/Version.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon;

/// <summary>
/// The version of Saxon this library is, and how it names itself (Java: <c>Version</c>; renamed so
/// it doesn't clash with <see cref="System.Version"/>).
/// </summary>
public static class SaxonVersion
{
    // The Java original's values for 13.1.
    private const int MajorVersion = 13;
    private const int MinorVersion = 1;
    private const int Build = 0x9d0b60c;

    /// <summary>The product's name, as the XSLT system property <c>xsl:product-name</c> gives it: "SAXON".</summary>
    public const string ProductName = "SAXON";

    /// <summary>The product's name in title case: "Saxon".</summary>
    public const string ProductNameTitleCase = "Saxon";

    /// <summary>
    /// The product's vendor, as <c>xsl:vendor</c> gives it: "Saxonica". This port is not
    /// Saxonica's, but keeps the value so stylesheets that test it behave the same.
    /// </summary>
    public const string ProductVendor = "Saxonica";

    /// <summary>The vendor's web site, as <c>xsl:vendor-url</c> gives it.</summary>
    public const string WebSiteAddress = "https://www.saxonica.com/";

    /// <summary>The edition: "HE" (Home Edition).</summary>
    public const string SoftwareEdition = "HE";

    /// <summary>The platform: "CS" for C#, as Saxonica's own .NET product says.</summary>
    public const string SoftwarePlatform = "CS";

    /// <summary>The version as people see it: "13.1".</summary>
    public static string ProductVersion { get; } = $"{MajorVersion}.{MinorVersion}";

    /// <summary>The edition and version, for example "HE 13.1".</summary>
    public static string ProductVariantAndVersion(string edition) => $"{edition} {ProductVersion}";

    /// <summary>The version's parts: major, minor and build.</summary>
    public static IReadOnlyList<int> StructuredVersionNumber { get; } = [MajorVersion, MinorVersion, Build];

    /// <summary>The release date of this maintenance release (a date, at midnight; <c>DateTime</c>, not <c>DateOnly</c>, which .NET Framework lacks).</summary>
    public static DateTime ReleaseDate { get; } = new(2026, 10, 15);

    /// <summary>The release date of the major release (13.0), as for <see cref="ReleaseDate"/>.</summary>
    public static DateTime MajorReleaseDate { get; } = new(2026, 5, 28);

    /// <summary>How the product names itself when run with <c>-t</c>: "SaxonCS-HE 13.1 from Saxonica".</summary>
    public static string ProductTitle { get; } =
        $"{ProductNameTitleCase}{SoftwarePlatform}-{SoftwareEdition} {ProductVersion} from Saxonica";
}
