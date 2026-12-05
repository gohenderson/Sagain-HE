// New in the port: the parts of Java's java.net.URI that Saxon uses to resolve relative URIs
// (parsing by RFC 2396 as Java does it, isAbsolute, resolve and toString), so that base URIs
// come out as they do in Saxon on Java. .NET's System.Uri parses and resolves differently (it
// needs an absolute base, normalizes case and escapes, and treats file paths specially).
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;

namespace Saxon.Functions;

/// <summary>
/// A URI reference parsed and resolved as Java's <c>java.net.URI</c> does (RFC 2396, with
/// Java's deviations): what Saxon on Java gets from <c>new URI(s)</c>, <c>isAbsolute()</c>,
/// <c>resolve(uri)</c> and <c>toString()</c>.
/// </summary>
/// <remarks>
/// As in Java, a URI parsed from a string prints as that string; a resolved URI is printed
/// from its parts, so an empty authority is lost (<c>file:///a/b</c> resolved against
/// <c>c</c> gives <c>file:/a/c</c>). The authority isn't split into user, host and port
/// (Java parses those too, but resolving doesn't depend on them).
/// </remarks>
internal sealed class JavaUri
{
    private readonly string? _string;

    private JavaUri(string? scheme, string? schemeSpecificPart, string? authority, string? path,
        string? query, string? fragment)
    {
        Scheme = scheme;
        SchemeSpecificPart = schemeSpecificPart;
        Authority = authority;
        Path = path;
        Query = query;
        Fragment = fragment;
    }

    /// <summary>Parses a URI reference.</summary>
    /// <param name="str">The URI reference.</param>
    /// <exception cref="FormatException">It isn't a valid URI reference by Java's rules (Java <c>URISyntaxException</c>).</exception>
    public JavaUri(string str)
    {
        _string = str ?? throw new ArgumentNullException(nameof(str));
        var n = str.Length;
        var p = Scan(str, 0, n, "/?#", ":");
        if (p >= 0 && At(str, p, n, ':'))
        {
            if (p == 0)
            {
                throw Fail("Expected scheme name", str, 0);
            }
            CheckScheme(str, 0, p);
            Scheme = str.Substring(0, p);
            p++; // skip ':'
            if (At(str, p, n, '/'))
            {
                p = ParseHierarchical(str, p, n);
            }
            else
            {
                var q = Scan(str, p, n, "", "#");
                if (q <= p)
                {
                    throw Fail("Expected scheme-specific part", str, p);
                }
                CheckChars(str, p, q, Uric, "opaque part");
                SchemeSpecificPart = str.Substring(p, q - p);
                p = q;
            }
        }
        else
        {
            p = ParseHierarchical(str, 0, n);
        }
        if (At(str, p, n, '#'))
        {
            CheckChars(str, p + 1, n, Uric, "fragment");
            Fragment = str.Substring(p + 1);
            p = n;
        }
        if (p < n)
        {
            throw Fail("end of URI", str, p);
        }
    }

    /// <summary>The scheme, or null for a relative reference.</summary>
    public string? Scheme { get; }

    /// <summary>For an opaque URI (<c>mailto:x</c>), everything between the scheme and the fragment.</summary>
    public string? SchemeSpecificPart { get; }

    /// <summary>The authority, or null if there's none (or it's empty).</summary>
    public string? Authority { get; private set; }

    /// <summary>The path, or null for an opaque URI.</summary>
    public string? Path { get; private set; }

    /// <summary>The query, or null.</summary>
    public string? Query { get; private set; }

    /// <summary>The fragment, or null.</summary>
    public string? Fragment { get; }

    /// <summary>Whether the URI has a scheme.</summary>
    public bool IsAbsolute => Scheme is not null;

    /// <summary>Whether the URI is absolute and its scheme-specific part doesn't start with a slash.</summary>
    public bool IsOpaque => Path is null;

