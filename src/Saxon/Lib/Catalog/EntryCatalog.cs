// New in the port: one XML catalog's entries, and reading them from a catalog document (OASIS XML
// Catalogs 1.1, with the TR9401 extension entries), as the xmlresolver library Saxon's Java uses
// reads them (its org.xmlresolver.catalog.entry and loaders.XmlLoader; ARCHITECTURE.md,
// "lib: catalogs").
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Xml;
using Sagain.Functions;
using Sagain.Resource;

namespace Sagain.Lib.Catalog;

/// <summary>The kinds of catalog entry that lookups use.</summary>
internal enum EntryKind
{
    Public,
    System,
    RewriteSystem,
    SystemSuffix,
    DelegatePublic,
    DelegateSystem,
    Uri,
    RewriteUri,
    UriSuffix,
    DelegateUri,
    NextCatalog,
    Doctype,
    Entity,
}

/// <summary>
/// A catalog entry. <see cref="Match"/> is what's compared (a public or system identifier, a
/// URI, the start or end of one, or a name); <see cref="Target"/> is the resolved URI, rewrite
/// prefix or catalog it gives.
/// </summary>
internal sealed class CatalogEntry(EntryKind kind, string match, JavaUri target, bool preferPublic,
    string? nature = null, string? purpose = null)
{
    public EntryKind Kind { get; } = kind;

    public string Match { get; } = match;

    public JavaUri Target { get; } = target;

    public bool PreferPublic { get; } = preferPublic;

    public string? Nature { get; } = nature;

    public string? Purpose { get; } = purpose;
}

/// <summary>The entries of one catalog file, in document order, by kind.</summary>
internal sealed class EntryCatalog
{
    /// <summary>The namespace of OASIS XML catalogs.</summary>
    public const string CatalogNamespace = "urn:oasis:names:tc:entity:xmlns:xml:catalog";

    /// <summary>The namespace of the TR9401 extension entries.</summary>
    public const string Tr9401Namespace = "urn:oasis:names:tc:entity:xmlns:tr9401:catalog";

    /// <summary>The namespace of the RDDL <c>nature</c> and <c>purpose</c> attributes of <c>uri</c> entries.</summary>
    public const string RddlNamespace = "http://www.rddl.org/";

    private static readonly HashSet<string> CatalogElements = new(StringComparer.Ordinal)
    {
        "group", "public", "system", "rewriteSystem", "delegatePublic", "delegateSystem", "uri",
        "rewriteURI", "delegateURI", "nextCatalog", "uriSuffix", "systemSuffix",
    };

    private static readonly HashSet<string> Tr9401Elements = new(StringComparer.Ordinal)
    {
        "doctype", "document", "dtddecl", "entity", "linktype", "notation", "sgmldecl",
    };

    private static readonly IReadOnlyList<CatalogEntry> None = [];

    private readonly Dictionary<EntryKind, List<CatalogEntry>> _entries = [];

    /// <summary>The entries of a kind, in document order.</summary>
    /// <param name="kind">The kind.</param>
    public IReadOnlyList<CatalogEntry> Entries(EntryKind kind) =>
        _entries.TryGetValue(kind, out var list) ? list : None;

    private void Add(CatalogEntry entry)
    {
        if (!_entries.TryGetValue(entry.Kind, out var list))
        {
            _entries[entry.Kind] = list = [];
        }
        list.Add(entry);
    }

