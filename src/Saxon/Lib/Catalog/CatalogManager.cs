// New in the port: looks URIs, system and public identifiers, entities and document types up in
// XML catalogs (OASIS XML Catalogs 1.1), as the xmlresolver library Saxon's Java uses does (its
// org.xmlresolver.XMLResolver lookups, CatalogManager and catalog.query; ARCHITECTURE.md,
// "lib: catalogs").
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Xml;
using Saxon.Functions;
using Saxon.Resource;

namespace Saxon.Lib.Catalog;

/// <summary>
/// Finds what XML catalogs map a URI, or an external identifier, to. The catalogs are the
/// <see cref="ResolverFeatures.CatalogFiles"/>, searched in order, with the catalogs their
/// <c>nextCatalog</c> and <c>delegate…</c> entries name; each is read once.
/// </summary>
/// <remarks>
/// As xmlresolver does, a catalog that can't be found is taken as empty, silently, and one that
/// can't be read or isn't a catalog is taken as empty and reported to <see cref="Logger"/>. Catalogs
/// are read with <see cref="ResourceLoader"/>, so only <c>file:</c> catalogs (SECURITY.md).
/// The lookups give the URI the catalogs map to, or null; nothing is opened.
/// </remarks>
internal sealed class CatalogManager
{
    private readonly Dictionary<ResolverFeature, object?> _features = [];
    private readonly Dictionary<string, EntryCatalog> _loaded = new(StringComparer.Ordinal);
    private readonly object _lock = new();
    private List<string> _catalogFiles = [];

    /// <summary>Where problems with catalogs are reported, as errors: a <see cref="StandardLogger"/>
    /// (standard error) unless set, as in xmlresolver.</summary>
    public Logger Logger
    {
        get => _logger;
        set => _logger = value ?? throw new ArgumentNullException(nameof(value));
    }

    private Logger _logger = new StandardLogger();

    /// <summary>A feature's value.</summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="feature">The feature.</param>
    public T GetFeature<T>(ResolverFeature<T> feature)
    {
        if (feature is null)
        {
            throw new ArgumentNullException(nameof(feature));
        }
        lock (_lock)
        {
            if (ReferenceEquals(feature, ResolverFeatures.CatalogFiles))
            {
                return (T)(object)_catalogFiles.AsReadOnly();
            }
            return _features.TryGetValue(feature, out var value) ? (T)value! : feature.DefaultValue;
        }
    }