    private int ParseHierarchical(string s, int start, int n)
    {
        var p = start;
        if (At(s, p, n, '/') && At(s, p + 1, n, '/'))
        {
            p += 2;
            var q = Scan(s, p, n, "", "/?#");
            if (q > p)
            {
                CheckChars(s, p, q, AuthorityChars, "authority");
                Authority = s.Substring(p, q - p);
            }
            else if (q >= n)
            {
                throw Fail("Expected authority", s, p);
            }
            // DEVIATION (as Java): allow an empty authority before a path, query or fragment
            p = q;
        }
        var end = Scan(s, p, n, "", "?#");
        CheckChars(s, p, end, PathChars, "path");
        Path = s.Substring(p, end - p);
        p = end;
        if (At(s, p, n, '?'))
        {
            p++;
            var q = Scan(s, p, n, "", "#");
            CheckChars(s, p, q, Uric, "query");
            Query = s.Substring(p, q - p);
            p = q;
        }
        return p;
    }

    /// <summary>Resolves a URI reference against this one, as Java's <c>URI.resolve(URI)</c> (RFC 2396, 5.2).</summary>
    /// <param name="child">The reference to resolve.</param>
    public JavaUri Resolve(JavaUri child)
    {
        if (child is null)
        {
            throw new ArgumentNullException(nameof(child));
        }
        // check if child is opaque first so that NPE is thrown if child is null.
        if (child.IsOpaque || IsOpaque)
        {
            return child;
        }

        // 5.2 (2): Reference to current document (lone fragment)
        if (child.Scheme is null && child.Authority is null && child.Path!.Length == 0
            && child.Fragment is not null && child.Query is null)
        {
            if (Fragment is not null && child.Fragment == Fragment)
            {
                return this;
            }
            return new JavaUri(Scheme, null, Authority, Path, Query, child.Fragment);
        }

        // 5.2 (3): Child is absolute
        if (child.Scheme is not null)
        {
            return child;
        }

        string? authority;
        string path;
        // 5.2 (4): Authority
        if (child.Authority is null)
        {
            authority = Authority;
            var cp = child.Path!;
            if (cp.Length != 0 && cp[0] == '/')
            {
                // 5.2 (5): Child path is absolute
                path = cp;
            }
            else
            {
                // 5.2 (6): Resolve relative path
                path = ResolvePath(Path!, cp, IsAbsolute);
            }
        }
        else
        {
            authority = child.Authority;
            path = child.Path!;
        }

        // 5.2 (7): Recombine (nothing to do here)
        return new JavaUri(Scheme, null, authority, path, child.Query, child.Fragment);
    }

    /// <summary>The URI as a string: the string it was parsed from, or else made from its parts.</summary>
    public override string ToString()
    {
        if (_string is not null)
        {
            return _string;
        }
        var sb = new StringBuilder();
        if (Scheme is not null)
        {
            sb.Append(Scheme).Append(':');
        }
        if (IsOpaque)
        {
            sb.Append(SchemeSpecificPart);
        }
        else
        {
            if (Authority is not null)
            {
                sb.Append("//").Append(Authority);
            }
            sb.Append(Path);
            if (Query is not null)
            {
                sb.Append('?').Append(Query);
            }
        }
        if (Fragment is not null)
        {
            sb.Append('#').Append(Fragment);
        }
        return sb.ToString();
    }

    private static string ResolvePath(string @base, string child, bool absolute)
    {
        var i = @base.LastIndexOf('/');
        var cn = child.Length;
        var path = "";
        if (cn == 0)
        {
            // 5.2 (6a)
            if (i >= 0)
            {
                path = @base.Substring(0, i + 1);
            }
        }
        else
        {
            // 5.2 (6a-b)
            if (i >= 0 || !absolute)
            {
                path = @base.Substring(0, i + 1) + child;
            }
            else
            {
                path = "/" + child;
            }
        }
        // 5.2 (6c-f)
        return Normalize(path);
        // 5.2 (6g): If the result is absolute but the path begins with "../", then we simply
        // leave the path as-is
    }

    // -- Path normalization, as java.net.URI does it --------------------------------------

    // The number of segments if the path needs normalizing (it has "." or ".." segments or
    // repeated slashes), otherwise -1.
    private static int NeedsNormalization(string path)
    {
        var normal = true;
        var ns = 0; // Number of segments
        var end = path.Length - 1; // Index of last char in path
        var p = 0; // Index of next char in path

        // Skip initial slashes
        while (p <= end)
        {
            if (path[p] != '/')
            {
                break;
            }
            p++;
        }
        if (p > 1)
        {
            normal = false;
        }

        // Scan segments
        while (p <= end)
        {
            // Looking at "." or ".." ?
            if (path[p] == '.'
                && (p == end
                    || path[p + 1] == '/'
                    || (path[p + 1] == '.' && (p + 1 == end || path[p + 2] == '/'))))
            {
                normal = false;
            }
            ns++;

            // Find beginning of next segment
            while (p <= end)
            {
                if (path[p++] != '/')
                {
                    continue;
                }

                // Skip redundant slashes
                while (p <= end)
                {
                    if (path[p] != '/')
                    {
                        break;
                    }
                    normal = false;
                    p++;
                }

                break;
            }
        }

        return normal ? -1 : ns;
    }