    /// <summary>
    /// Reads a catalog document. A document that isn't a catalog gives an empty catalog, and an
    /// entry without the attributes it needs is left out; both are reported to the log.
    /// </summary>
    /// <param name="input">The document.</param>
    /// <param name="catalogUri">Its absolute URI.</param>
    /// <param name="preferPublic">Whether <c>public</c> entries are used when there's a system
    /// identifier too, unless a <c>prefer</c> attribute says otherwise.</param>
    /// <param name="fixWindows">Whether backslashes in system identifiers are made slashes.</param>
    /// <param name="log">Where errors are reported.</param>
    /// <exception cref="XmlException">The document isn't well-formed.</exception>
    public static EntryCatalog Read(Stream input, JavaUri catalogUri, bool preferPublic, bool fixWindows, Action<string> log)
    {
        var catalog = new EntryCatalog();
        var settings = new XmlReaderSettings
        {
            // A catalog's DOCTYPE names the OASIS DTD, which isn't needed or fetched.
            DtdProcessing = DtdProcessing.Ignore,
            XmlResolver = null,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true,
        };
        JavaCharsets.RegisterCodePages();
        using var reader = XmlReader.Create(input, settings, catalogUri.ToString());
        var lineInfo = reader as IXmlLineInfo;
        // What each open element gives its children: whether they're read, their base URI and
        // their prefer setting.
        var stack = new Stack<(bool Active, JavaUri BaseUri, bool PreferPublic)>();
        var root = true;
        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.EndElement)
            {
                stack.Pop();
                continue;
            }
            if (reader.NodeType != XmlNodeType.Element)
            {
                continue;
            }
            var empty = reader.IsEmptyElement;
            (bool Active, JavaUri BaseUri, bool PreferPublic) frame;
            if (root)
            {
                root = false;
                var prefer = preferPublic;
                var active = reader.NamespaceURI == CatalogNamespace && reader.LocalName == "catalog";
                if (active)
                {
                    var preferAtt = reader.GetAttribute("prefer");
                    if (preferAtt is not null)
                    {
                        prefer = preferAtt == "public";
                        if (preferAtt is not "public" and not "system")
                        {
                            log("Prefer on " + reader.LocalName + " is neither 'system' nor 'public': " + preferAtt);
                        }
                    }
                }
                else
                {
                    log("Catalog document is not an XML Catalog (ignored): " + reader.Name);
                }
                var xmlBase = reader.GetAttribute("xml:base");
                frame = (active, xmlBase is null ? catalogUri : CatalogUris.Resolve(catalogUri, xmlBase), prefer);
            }
            else
            {
                var parent = stack.Peek();
                var ns = reader.NamespaceURI;
                var name = reader.LocalName;
                if (parent.Active
                    && ((ns == CatalogNamespace && (CatalogElements.Contains(name) || Tr9401Elements.Contains(name)))
                        || (ns == Tr9401Namespace && Tr9401Elements.Contains(name))))
                {
                    frame = catalog.ReadEntry(reader, parent.BaseUri, parent.PreferPublic, fixWindows, entryError);
                }
                else
                {
                    if (parent.Active && (ns == CatalogNamespace || ns == Tr9401Namespace))
                    {
                        log("Unexpected catalog element (ignored): " + name);
                    }
                    frame = (false, parent.BaseUri, parent.PreferPublic);
                }
            }
            if (!empty)
            {
                stack.Push(frame);
            }
        }
        return catalog;

        void entryError(string message)
        {
            var at = catalogUri.ToString();
            if (lineInfo is not null && lineInfo.LineNumber > 0)
            {
                at += ":" + lineInfo.LineNumber;
                if (lineInfo.LinePosition > 0)
                {
                    at += ":" + lineInfo.LinePosition;
                }
            }
            log(at + ":" + message);
        }
    }

    // Reads an entry (the reader is on its start tag) and gives what its children get.
    private (bool, JavaUri, bool) ReadEntry(XmlReader reader, JavaUri parentBase, bool preferPublic, bool fixWindows,
        Action<string> error)
    {
        var name = reader.LocalName;
        var xmlBase = reader.GetAttribute("xml:base");
        var baseUri = xmlBase is null ? parentBase : CatalogUris.Resolve(parentBase, xmlBase);
        string? att(string n) => reader.GetAttribute(n);
        string? system(string n)
        {
            var s = att(n);
            return s is not null && fixWindows ? s.Replace('\\', '/') : s;
        }
        // The classpath: scheme is written two ways; xmlresolver compares the short one.
        static string cp(string s) => s.StartsWith("classpath:/", StringComparison.Ordinal) ? "classpath:" + s.Substring(11) : s;
        void add(EntryKind kind, string? match, string? target, string missing, string? nature = null, string? purpose = null)
        {
            if (match is null || target is null)
            {
                error("Invalid " + missing);
                return;
            }
            Add(new CatalogEntry(kind, match, CatalogUris.Resolve(baseUri, target), preferPublic, nature, purpose));
        }
        switch (name)
        {
            case "group":
                var prefer = att("prefer");
                if (prefer is not null)
                {
                    preferPublic = prefer == "public";
                    if (prefer is not "public" and not "system")
                    {
                        error("Prefer on " + name + " is neither 'system' nor 'public': " + prefer);
                    }
                }
                break;
            case "public":
                add(EntryKind.Public, CatalogUris.NormalizePublicId(att("publicId")), att("uri"),
                    "public entry (missing publicId or uri attribute)");
                break;
            case "system":
                var systemId = system("systemId");
                add(EntryKind.System, systemId is null ? null : cp(systemId), att("uri"),
                    "system entry (missing systemId or uri attribute)");
                break;
            case "rewriteSystem":
                var start = system("systemIdStartString");
                add(EntryKind.RewriteSystem, start is null ? null : cp(start), att("rewritePrefix"),
                    "rewriteSystem entry (missing systemIdStartString or prefix attribute)");
                break;
            case "systemSuffix":
                add(EntryKind.SystemSuffix, system("systemIdSuffix"), att("uri"),
                    "systemSuffix entry (missing systemIdSuffix or uri attribute)");
                break;
            case "delegatePublic":
                add(EntryKind.DelegatePublic, CatalogUris.NormalizePublicId(att("publicIdStartString")), att("catalog"),
                    "delegatePublic entry (missing publicIdStartString or catalog attribute)");
                break;
            case "delegateSystem":
                var delegateStart = system("systemIdStartString");
                add(EntryKind.DelegateSystem, delegateStart is null ? null : cp(delegateStart), att("catalog"),
                    "delegateSystem entry (missing systemIdStartString or catalog attribute)");
                break;
            case "uri":
                var uriName = att("name");
                add(EntryKind.Uri, uriName is null ? null : cp(uriName), att("uri"),
                    "uri entry (missing name or uri attribute)",
                    reader.GetAttribute("nature", RddlNamespace), reader.GetAttribute("purpose", RddlNamespace));
                break;
            case "uriSuffix":
                add(EntryKind.UriSuffix, att("uriSuffix"), att("uri"),
                    "uriSuffix entry (missing uriStartString or uri attribute)");
                break;
            case "rewriteURI":
                var uriStart = att("uriStartString");
                add(EntryKind.RewriteUri, uriStart is null ? null : cp(uriStart), att("rewritePrefix"),
                    "rewriteURI entry (missing uriStartString or prefix attribute)");
                break;
            case "delegateURI":
                var delegateUriStart = att("uriStartString");
                add(EntryKind.DelegateUri, delegateUriStart is null ? null : cp(delegateUriStart), att("catalog"),
                    "delegateURI entry (missing uriStartString or catalog attribute)");
                break;
            case "nextCatalog":
                add(EntryKind.NextCatalog, "", att("catalog"), "nextCatalog entry (missing catalog attribute)");
                break;
            case "doctype":
                add(EntryKind.Doctype, att("name"), att("uri"), "doctype entry (missing name or uri attribute)");
                break;
            case "entity":
                add(EntryKind.Entity, att("name"), att("uri"), "entity entry (missing name or uri attribute)");
                break;
            default:
                // document, dtddecl, linktype, notation and sgmldecl: read by xmlresolver, but no
                // lookup the resolver makes uses them.
                break;
        }
        return (true, baseUri, preferPublic);
    }
}
