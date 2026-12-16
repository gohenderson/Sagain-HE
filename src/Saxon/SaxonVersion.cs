// Ported from net/sf/saxon/Version.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain;

/// <summary>
/// The version of Saxon this library is, and how it names itself (Java: <c>Version</c>; renamed so
/// it doesn't clash with <see cref="System.Version"/>).
/// </summary>
internal static class SaxonVersion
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

    /// <summary>
    /// The platform's letters, as Saxonica's own .NET product has them: "CS" (the Java: "J"). The
    /// port doesn't put them in its name, as "SaxonCS-HE" is Saxonica's product: see
    /// <see cref="PortName"/>.
    /// </summary>
    public const string SoftwarePlatform = "CS";

    /// <summary>
    /// The name this port goes by, in its product title and its messages: "Sagain-HE". The Java
    /// names itself "SaxonJ-HE" (and Saxonica's own .NET product "SaxonCS-HE"); this port is
    /// neither, so it doesn't use their names.
    /// </summary>
    public const string PortName = "Sagain-HE";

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

    /// <summary>
    /// How the product names itself, for example when run with <c>-t</c>: "Sagain-HE 13.1 (a C#
    /// port of Saxon-HE 13.1)". The Java's is "SaxonJ-HE 13.1 from Saxonica"; this port isn't
    /// Saxonica's, so it names itself and the Saxon it ports.
    /// </summary>
    public static string ProductTitle { get; } =
        $"{PortName} {ProductVersion} (a C# port of {ProductNameTitleCase}-{SoftwareEdition} {ProductVersion})";
}