    // Split the path into segments, replacing slashes with nulls; segs gets the index of each
    // segment's first character.
    private static void Split(char[] path, int[] segs)
    {
        var end = path.Length - 1;
        var p = 0;
        var i = 0;

        // Skip initial slashes
        while (p <= end)
        {
            if (path[p] != '/')
            {
                break;
            }
            path[p] = '\0';
            p++;
        }

        while (p <= end)
        {
            // Note start of segment
            segs[i++] = p++;

            // Find beginning of next segment
            while (p <= end)
            {
                if (path[p++] != '/')
                {
                    continue;
                }
                path[p - 1] = '\0';

                // Skip redundant slashes
                while (p <= end)
                {
                    if (path[p] != '/')
                    {
                        break;
                    }
                    path[p++] = '\0';
                }
                break;
            }
        }
    }

    // Join the segments that remain, and return the length of the result.
    private static int Join(char[] path, int[] segs)
    {
        var ns = segs.Length;
        var end = path.Length - 1;
        var p = 0;

        if (path[p] == '\0')
        {
            // Restore initial slash for absolute paths
            path[p++] = '/';
        }

        for (var i = 0; i < ns; i++)
        {
            var q = segs[i];
            if (q == -1)
            {
                // Ignore this segment
                continue;
            }

            if (p == q)
            {
                // We're already at this segment, so just skip to its end
                while (p <= end && path[p] != '\0')
                {
                    p++;
                }
                if (p <= end)
                {
                    // Preserve trailing slash
                    path[p++] = '/';
                }
            }
            else if (p < q)
            {
                // Copy q down to p
                while (q <= end && path[q] != '\0')
                {
                    path[p++] = path[q++];
                }
                if (q <= end)
                {
                    // Preserve trailing slash
                    path[p++] = '/';
                }
            }
            else
            {
                throw new InvalidOperationException("URI path segments out of order");
            }
        }

        return p;
    }

    // Remove "." segments, and remove pairs of a non-".." segment followed by a ".." segment.
    private static void RemoveDots(char[] path, int[] segs)
    {
        var ns = segs.Length;
        var end = path.Length - 1;

        for (var i = 0; i < ns; i++)
        {
            var dots = 0; // Number of dots found (0, 1, or 2)

            // Find next occurrence of "." or ".."
            do
            {
                var p = segs[i];
                if (path[p] == '.')
                {
                    if (p == end)
                    {
                        dots = 1;
                        break;
                    }
                    else if (path[p + 1] == '\0')
                    {
                        dots = 1;
                        break;
                    }
                    else if (path[p + 1] == '.' && (p + 1 == end || path[p + 2] == '\0'))
                    {
                        dots = 2;
                        break;
                    }
                }
                i++;
            }
            while (i < ns);
            if (i > ns || dots == 0)
            {
                break;
            }

            if (dots == 1)
            {
                // Remove this occurrence of "."
                segs[i] = -1;
            }
            else
            {
                // If there is a preceding non-".." segment, remove both that segment and this
                // occurrence of ".."; otherwise, leave this ".." segment as-is.
                int j;
                for (j = i - 1; j >= 0; j--)
                {
                    if (segs[j] != -1)
                    {
                        break;
                    }
                }
                if (j >= 0)
                {
                    var q = segs[j];
                    if (!(path[q] == '.' && path[q + 1] == '.' && path[q + 2] == '\0'))
                    {
                        segs[i] = -1;
                        segs[j] = -1;
                    }
                }
            }
        }
    }

