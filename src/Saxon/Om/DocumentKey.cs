// Ported from net/sf/saxon/om/DocumentKey.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;

namespace Saxon.Om;

/// <summary>
/// The key of a document in a <see cref="DocumentPool"/>: its absolute URI, compared after
/// normalizing <c>file:</c> URIs, so that <c>file:///a/./b.xml</c> and <c>file:/a/b.xml</c>
/// are the same document.
/// </summary>
/// <remarks>
/// A key can also carry the name and version of the XSLT package whose space-stripping rules
/// applied, so that a document stripped by a used package's rules is kept apart.
/// </remarks>
public sealed class DocumentKey : IEquatable<DocumentKey>
{
    /// <summary>
    /// Whether file names are compared case-blind, as on Windows (Java: whether
    /// <c>new File("a")</c> equals <c>new File("A")</c>).
    /// </summary>
    public static readonly bool CaseBlindFiles = Path.DirectorySeparatorChar == '\\';

    private readonly string _displayValue;
    private readonly string _normalizedValue;
    private readonly string _packageName = "";
    private readonly Style.PackageVersion _packageVersion = Style.PackageVersion.One;

    /// <summary>A key for an absolute URI.</summary>
    /// <param name="uri">The URI.</param>
    public DocumentKey(string uri)
    {
        _displayValue = uri ?? throw new ArgumentNullException(nameof(uri));
        _normalizedValue = NormalizeUri(uri)!;
    }

    /// <summary>A key for an absolute URI, loaded under the space-stripping rules of a package.</summary>
    /// <param name="uri">The URI.</param>
    /// <param name="packageName">The package's name, or null.</param>
    /// <param name="version">The package's version.</param>
    public DocumentKey(string uri, string? packageName, Style.PackageVersion version)
        : this(uri)
    {
        _packageName = packageName ?? "";
        _packageVersion = version ?? throw new ArgumentNullException(nameof(version));
    }

    /// <summary>The URI, without any query part.</summary>
    public string AbsoluteUri
    {
        get
        {
            var s = _displayValue;
            var query = s.IndexOf('?');
            return query >= 0 ? s.Substring(0, query) : s;
        }
    }

    /// <summary>The URI as given.</summary>
    public override string ToString() => _displayValue;

    /// <inheritdoc/>
    public bool Equals(DocumentKey? other) =>
        other is not null && _normalizedValue == other._normalizedValue &&
        _packageName == other._packageName && _packageVersion.Equals(other._packageVersion);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as DocumentKey);

    /// <inheritdoc/>
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(_normalizedValue);

    /// <summary>
    /// Normalizes a URI for comparison: a <c>file:</c> URI's path is made canonical (its
    /// <c>.</c> and <c>..</c> segments and repeated slashes taken out), and lower-cased where
    /// file names are case-blind.
    /// </summary>
    /// <param name="uri">The URI, or null.</param>
    /// <returns>The normalized URI, or null.</returns>
    public static string? NormalizeUri(string? uri)
    {
        if (uri is null)
        {
            return null;
        }
        if (uri.StartsWith("FILE:", StringComparison.Ordinal))
        {
            uri = "file:" + uri.Substring(5);
        }
        if (uri.StartsWith("file:", StringComparison.Ordinal))
        {
            if (uri.StartsWith("file:///", StringComparison.Ordinal))
            {
                uri = "file:/" + uri.Substring(8);
            }
            if (uri.StartsWith("file:/", StringComparison.Ordinal))
            {
                uri = "file:" + CanonicalPath(uri.Substring(6));
            }
            if (CaseBlindFiles)
            {
                uri = uri.ToLowerInvariant();
            }
        }
        return uri;
    }

    // Java's Paths.get(path).normalize().toString(), with Unix's rules on every platform (the
    // key only has to compare equal for the same file): repeated and trailing slashes go, "."
    // segments go, and ".." takes out the name before it (at the root of an absolute path, it
    // goes too).
    private static string CanonicalPath(string path)
    {
        var absolute = path.StartsWith("/", StringComparison.Ordinal);
        var names = new List<string>();
        foreach (var name in path.Split('/'))
        {
            if (name.Length == 0 || name == ".")
            {
                continue;
            }
            if (name == "..")
            {
                if (names.Count > 0 && names[names.Count - 1] != "..")
                {
                    names.RemoveAt(names.Count - 1);
                    continue;
                }
                if (absolute)
                {
                    continue;
                }
            }
            names.Add(name);
        }
        var sb = new StringBuilder();
        if (absolute)
        {
            sb.Append('/');
        }
        sb.Append(string.Join("/", names));
        return sb.ToString();
    }
}