    /// <summary>
    /// Sets a feature. Setting <see cref="ResolverFeatures.CatalogFiles"/> replaces the list:
    /// blank names and repeats are left out, and the rest are kept with the characters a URI
    /// can't hold escaped.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="feature">The feature.</param>
    /// <param name="value">The value.</param>
    public void SetFeature<T>(ResolverFeature<T> feature, T value)
    {
        if (feature is null)
        {
            throw new ArgumentNullException(nameof(feature));
        }
        lock (_lock)
        {
            if (ReferenceEquals(feature, ResolverFeatures.CatalogFiles))
            {
                var files = new List<string>();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var cat in (IEnumerable<string>?)value ?? [])
                {
                    if (cat.Trim().Length != 0 && seen.Add(cat.Trim()))
                    {
                        files.Add(CatalogUris.SafePath(cat));
                    }
                }
                _catalogFiles = files;
                return;
            }
            if (value is null)
            {
                throw new ArgumentNullException(nameof(value));
            }
            _features[feature] = value;
        }
    }

    /// <summary>The catalog to search first, as absolute URIs.</summary>
    private List<string> Catalogs()
    {
        var cwd = CatalogUris.CurrentDirectory();
        List<string> files;
        lock (_lock)
        {
            files = [.. _catalogFiles];
        }
        return files.ConvertAll(cat => cwd.Resolve(CatalogUris.NormalizeUri(cat)!).ToString());
    }

    // ---- Lookups (xmlresolver's CatalogManager) ----

    /// <summary>
    /// Looks a URI up in the <c>uri</c>, <c>rewriteURI</c>, <c>uriSuffix</c> and <c>delegateURI</c>
    /// entries. An entry with a nature or purpose matches only a request with the same one, or none.
    /// </summary>
    /// <param name="uri">The URI (or namespace).</param>
    /// <param name="nature">The nature of the resource wanted, or null for any.</param>
    /// <param name="purpose">The purpose it's wanted for, or null for any.</param>
    /// <returns>The URI it's mapped to, or null.</returns>
    public string? LookupUri(string uri, string? nature = null, string? purpose = null) =>
        Search(catalog => LookupUri(catalog, uri, nature, purpose));

    /// <summary>
    /// Looks an external entity up: by its system identifier, then its public identifier, then
    /// (TR9401) its name. A <c>urn:publicid:</c> system or public identifier is taken as the
    /// public identifier it stands for.
    /// </summary>
    /// <param name="entityName">The entity's name, or null.</param>
    /// <param name="systemId">Its system identifier, or null.</param>
    /// <param name="publicId">Its public identifier, or null.</param>
    /// <returns>The URI it's mapped to, or null.</returns>
    public string? LookupEntity(string? entityName, string? systemId, string? publicId)
    {
        var (system, @public) = NormalizeExternalIdentifiers(FixWindows(systemId), publicId);
        @public = CatalogUris.NormalizePublicId(@public);
        return Search(catalog => LookupPublic(catalog, system, @public).Or(() => Named(catalog, EntryKind.Entity, entityName)));
    }

    /// <summary>
    /// Looks a document type's external subset up: by its system identifier, then its public
    /// identifier, then (TR9401) the document type's name.
    /// </summary>
    /// <param name="entityName">The name of the document type, or null.</param>
    /// <param name="systemId">The system identifier, or null.</param>
    /// <param name="publicId">The public identifier, or null.</param>
    /// <returns>The URI it's mapped to, or null.</returns>
    public string? LookupDoctype(string? entityName, string? systemId, string? publicId)
    {
        var (system, @public) = NormalizeExternalIdentifiers(FixWindows(systemId), publicId);
        @public = CatalogUris.NormalizePublicId(@public);
        return Search(catalog => LookupPublic(catalog, system, @public).Or(() => Named(catalog, EntryKind.Doctype, entityName)));
    }

    private string? FixWindows(string? systemId) =>
        systemId is not null && GetFeature(ResolverFeatures.FixWindowsSystemIdentifiers)
            ? CatalogUris.WindowsPathUri(systemId)
            : systemId;

    private (string? SystemId, string? PublicId) NormalizeExternalIdentifiers(string? systemId, string? publicId)
    {
        systemId = CatalogUris.NormalizeUri(systemId);
        if (publicId is not null && publicId.StartsWith("urn:publicid:", StringComparison.Ordinal))
        {
            publicId = CatalogUris.DecodeUrn(publicId);
        }
        if (systemId is not null && systemId.StartsWith("urn:publicid:", StringComparison.Ordinal))
        {
            var decoded = CatalogUris.DecodeUrn(systemId);
            if (publicId is not null && publicId != decoded)
            {
                Logger.LogError("urn:publicid: system identifier differs from public identifier; using public identifier");
            }
            else
            {
                publicId = decoded;
            }
            systemId = null;
        }
        return (systemId, publicId);
    }

    // How a URI is compared with catalog entries: classpath:/ as classpath:, and (MergeHttps)
    // http: as https:.
    private string Compared(string uri)
    {
        if (uri.StartsWith("classpath:/", StringComparison.Ordinal))
        {
            return "classpath:" + uri.Substring(11);
        }
        if (GetFeature(ResolverFeatures.MergeHttps) && uri.StartsWith("http:", StringComparison.Ordinal))
        {
            return "https:" + uri.Substring(5);
        }
        return uri;
    }

    // ---- The search (xmlresolver's QueryCatalog) ----

    // What looking in one catalog gives: a URI, the catalogs to delegate to, or nothing.
    private readonly struct Found(string? uri, List<string>? delegates)
    {
        public static readonly Found Nothing = new(null, null);

        public string? Uri { get; } = uri;

        public List<string>? Delegates { get; } = delegates;

        public bool Resolved => Uri is not null || Delegates is not null;

        public Found Or(Func<Found> next) => Resolved ? this : next();
    }

    // Searches the catalogs: each in turn, with the catalogs its nextCatalog entries name before
    // the rest; a delegation replaces the catalogs still to search with the ones it names.
    private string? Search(Func<EntryCatalog, Found> lookup)
    {
        var catalogs = Catalogs();
        while (catalogs.Count != 0)
        {
            var catalog = Load(catalogs[0]);
            catalogs.RemoveAt(0);
            var found = lookup(catalog);
            if (found.Delegates is not null)
            {
                catalogs = found.Delegates;
                continue;
            }
            var next = new List<string>();
            foreach (var e in catalog.Entries(EntryKind.NextCatalog))
            {
                next.Add(e.Target.ToString());
            }
            next.AddRange(catalogs);
            catalogs = next;
            if (found.Uri is not null)
            {
                return found.Uri;
            }
        }
        return null;
    }

    private static Found Named(EntryCatalog catalog, EntryKind kind, string? name)
    {
        foreach (var entry in catalog.Entries(kind))
        {
            if (entry.Match == name)
            {
                return new Found(entry.Target.ToString(), null);
            }
        }
        return Found.Nothing;
    }

    private Found LookupUri(EntryCatalog catalog, string uri, string? nature, string? purpose)
    {
        var compareUri = Compared(uri);
        var compareNature = nature is null ? null : Compared(nature);
        var comparePurpose = purpose is null ? null : Compared(purpose);
        foreach (var entry in catalog.Entries(EntryKind.Uri))
        {
            if (compareUri == Compared(entry.Match)
                && (nature is null || entry.Nature is null || compareNature == Compared(entry.Nature))
                && (purpose is null || entry.Purpose is null || comparePurpose == Compared(entry.Purpose)))
            {
                return new Found(entry.Target.ToString(), null);
            }
        }
        var rewritten = Rewrite(catalog.Entries(EntryKind.RewriteUri), compareUri, false);
        if (rewritten.Resolved)
        {
            return rewritten;
        }
        var suffix = Longest(catalog.Entries(EntryKind.UriSuffix), compareUri, false, prefix: false);
        if (suffix is not null)
        {
            return new Found(suffix.Target.ToString(), null);
        }
        return Delegate(catalog.Entries(EntryKind.DelegateUri), s => compareUri.StartsWith(Compared(s), StringComparison.Ordinal),
            Compared);
    }

    private Found LookupSystem(EntryCatalog catalog, string systemId)
    {
        var compareSystem = Compared(systemId);
        var ignoreCase = CatalogUris.IgnoreFileSystemCase;
        foreach (var entry in catalog.Entries(EntryKind.System))
        {
            var entrySystem = Compared(entry.Match);
            if (entrySystem == compareSystem
                || (ignoreCase && string.Equals(entrySystem, compareSystem, StringComparison.OrdinalIgnoreCase)))
            {
                return new Found(entry.Target.ToString(), null);
            }
        }
        var rewritten = Rewrite(catalog.Entries(EntryKind.RewriteSystem), compareSystem, ignoreCase);
        if (rewritten.Resolved)
        {
            return rewritten;
        }
        var suffix = Longest(catalog.Entries(EntryKind.SystemSuffix), compareSystem, ignoreCase, prefix: false);
        if (suffix is not null)
        {
            return new Found(suffix.Target.ToString(), null);
        }
        var delegated = Delegate(catalog.Entries(EntryKind.DelegateSystem),
            s => StartsWith(compareSystem, Compared(s), ignoreCase), Compared);
        if (delegated.Resolved)
        {
            return delegated;
        }
        return GetFeature(ResolverFeatures.UriForSystem) ? LookupUri(catalog, systemId, null, null) : Found.Nothing;
    }

    private Found LookupPublic(EntryCatalog catalog, string? systemId, string? publicId)
    {
        if (systemId is not null)
        {
            var found = LookupSystem(catalog, systemId);
            if (found.Resolved)
            {
                return found;
            }
        }
        if (publicId is not null)
        {
            foreach (var entry in catalog.Entries(EntryKind.Public))
            {
                if ((entry.PreferPublic || systemId is null) && entry.Match == publicId)
                {
                    return new Found(entry.Target.ToString(), null);
                }
            }
            var delegates = new List<CatalogEntry>();
            foreach (var e in catalog.Entries(EntryKind.DelegatePublic))
            {
                if (e.PreferPublic || systemId is null)
                {
                    delegates.Add(e);
                }
            }
            return Delegate(delegates, s => publicId.StartsWith(s, StringComparison.Ordinal), s => s);
        }
        return Found.Nothing;
    }

    private static bool StartsWith(string s, string start, bool ignoreCase) =>
        s.StartsWith(start, StringComparison.Ordinal)
        || (ignoreCase && s.StartsWith(start, StringComparison.OrdinalIgnoreCase));

    // The entry whose start (or end) is the longest that matches; the first of equals.
    private CatalogEntry? Longest(IEnumerable<CatalogEntry> entries, string compare, bool ignoreCase, bool prefix)
    {
        CatalogEntry? best = null;
        var bestLength = -1;
        foreach (var entry in entries)
        {
            var match = Compared(entry.Match);
            var matches = prefix
                ? StartsWith(compare, match, ignoreCase)
                : compare.EndsWith(match, StringComparison.Ordinal)
                  || (ignoreCase && compare.EndsWith(match, StringComparison.OrdinalIgnoreCase));
            if (matches && match.Length > bestLength)
            {
                best = entry;
                bestLength = match.Length;
            }
        }
        return best;
    }

    // rewriteURI and rewriteSystem: the longest matching start replaced by the prefix. As in
    // xmlresolver, the rest is taken from the compared form of the URI (https: for http:).
    private Found Rewrite(IEnumerable<CatalogEntry> entries, string compare, bool ignoreCase)
    {
        var rewrite = Longest(entries, compare, ignoreCase, prefix: true);
        if (rewrite is null)
        {
            return Found.Nothing;
        }
        try
        {
            var start = Compared(rewrite.Match);
            return new Found(new JavaUri(rewrite.Target + compare.Substring(start.Length)).ToString(), null);
        }
        catch (FormatException)
        {
            return Found.Nothing;
        }
    }

    // The delegate… entries that match, longest start first (in document order among equals):
    // their catalogs are searched instead of the rest.
    private static Found Delegate(IEnumerable<CatalogEntry> entries, Func<string, bool> matches, Func<string, string> compared)
    {
        var delegated = new List<CatalogEntry>();
        foreach (var entry in entries)
        {
            if (matches(entry.Match))
            {
                var length = compared(entry.Match).Length;
                var pos = 0;
                while (pos < delegated.Count && length <= compared(delegated[pos].Match).Length)
                {
                    pos++;
                }
                delegated.Insert(pos, entry);
            }
        }
        return delegated.Count == 0 ? Found.Nothing : new Found(null, delegated.ConvertAll(e => e.Target.ToString()));
    }

    // ---- Reading catalogs (xmlresolver's XmlLoader) ----

    private EntryCatalog Load(string catalogUri)
    {
        lock (_lock)
        {
            if (_loaded.TryGetValue(catalogUri, out var loaded))
            {
                return loaded;
            }
        }
        var catalog = Read(catalogUri);
        lock (_lock)
        {
            if (_loaded.TryGetValue(catalogUri, out var loaded))
            {
                return loaded;
            }
            _loaded[catalogUri] = catalog;
            return catalog;
        }
    }

    private EntryCatalog Read(string catalogUri)
    {
        Stream stream;
        try
        {
            stream = ResourceLoader.UrlStream(null, catalogUri);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return new EntryCatalog();
        }
        catch (IOException e)
        {
            Logger.LogError("Failed to load catalog: " + catalogUri + ": " + e.Message);
            return new EntryCatalog();
        }
        using (stream)
        {
            try
            {
                return EntryCatalog.Read(stream, JavaUri.Create(catalogUri), GetFeature(ResolverFeatures.PreferPublic),
                    GetFeature(ResolverFeatures.FixWindowsSystemIdentifiers), Logger.LogError);
            }
            catch (Exception e) when (e is XmlException or IOException or ArgumentException)
            {
                Logger.LogError("Failed to load catalog: " + catalogUri + ": " + e.Message);
                return new EntryCatalog();
            }
        }
    }
}
