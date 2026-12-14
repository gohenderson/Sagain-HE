// New in the port: the features of the catalog resolver (Java org.xmlresolver.ResolverFeature,
// from the xmlresolver library Saxon's Java uses; ARCHITECTURE.md, "lib: catalogs").
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Lib.Catalog;

/// <summary>
/// A setting of a <see cref="CatalogManager"/>, named by the URI xmlresolver gives it.
/// </summary>
internal abstract class ResolverFeature
{
    private protected ResolverFeature(string name) => Name = name;

    /// <summary>The feature's URI, as in xmlresolver (for example
    /// <c>http://xmlresolver.org/feature/catalog-files</c>).</summary>
    public string Name { get; }

    /// <summary>The value the feature has until it's set.</summary>
    public abstract object? DefaultObject { get; }

    /// <inheritdoc/>
    public override string ToString() => Name;
}

/// <summary>A setting of a <see cref="CatalogManager"/> with a value of type <typeparamref name="T"/>.</summary>
/// <typeparam name="T">The type of the value.</typeparam>
internal sealed class ResolverFeature<T> : ResolverFeature
{
    internal ResolverFeature(string name, T defaultValue)
        : base(name) => DefaultValue = defaultValue;

    /// <summary>The value the feature has until it's set.</summary>
    public T DefaultValue { get; }

    /// <inheritdoc/>
    public override object? DefaultObject => DefaultValue;
}

/// <summary>The features a <see cref="CatalogManager"/> has (Java <c>org.xmlresolver.ResolverFeature</c>).</summary>
/// <remarks>
/// Only the features that change how catalogs are read and searched are kept. Not ported: the
/// ones about where catalogs come from besides the list (property files, the class path,
/// <c>oasis-xml-catalog</c> processing instructions, catalogs in zip files), how resources are
/// opened (the resolver here only maps URIs; the port reads <c>file:</c> URIs itself, SECURITY.md),
/// RDDL, access restrictions, and logging.
/// </remarks>
internal static class ResolverFeatures
{
    /// <summary>
    /// The catalog files to search, in order: URIs or file names, resolved against the current
    /// directory. None by default (Saxon's Java gives the library an empty list too, so that
    /// <c>./catalog.xml</c> isn't read unless asked for).
    /// </summary>
    public static readonly ResolverFeature<IReadOnlyList<string>> CatalogFiles =
        new("http://xmlresolver.org/feature/catalog-files", []);

    /// <summary>
    /// Whether <c>public</c> entries are used when the system identifier isn't null, for catalogs
    /// with no <c>prefer</c> attribute. True by default.
    /// </summary>
    public static readonly ResolverFeature<bool> PreferPublic =
        new("http://xmlresolver.org/feature/prefer-public", true);

    /// <summary>
    /// Whether a system identifier (an entity's or a DTD's) not found among the <c>system</c>
    /// entries is looked up among the <c>uri</c> entries too. True by default.
    /// </summary>
    public static readonly ResolverFeature<bool> UriForSystem =
        new("http://xmlresolver.org/feature/uri-for-system", true);

    /// <summary>
    /// Whether <c>http:</c> and <c>https:</c> URIs are the same when matched against catalog
    /// entries. True by default.
    /// </summary>
    public static readonly ResolverFeature<bool> MergeHttps =
        new("http://xmlresolver.org/feature/merge-https", true);

    /// <summary>
    /// Whether backslashes in system identifiers are taken as slashes (and a Windows drive
    /// letter as a <c>file:</c> URI). False by default.
    /// </summary>
    public static readonly ResolverFeature<bool> FixWindowsSystemIdentifiers =
        new("http://xmlresolver.org/feature/fix-windows-system-identifiers", false);

    /// <summary>All the features, by name.</summary>
    public static IReadOnlyDictionary<string, ResolverFeature> ByName { get; } = new Dictionary<string, ResolverFeature>(StringComparer.Ordinal)
    {
        [CatalogFiles.Name] = CatalogFiles,
        [PreferPublic.Name] = PreferPublic,
        [UriForSystem.Name] = UriForSystem,
        [MergeHttps.Name] = MergeHttps,
        [FixWindowsSystemIdentifiers.Name] = FixWindowsSystemIdentifiers,
    };
}
