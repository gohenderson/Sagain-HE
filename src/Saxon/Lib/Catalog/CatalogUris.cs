// New in the port: the URI and public identifier handling of the catalog resolver, as the
// xmlresolver library Saxon's Java uses does it (its org.xmlresolver.utils.URIUtils and PublicId;
// ARCHITECTURE.md, "lib: catalogs").
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Saxon.Functions;

namespace Saxon.Lib.Catalog;

/// <summary>URIs and public identifiers as the catalog resolver compares them.</summary>
internal static class CatalogUris
{
    /// <summary>Whether this is Windows.</summary>
    public static bool IsWindows { get; } = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

    /// <summary>Whether file names here ignore case (Windows and macOS), so system identifiers do too.</summary>
    public static bool IgnoreFileSystemCase { get; } = IsWindows || RuntimeInformation.IsOSPlatform(OSPlatform.OSX);

    /// <summary>A Windows path as a URI: backslashes made slashes, and a drive letter made a <c>file:</c> URI.</summary>
    /// <param name="uri">The path or URI.</param>
    public static string WindowsPathUri(string uri)
    {
        var fixSlashes = uri.Replace('\\', '/');
        return fixSlashes.Length >= 2 && fixSlashes[1] == ':' ? "file:///" + fixSlashes : fixSlashes;
    }

    /// <summary>A catalog file name or URI as the resolver keeps it.</summary>
    /// <param name="path">The file name or URI.</param>
    public static string SafePath(string path) => NormalizeUri(IsWindows ? WindowsPathUri(path) : path)!;

    /// <summary>The current directory as a <c>file:</c> URI, ending in a slash.</summary>
    public static JavaUri CurrentDirectory()
    {
        var dir = WindowsPathUri(Directory.GetCurrentDirectory());
        if (!dir.EndsWith("/", StringComparison.Ordinal))
        {
            dir += "/";
        }
        try
        {
            return JavaUri.FromComponents("file", null, "", -1, dir, null, null);
        }
        catch (FormatException)
        {
            return JavaUri.Create("file:///"); // as xmlresolver does
        }
    }

    /// <summary>
    /// Resolves a URI from a catalog entry against the entry's base URI: control characters,
    /// spaces and characters from <c>~</c> up are escaped as <c>%XX</c> (their UTF-16 code, as
    /// xmlresolver does), backslashes are made slashes, and a drive letter a <c>file:</c> URI.
    /// </summary>
    /// <param name="baseUri">The base URI.</param>
    /// <param name="uri">The URI as written.</param>
    /// <exception cref="ArgumentException">The URI isn't valid.</exception>
    public static JavaUri Resolve(JavaUri baseUri, string uri)
    {
        var sb = new StringBuilder(uri.Length);
        foreach (var ch in uri)
        {
            if (ch <= ' ' || ch >= '~')
            {
                sb.Append('%').Append(((int)ch).ToString("X2", CultureInfo.InvariantCulture));
            }
            else
            {
                sb.Append(ch);
            }
        }
        var resolved = JavaUri.Create(WindowsPathUri(sb.ToString()));
        return resolved.IsAbsolute ? resolved : baseUri.Resolve(resolved);
    }

    /// <summary>
    /// A URI with the characters a URI can't hold %-escaped as UTF-8: controls, space, non-ASCII
    /// characters, and <c>" &lt; &gt; \ ^ ` { | }</c>.
    /// </summary>
    /// <param name="uriref">The URI, or null.</param>
    public static string? NormalizeUri(string? uriref)
    {
        if (uriref is null)
        {
            return null;
        }
        var sb = new StringBuilder(uriref.Length);
        foreach (var b in Encoding.UTF8.GetBytes(uriref))
        {
            if (b <= 0x20 || b >= 0x7F || b is (byte)'"' or (byte)'<' or (byte)'>' or (byte)'\\' or (byte)'^'
                    or (byte)'`' or (byte)'{' or (byte)'|' or (byte)'}')
            {
                sb.Append('%').Append(b.ToString("X2", CultureInfo.InvariantCulture));
            }
            else
            {
                sb.Append((char)b);
            }
        }
        return sb.ToString();
    }

    /// <summary>A public identifier with its whitespace normalized: tabs and line ends made
    /// spaces, leading and trailing spaces removed, and runs of spaces made one.</summary>
    /// <param name="publicId">The public identifier, or null.</param>
    public static string? NormalizePublicId(string? publicId)
    {
        if (publicId is null)
        {
            return null;
        }
        var normal = publicId.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim(' ');
        int pos;
        while ((pos = normal.IndexOf("  ", StringComparison.Ordinal)) >= 0)
        {
            normal = normal.Remove(pos, 1);
        }
        return normal;
    }

    /// <summary>The public identifier a <c>urn:publicid:</c> URN stands for (RFC 3151); anything
    /// else unchanged.</summary>
    /// <param name="urn">The URN.</param>
    public static string DecodeUrn(string urn) =>
        !urn.StartsWith("urn:publicid:", StringComparison.Ordinal)
            ? urn
            : urn.Substring(13)
                .Replace("%2F", "/")
                .Replace(":", "//")
                .Replace("%3A", ":")
                .Replace(";", "::")
                .Replace("+", " ")
                .Replace("%2B", "+")
                .Replace("%23", "#")
                .Replace("%3F", "?")
                .Replace("%27", "'")
                .Replace("%3B", ";")
                .Replace("%25", "%");
}