    // DEVIATION (as Java): if the normalized path is relative, and its first segment could be
    // parsed as a scheme name, prepend a "." segment.
    private static void MaybeAddLeadingDot(char[] path, int[] segs)
    {
        if (path[0] == '\0')
        {
            // The path is absolute
            return;
        }

        var ns = segs.Length;
        var f = 0; // Index of first segment
        while (f < ns)
        {
            if (segs[f] >= 0)
            {
                break;
            }
            f++;
        }
        if (f >= ns || f == 0)
        {
            // The path is empty, or else the original first segment survived, in which case we
            // already know that no leading "." is needed
            return;
        }

        var p = segs[f];
        while (p < path.Length && path[p] != ':' && path[p] != '\0')
        {
            p++;
        }
        if (p >= path.Length || path[p] == '\0')
        {
            // No colon in first segment, so no "." needed
            return;
        }

        // At this point we know that the first segment is unused, hence we can insert a "."
        // segment at that position
        path[0] = '.';
        path[1] = '\0';
        segs[0] = 0;
    }

    private static string Normalize(string ps)
    {
        // Does this path need normalization?
        var ns = NeedsNormalization(ps); // Number of segments
        if (ns < 0)
        {
            // Nope -- just return it
            return ps;
        }

        var path = ps.ToCharArray(); // Path in char-array form

        // Split path into segments
        var segs = new int[ns];
        Split(path, segs);

        // Remove dots
        RemoveDots(path, segs);

        // Prevent scheme-name confusion
        MaybeAddLeadingDot(path, segs);

        // Join the remaining segments and return the result
        return new string(path, 0, Join(path, segs));
    }

    // -- Character checks -----------------------------------------------------------------

    private const string Alpha = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private const string Digit = "0123456789";
    private const string Mark = "-_.!~*'()";
    private const string Unreserved = Alpha + Digit + Mark;
    private const string Reserved = ";/?:@&=+$,[]";
    private const string Uric = Reserved + Unreserved;
    private const string PathChars = Unreserved + ";:@&=+$,/";
    private const string AuthorityChars = Unreserved + "$,;:@&=+[]";

    private static bool At(string s, int p, int n, char c) => p < n && s[p] == c;

    // As Java's scan: the index of the first character in [start, end) that's in "stop" (or
    // end if there's none), or -1 if a character in "err" comes first.
    private static int Scan(string s, int start, int end, string err, string stop)
    {
        var p = start;
        while (p < end)
        {
            var c = s[p];
            if (err.IndexOf(c) >= 0)
            {
                return -1;
            }
            if (stop.IndexOf(c) >= 0)
            {
                break;
            }
            p++;
        }
        return p;
    }

    private static void CheckScheme(string s, int start, int end)
    {
        if (Alpha.IndexOf(s[start]) < 0)
        {
            throw Fail("Illegal character in scheme name", s, start);
        }
        for (var p = start + 1; p < end; p++)
        {
            var c = s[p];
            if (Alpha.IndexOf(c) < 0 && Digit.IndexOf(c) < 0 && c != '+' && c != '-' && c != '.')
            {
                throw Fail("Illegal character in scheme name", s, p);
            }
        }
    }

    // Checks every character in [start, end) is allowed, an escape (%hh), or an "other"
    // character (not ASCII, not a control character, not a space).
    private static void CheckChars(string s, int start, int end, string allowed, string what)
    {
        var p = start;
        while (p < end)
        {
            var c = s[p];
            if (c < 0x80 && allowed.IndexOf(c) >= 0)
            {
                p++;
            }
            else if (c == '%')
            {
                if (IsHex(s, p + 1, end) && IsHex(s, p + 2, end))
                {
                    p += 3;
                }
                else
                {
                    throw Fail("Malformed escape pair at index " + p.ToString(CultureInfo.InvariantCulture), s, p);
                }
            }
            else if (c >= 0x80 && !IsIsoControl(c) && !IsSpaceChar(c))
            {
                p++;
            }
            else
            {
                throw Fail("Illegal character in " + what, s, p);
            }
        }
    }

    private static bool IsHex(string s, int p, int end) =>
        p < end && Uri.IsHexDigit(s[p]);

    private static bool IsIsoControl(char c) => c <= 0x1F || (c >= 0x7F && c <= 0x9F);

    // Java Character.isSpaceChar: the Unicode space separators, line separator and paragraph separator.
    private static bool IsSpaceChar(char c)
    {
        var cat = CharUnicodeInfo.GetUnicodeCategory(c);
        return cat is UnicodeCategory.SpaceSeparator or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;
    }

    private static FormatException Fail(string reason, string input, int index) =>
        new(reason + " at index " + index.ToString(CultureInfo.InvariantCulture) + ": " + input);
}
