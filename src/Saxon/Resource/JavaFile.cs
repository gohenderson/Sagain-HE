// New in the port: the conversions between file: URIs and paths that Saxon's collections get
// from java.io.File: new File(URI) and File.toURI().
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;
using Saxon.Functions;

namespace Saxon.Resource;

/// <summary>
/// Java's <c>java.io.File</c> conversions between <c>file:</c> URIs and paths, which decide the
/// URIs that collections give their resources.
/// </summary>
internal static class JavaFile
{
    /// <summary>
    /// The path of a <c>file:</c> URI, as <c>new File(URI)</c> finds it: the URI must be
    /// absolute and hierarchical, in the <c>file</c> scheme, with no authority, query or fragment.
    /// </summary>
    /// <param name="uri">The URI.</param>
    /// <exception cref="ArgumentException">The URI can't be a file's (Java's
    /// <c>IllegalArgumentException</c>, with the same message).</exception>
    public static string FromUri(JavaUri uri)
    {
        if (!uri.IsAbsolute)
        {
            throw new ArgumentException("URI is not absolute");
        }
        if (uri.IsOpaque)
        {
            throw new ArgumentException("URI is not hierarchical");
        }
        if (!string.Equals(uri.Scheme, "file", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("URI scheme is not \"file\"");
        }
        if (uri.Authority is not null)
        {
            throw new ArgumentException("URI has an authority component");
        }
        if (uri.Fragment is not null)
        {
            throw new ArgumentException("URI has a fragment component");
        }
        if (uri.Query is not null)
        {
            throw new ArgumentException("URI has a query component");
        }
        var p = uri.DecodedPath ?? "";
        if (p.Length == 0)
        {
            throw new ArgumentException("URI path component is empty");
        }
        if (Path.DirectorySeparatorChar == '\\')
        {
            if (p.Length >= 3 && p[0] == '/' && p[2] == ':')
            {
                p = p.Substring(1);
            }
            p = p.Replace('/', '\\');
        }
        if (p.Length > 1 && (p.EndsWith("/", StringComparison.Ordinal) || p.EndsWith("\\", StringComparison.Ordinal)))
        {
            p = p.Substring(0, p.Length - 1); // java.io.File normalizes a trailing separator away
        }
        return p;
    }

    /// <summary>
    /// The <c>file:</c> URI of a path, as <c>File.toURI()</c> makes it: <c>file:</c> and the
    /// absolute path with forward slashes, a slash at the end for a directory, and the characters
    /// a URI path can't hold escaped (other non-ASCII characters are kept).
    /// </summary>
    /// <param name="path">The path.</param>
    public static string ToUri(string path)
    {
        var full = Path.GetFullPath(path);
        var isDirectory = Directory.Exists(full);
        var sp = full.Replace(Path.DirectorySeparatorChar, '/');
        if (!sp.StartsWith("/", StringComparison.Ordinal))
        {
            sp = "/" + sp;
        }
        if (!sp.EndsWith("/", StringComparison.Ordinal) && isDirectory)
        {
            sp += "/";
        }
        if (sp.StartsWith("//", StringComparison.Ordinal))
        {
            sp = "//" + sp;
        }
        return "file:" + QuotePath(sp);
    }

    // java.net.URI's quoting of a path for its multi-argument constructors: a character is kept
    // if it is unreserved, punctuation allowed in a path, or a non-ASCII character that isn't a
    // space or control character; anything else is escaped as UTF-8.
    private static string QuotePath(string s)
    {
        var sb = new StringBuilder(s.Length);
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (c < 0x80)
            {
                if (char.IsLetterOrDigit(c) || "-_.!~*'()/;:@&=+$,".IndexOf(c) >= 0)
                {
                    sb.Append(c);
                }
                else
                {
                    sb.Append('%').Append(((int)c).ToString("X2", CultureInfo.InvariantCulture));
                }
            }
            else
            {
                var cp = char.IsHighSurrogate(c) && i + 1 < s.Length ? char.ConvertToUtf32(c, s[i + 1]) : c;
                var len = cp > 0xFFFF ? 2 : 1;
                var str = s.Substring(i, len);
                var cat = CharUnicodeInfo.GetUnicodeCategory(str, 0);
                var isSpaceOrControl = cat is UnicodeCategory.SpaceSeparator or UnicodeCategory.LineSeparator
                    or UnicodeCategory.ParagraphSeparator or UnicodeCategory.Control;
                if (isSpaceOrControl)
                {
                    foreach (var b in Encoding.UTF8.GetBytes(str))
                    {
                        sb.Append('%').Append(b.ToString("X2", CultureInfo.InvariantCulture));
                    }
                }
                else
                {
                    sb.Append(str);
                }
                i += len - 1;
            }
        }
        return sb.ToString();
    }
}
