// New in the port: the parts of Java's java.net.URI that Saxon uses (parsing by RFC 2396 as Java
// does it, with its server-based authorities, IPv4 and IPv6 hosts, isAbsolute, isOpaque, the
// decoded and raw components, resolve, normalize, toString, toASCIIString, and the constructor
// from components), so that URIs come out as they do in Saxon on Java. .NET's System.Uri
// parses and resolves differently (it needs an absolute base, normalizes case and escapes, and
// treats file paths specially).
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;
using Sagain.JavaText;

namespace Sagain.Functions;

/// <summary>
/// A URI reference parsed and resolved as Java's <c>java.net.URI</c> does (RFC 2396, with
/// Java's deviations): what Saxon on Java gets from <c>new URI(s)</c>, its getters,
/// <c>resolve</c>, <c>normalize</c>, <c>toString</c> and <c>toASCIIString</c>.
/// </summary>
/// <remarks>
/// As in Java, a URI parsed from a string prints as that string; a resolved or normalized URI
/// is printed from its parts, so an empty authority is lost (<c>file:///a/b</c> resolved
/// against <c>c</c> gives <c>file:/a/c</c>), and a server-based authority is printed from its
/// user information, host and port (<c>http://h:080/a</c> resolved against <c>b</c> gives
/// <c>http://h:80/b</c>). An authority that isn't a valid server (<c>a_b.com</c>) is kept as a
/// registry-based authority with no host, as in Java.
/// </remarks>
internal sealed class JavaUri
{
    private string? _string;

    private JavaUri()
    {
    }

    /// <summary>Parses a URI reference, as Java's <c>new URI(str)</c>.</summary>
    /// <param name="str">The URI reference.</param>
    /// <exception cref="FormatException">It isn't a valid URI reference by Java's rules (Java
    /// <c>URISyntaxException</c>, with the same message).</exception>
    public JavaUri(string str)
    {
        _string = str ?? throw new ArgumentNullException(nameof(str));
        new Parser(this, str).Parse();
    }

    /// <summary>Parses a URI reference, as Java's <c>URI.create(str)</c>.</summary>
    /// <param name="str">The URI reference.</param>
    /// <exception cref="ArgumentException">It isn't valid (Java <c>IllegalArgumentException</c>).</exception>
    public static JavaUri Create(string str)
    {
        try
        {
            return new JavaUri(str);
        }
        catch (FormatException e)
        {
            throw new ArgumentException(e.Message, e);
        }
    }

    /// <summary>
    /// The URI string that Java's <c>new URI(scheme, userInfo, host, port, path, query,
    /// fragment)</c> makes from decoded components, quoting the characters that aren't
    /// allowed in each.
    /// </summary>
    /// <param name="scheme">The scheme, or null.</param>
    /// <param name="userInfo">The decoded user information, or null.</param>
    /// <param name="host">The host, or null (in which case there's no authority).</param>
    /// <param name="port">The port, or -1.</param>
    /// <param name="path">The decoded path, or null.</param>
    /// <param name="query">The decoded query, or null.</param>
    /// <param name="fragment">The decoded fragment, or null.</param>
    /// <exception cref="FormatException">The result isn't a valid URI.</exception>
    public static JavaUri FromComponents(string? scheme, string? userInfo, string? host, int port,
        string? path, string? query, string? fragment)
    {
        var sb = new StringBuilder();
        if (scheme is not null)
        {
            sb.Append(scheme).Append(':');
        }
        if (host is not null)
        {
            sb.Append("//");
            if (userInfo is not null)
            {
                sb.Append(Quote(userInfo, UserInfoChars)).Append('@');
            }
            AppendHost(sb, host, port);
        }
        if (path is not null)
        {
            sb.Append(Quote(path, PathChars));
        }
        if (query is not null)
        {
            sb.Append('?').Append(Quote(query, Uric));
        }
        if (fragment is not null)
        {
            sb.Append('#').Append(Quote(fragment, Uric));
        }
        var s = sb.ToString();
        if (scheme is not null && path is not null && path.Length != 0 && path[0] != '/')
        {
            throw Fail("Relative path in absolute URI", s, -1);
        }
        var uri = new JavaUri { _string = s };
        new Parser(uri, s, requireServerAuthority: true).Parse();
        return uri;
    }

    /// <summary>The scheme, or null for a relative reference.</summary>
    public string? Scheme { get; private set; }

    /// <summary>For an opaque URI (<c>mailto:x</c>), everything between the scheme and the fragment.</summary>
    public string? SchemeSpecificPart { get; private set; }

    /// <summary>The raw authority, or null if there's none (or it's empty).</summary>
    public string? Authority { get; private set; }

    /// <summary>The raw user information of a server-based authority, or null.</summary>
    public string? UserInfo { get; private set; }

    /// <summary>The host of a server-based authority (an IPv6 address in brackets), or null.</summary>
    public string? Host { get; private set; }

    /// <summary>The port of a server-based authority, or -1.</summary>
    public int Port { get; private set; } = -1;

    /// <summary>The raw path, or null for an opaque URI.</summary>
    public string? Path { get; private set; }

    /// <summary>The raw query, or null.</summary>
    public string? Query { get; private set; }

    /// <summary>The raw fragment, or null.</summary>
    public string? Fragment { get; private set; }

    /// <summary>The user information with escapes decoded (Java <c>getUserInfo</c>).</summary>
    public string? DecodedUserInfo => Decode(UserInfo);

    /// <summary>The path with escapes decoded (Java <c>getPath</c>).</summary>
    public string? DecodedPath => Decode(Path);

    /// <summary>The query with escapes decoded (Java <c>getQuery</c>).</summary>
    public string? DecodedQuery => Decode(Query);

    /// <summary>The fragment with escapes decoded (Java <c>getFragment</c>).</summary>
    public string? DecodedFragment => Decode(Fragment);

    /// <summary>Whether the URI has a scheme.</summary>
    public bool IsAbsolute => Scheme is not null;

    /// <summary>Whether the URI is absolute and its scheme-specific part doesn't start with a slash.</summary>
    public bool IsOpaque => Path is null;

    /// <summary>Resolves a URI reference against this one, as Java's <c>URI.resolve(URI)</c> (RFC 2396, 5.2).</summary>
    /// <param name="child">The reference to resolve.</param>
    public JavaUri Resolve(JavaUri child)
    {
        if (child is null)
        {
            throw new ArgumentNullException(nameof(child));
        }
        if (child.IsOpaque || IsOpaque)
        {
            return child;
        }

        // 5.2 (2): a reference to the current document (a fragment alone)
        if (child.Scheme is null && child.Authority is null && child.Path!.Length == 0
            && child.Fragment is not null && child.Query is null)
        {
            if (Fragment is not null && child.Fragment == Fragment)
            {
                return this;
            }
            var ru = CopyWithoutString();
            ru.Fragment = child.Fragment;
            return ru;
        }

        // 5.2 (3): the child is absolute
        if (child.Scheme is not null)
        {
            return child;
        }

        var r = new JavaUri { Scheme = Scheme, Query = child.Query, Fragment = child.Fragment };
        // 5.2 (4): authority
        if (child.Authority is null)
        {
            r.Authority = Authority;
            r.Host = Host;
            r.UserInfo = UserInfo;
            r.Port = Port;
            var cp = child.Path!;
            // 5.2 (5): an absolute path; 5.2 (6): a relative path
            r.Path = cp.Length != 0 && cp[0] == '/' ? cp : ResolvePath(Path!, cp, IsAbsolute);
        }
        else
        {
            r.Authority = child.Authority;
            r.Host = child.Host;
            r.UserInfo = child.UserInfo;
            r.Port = child.Port;
            r.Path = child.Path;
        }
        // 5.2 (7): recombining is left to ToString
        return r;
    }

    /// <summary>Resolves a URI reference given as a string, as Java's <c>URI.resolve(String)</c>.</summary>
    /// <param name="child">The reference to resolve.</param>
    /// <exception cref="ArgumentException">It isn't a valid URI reference (Java <c>IllegalArgumentException</c>).</exception>
    public JavaUri Resolve(string child) => Resolve(Create(child));

    /// <summary>Removes "." and ".." segments from the path, as Java's <c>URI.normalize()</c>.</summary>
    public JavaUri Normalize()
    {
        if (IsOpaque || Path!.Length == 0)
        {
            return this;
        }
        var np = Normalize(Path);
        if (ReferenceEquals(np, Path))
        {
            return this;
        }
        var v = CopyWithoutString();
        v.Path = np;
        return v;
    }

    private JavaUri CopyWithoutString() => new()
    {
        Scheme = Scheme,
        SchemeSpecificPart = SchemeSpecificPart,
        Authority = Authority,
        UserInfo = UserInfo,
        Host = Host,
        Port = Port,
        Path = Path,
        Query = Query,
        Fragment = Fragment,
    };

    /// <summary>The URI as a string: the string it was parsed from, or else made from its parts.</summary>
    public override string ToString() => _string ??= DefineString();

    /// <summary>
    /// The URI as a string of ASCII characters, as Java's <c>toASCIIString()</c>: if there are
    /// other characters, the string in Unicode normalization form C, with each byte of a
    /// non-ASCII character's UTF-8 encoding escaped.
    /// </summary>
    public string ToAsciiString()
    {
        var s = ToString();
        var i = 0;
        while (i < s.Length && s[i] < 0x80)
        {
            i++;
        }
        if (i == s.Length)
        {
            return s;
        }
        var bytes = Encoding.UTF8.GetBytes(JavaNormalizer.Normalize(s, NormalizationForm.FormC));
        var sb = new StringBuilder(bytes.Length);
        foreach (var b in bytes)
        {
            if (b >= 0x80)
            {
                AppendEscape(sb, b);
            }
            else
            {
                sb.Append((char)b);
            }
        }
        return sb.ToString();
    }

    private string DefineString()
    {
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
            if (Host is not null)
            {
                sb.Append("//");
                if (UserInfo is not null)
                {
                    sb.Append(UserInfo).Append('@');
                }
                AppendHost(sb, Host, Port);
            }
            else if (Authority is not null)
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

    private static void AppendHost(StringBuilder sb, string host, int port)
    {
        var needBrackets = host.IndexOf(':') >= 0 && !host.StartsWith("[", StringComparison.Ordinal)
            && !host.EndsWith("]", StringComparison.Ordinal);
        if (needBrackets)
        {
            sb.Append('[');
        }
        sb.Append(host);
        if (needBrackets)
        {
            sb.Append(']');
        }
        if (port != -1)
        {
            sb.Append(':').Append(port.ToString(CultureInfo.InvariantCulture));
        }
    }

    private static string ResolvePath(string @base, string child, bool absolute)
    {
        var i = @base.LastIndexOf('/');
        var path = "";
        if (child.Length == 0)
        {
            // 5.2 (6a)
            if (i >= 0)
            {
                path = @base.Substring(0, i + 1);
            }
        }
        else if (i >= 0 || !absolute)
        {
            // 5.2 (6a-b)
            path = @base.Substring(0, i + 1) + child;
        }
        else
        {
            path = "/" + child;
        }
        // 5.2 (6c-f); 5.2 (6g): a path that still starts with "../" is left as it is
        return Normalize(path);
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

    // -- Character classes (RFC 2396, with Java's deviations) -------------------------------

    // A set of ASCII characters, and whether escapes (%hh) and "other" characters (not ASCII,
    // not a control character, not a space) are allowed too.
    private sealed class CharClass
    {
        private readonly bool[] _ascii = new bool[128];

        public CharClass(string chars, bool escaped)
        {
            foreach (var c in chars)
            {
                _ascii[c] = true;
            }
            Escaped = escaped;
        }

        public bool Escaped { get; }

        public bool Matches(char c) => c != 0 && c < 128 && _ascii[c];
    }

    private const string AlphaChars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private const string DigitChars = "0123456789";
    private const string AlphaNumChars = AlphaChars + DigitChars;
    private const string UnreservedChars = AlphaNumChars + "-_.!~*'()";

    private static readonly CharClass Alpha = new(AlphaChars, false);
    private static readonly CharClass Digit = new(DigitChars, false);
    private static readonly CharClass DigitOrDot = new(DigitChars + ".", false);
    private static readonly CharClass AlphaNum = new(AlphaNumChars, false);
    private static readonly CharClass AlphaNumOrDash = new(AlphaNumChars + "-", false);
    private static readonly CharClass Hex = new(DigitChars + "abcdefABCDEF", false);
    private static readonly CharClass SchemeChars = new(AlphaNumChars + "+-.", false);
    // Java deviation: "[" and "]" are reserved, for IPv6 addresses
    private static readonly CharClass Uric = new(";/?:@&=+$,[]" + UnreservedChars, true);
    private static readonly CharClass PathChars = new(UnreservedChars + ":@&=+$,;/", true);
    private static readonly CharClass UserInfoChars = new(UnreservedChars + ";:&=+$,", true);
    private static readonly CharClass RegNameChars = new(UnreservedChars + "$,;:@&=+", true);
    private static readonly CharClass ServerChars = new(UnreservedChars + ";:&=+$," + "-.:@[]", true);
    private static readonly CharClass ServerPercentChars = new(UnreservedChars + ";:&=+$," + "-.:@[]%", true);
    private static readonly CharClass ScopeIdChars = new(AlphaNumChars + "_.", false);

    // Java Character.isISOControl
    private static bool IsIsoControl(char c) => c <= 0x1F || (c >= 0x7F && c <= 0x9F);

    // Java Character.isSpaceChar: the Unicode space separators, line separator and paragraph separator.
    private static bool IsSpaceChar(char c)
    {
        var cat = CharUnicodeInfo.GetUnicodeCategory(c);
        return cat is UnicodeCategory.SpaceSeparator or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;
    }

    private static FormatException Fail(string reason, string input, int index) =>
        new(reason + (index > -1 ? " at index " + index.ToString(CultureInfo.InvariantCulture) : "") + ": " + input);

    // -- The parser -----------------------------------------------------------------------------

    private sealed class Parser(JavaUri uri, string input, bool requireServerAuthority = false)
    {
        private int _ipv6ByteCount;

        public void Parse()
        {
            var n = input.Length;
            var p = Scan(0, n, "/?#", ":");
            if (p >= 0 && At(p, n, ':'))
            {
                if (p == 0)
                {
                    FailExpecting("scheme name", 0);
                }
                CheckChar(0, Alpha, "scheme name");
                CheckChars(1, p, SchemeChars, "scheme name");
                uri.Scheme = input.Substring(0, p);
                p++; // skip ':'
                if (At(p, n, '/'))
                {
                    p = ParseHierarchical(p, n);
                }
                else
                {
                    // an opaque URI
                    var q = Scan(p, n, "", "#");
                    if (q <= p)
                    {
                        FailExpecting("scheme-specific part", p);
                    }
                    CheckChars(p, q, Uric, "opaque part");
                    uri.SchemeSpecificPart = input.Substring(p, q - p);
                    p = q;
                }
            }
            else
            {
                p = ParseHierarchical(0, n);
            }
            if (At(p, n, '#'))
            {
                CheckChars(p + 1, n, Uric, "fragment");
                uri.Fragment = input.Substring(p + 1);
                p = n;
            }
            if (p < n)
            {
                Fail("end of URI", p);
            }
        }

        private int ParseHierarchical(int start, int n)
        {
            var p = start;
            if (At(p, n, '/') && At(p + 1, n, '/'))
            {
                p += 2;
                var q = Scan(p, n, "", "/?#");
                if (q > p)
                {
                    p = ParseAuthority(p, q);
                }
                else if (q >= n)
                {
                    FailExpecting("authority", p);
                }
                // Java deviation: an empty authority is allowed before a path, query or fragment
            }
            var e = Scan(p, n, "", "?#"); // Java deviation: the path may be empty
            CheckChars(p, e, PathChars, "path");
            uri.Path = input.Substring(p, e - p);
            p = e;
            if (At(p, n, '?'))
            {
                p++;
                var q = Scan(p, n, "", "#");
                CheckChars(p, q, Uric, "query");
                uri.Query = input.Substring(p, q - p);
                p = q;
            }
            return p;
        }

        // A server-based authority if it parses as one, otherwise a registry-based one.
        private int ParseAuthority(int start, int n)
        {
            var p = start;
            var q = p;
            FormatException? ex = null;
            // with a literal IPv6 address, "%" is allowed (for a scope id)
            var serverChars = input.IndexOf(']', p, n - p) >= 0
                ? ScanClass(p, n, ServerPercentChars) == n
                : ScanClass(p, n, ServerChars) == n;
            var regChars = ScanClass(p, n, RegNameChars) == n;

            if (regChars && !serverChars)
            {
                uri.Authority = input.Substring(p, n - p);
                return n;
            }

            if (serverChars)
            {
                try
                {
                    q = ParseServer(p, n);
                    if (q < n)
                    {
                        FailExpecting("end of authority", q);
                    }
                    uri.Authority = input.Substring(p, n - p);
                }
                catch (FormatException x)
                {
                    uri.UserInfo = null;
                    uri.Host = null;
                    uri.Port = -1;
                    if (requireServerAuthority)
                    {
                        throw;
                    }
                    ex = x;
                    q = p;
                }
            }

            if (q < n)
            {
                if (regChars)
                {
                    uri.Authority = input.Substring(p, n - p);
                }
                else if (ex is not null)
                {
                    throw ex;
                }
                else
                {
                    Fail("Illegal character in authority", q);
                }
            }
            return n;
        }

        private int ParseServer(int start, int n)
        {
            var p = start;
            int q;

            // user information
            q = Scan(p, n, "/?#", "@");
            if (q >= p && At(q, n, '@'))
            {
                CheckChars(p, q, UserInfoChars, "user info");
                uri.UserInfo = input.Substring(p, q - p);
                p = q + 1;
            }

            // a host name, an IPv4 address, or an IPv6 address
            if (At(p, n, '['))
            {
                // Java deviation: IPv6 addresses, as RFC 2732
                p++;
                q = Scan(p, n, "/?#", "]");
                if (q > p && At(q, n, ']'))
                {
                    // a "%" scope id?
                    var r = Scan(p, q, "", "%");
                    if (r > p)
                    {
                        ParseIPv6Reference(p, r);
                        if (r + 1 == q)
                        {
                            Fail("scope id expected", -1);
                        }
                        CheckChars(r + 1, q, ScopeIdChars, "scope id");
                    }
                    else
                    {
                        ParseIPv6Reference(p, q);
                    }
                    uri.Host = input.Substring(p - 1, q + 2 - p);
                    p = q + 1;
                }
                else
                {
                    FailExpecting("closing bracket for IPv6 address", q);
                }
            }
            else
            {
                q = ParseIPv4Address(p, n);
                if (q <= p)
                {
                    q = ParseHostname(p, n);
                }
                p = q;
            }

            // the port
            if (At(p, n, ':'))
            {
                p++;
                q = Scan(p, n, "", "/");
                if (q > p)
                {
                    CheckChars(p, q, Digit, "port number");
                    if (!int.TryParse(input.Substring(p, q - p), NumberStyles.None, CultureInfo.InvariantCulture, out var port))
                    {
                        Fail("Malformed port number", p);
                    }
                    uri.Port = port;
                    p = q;
                }
            }
            if (p < n)
            {
                FailExpecting("port number", p);
            }
            return p;
        }

        // The end of an IPv4 address (with each part at most 255), or -1 if there isn't one.
        private int ScanIPv4Address(int start, int n, bool strict)
        {
            var p = start;
            int q;
            var m = ScanClass(p, n, DigitOrDot);
            if (m <= p || (strict && m != n))
            {
                return -1;
            }
            for (var part = 0; ; part++)
            {
                if ((q = ScanByte(p, m)) <= p)
                {
                    break;
                }
                p = q;
                if (part == 3)
                {
                    if (q < m)
                    {
                        break;
                    }
                    return q;
                }
                if ((q = ScanChar(p, m, '.')) <= p)
                {
                    break;
                }
                p = q;
            }
            Fail("Malformed IPv4 address", q);
            return -1;
        }

        private int TakeIPv4Address(int start, int n, string expected)
        {
            var p = ScanIPv4Address(start, n, true);
            if (p <= start)
            {
                FailExpecting(expected, start);
            }
            return p;
        }

        private int ParseIPv4Address(int start, int n)
        {
            int p;
            try
            {
                p = ScanIPv4Address(start, n, false);
            }
            catch (FormatException)
            {
                return -1;
            }
            if (p > start && p < n && input[p] != ':')
            {
                // only a port may follow an address
                p = -1;
            }
            if (p > start)
            {
                uri.Host = input.Substring(start, p - start);
            }
            return p;
        }

        private int ScanByte(int start, int n)
        {
            var p = start;
            var q = ScanClass(p, n, Digit);
            if (q <= p)
            {
                return q;
            }
            // Java's Integer.parseInt; a value too big for an int is no byte either
            if (!int.TryParse(input.Substring(p, q - p), NumberStyles.None, CultureInfo.InvariantCulture, out var v) || v > 255)
            {
                return p;
            }
            return q;
        }

        private int ParseHostname(int start, int n)
        {
            var p = start;
            int q;
            var l = -1; // the start of the last label
            do
            {
                // domainlabel = alphanum [ *( alphanum | "-" ) alphanum ]
                q = ScanClass(p, n, AlphaNum);
                if (q <= p)
                {
                    break;
                }
                l = p;
                p = q;
                q = ScanClass(p, n, AlphaNumOrDash);
                if (q > p)
                {
                    if (input[q - 1] == '-')
                    {
                        Fail("Illegal character in hostname", q - 1);
                    }
                    p = q;
                }
                q = ScanChar(p, n, '.');
                if (q <= p)
                {
                    break;
                }
                p = q;
            }
            while (p < n);

            if (p < n && !At(p, n, ':'))
            {
                Fail("Illegal character in hostname", p);
            }
            if (l < 0)
            {
                FailExpecting("hostname", start);
            }
            // a fully qualified host name's last label starts with a letter
            if (l > start && !Alpha.Matches(input[l]))
            {
                Fail("Illegal character in hostname", l);
            }
            uri.Host = input.Substring(start, p - start);
            return p;
        }

        private int ParseIPv6Reference(int start, int n)
        {
            var p = start;
            var compressedZeros = false;
            var q = ScanHexSeq(p, n);
            if (q > p)
            {
                p = q;
                if (At(p, n, ':') && At(p + 1, n, ':'))
                {
                    compressedZeros = true;
                    p = ScanHexPost(p + 2, n);
                }
                else if (At(p, n, ':'))
                {
                    p = TakeIPv4Address(p + 1, n, "IPv4 address");
                    _ipv6ByteCount += 4;
                }
            }
            else if (At(p, n, ':') && At(p + 1, n, ':'))
            {
                compressedZeros = true;
                p = ScanHexPost(p + 2, n);
            }
            if (p < n)
            {
                Fail("Malformed IPv6 address", start);
            }
            if (_ipv6ByteCount > 16)
            {
                Fail("IPv6 address too long", start);
            }
            if (!compressedZeros && _ipv6ByteCount < 16)
            {
                Fail("IPv6 address too short", start);
            }
            if (compressedZeros && _ipv6ByteCount == 16)
            {
                Fail("Malformed IPv6 address", start);
            }
            return p;
        }

        private int ScanHexPost(int start, int n)
        {
            var p = start;
            if (p == n)
            {
                return p;
            }
            var q = ScanHexSeq(p, n);
            if (q > p)
            {
                p = q;
                if (At(p, n, ':'))
                {
                    p++;
                    p = TakeIPv4Address(p, n, "hex digits or IPv4 address");
                    _ipv6ByteCount += 4;
                }
            }
            else
            {
                p = TakeIPv4Address(p, n, "hex digits or IPv4 address");
                _ipv6ByteCount += 4;
            }
            return p;
        }

        private int ScanHexSeq(int start, int n)
        {
            var p = start;
            var q = ScanClass(p, n, Hex);
            if (q <= p)
            {
                return -1;
            }
            if (At(q, n, '.'))
            {
                // the start of an IPv4 address
                return -1;
            }
            if (q > p + 4)
            {
                Fail("IPv6 hexadecimal digit sequence too long", p);
            }
            _ipv6ByteCount += 2;
            p = q;
            while (p < n)
            {
                if (!At(p, n, ':') || At(p + 1, n, ':'))
                {
                    break;
                }
                p++;
                q = ScanClass(p, n, Hex);
                if (q <= p)
                {
                    FailExpecting("digits for an IPv6 address", p);
                }
                if (At(q, n, '.'))
                {
                    // the start of an IPv4 address
                    p--;
                    break;
                }
                if (q > p + 4)
                {
                    Fail("IPv6 hexadecimal digit sequence too long", p);
                }
                _ipv6ByteCount += 2;
                p = q;
            }
            return p;
        }

        // -- Scanning --

        private bool At(int p, int n, char c) => p < n && input[p] == c;

        private int ScanChar(int p, int n, char c) => At(p, n, c) ? p + 1 : p;

        // The index of the first character in [start, n) that's in "stop" (or n if there's none),
        // or -1 if a character in "err" comes first.
        private int Scan(int start, int n, string err, string stop)
        {
            var p = start;
            while (p < n)
            {
                var c = input[p];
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

        // The end of the characters from start that the class allows; a malformed escape fails.
        private int ScanClass(int start, int n, CharClass cls)
        {
            var p = start;
            while (p < n)
            {
                var c = input[p];
                if (cls.Matches(c))
                {
                    p++;
                    continue;
                }
                if (cls.Escaped)
                {
                    var q = ScanEscape(p, n, c);
                    if (q > p)
                    {
                        p = q;
                        continue;
                    }
                }
                break;
            }
            return p;
        }

        private int ScanEscape(int p, int n, char c)
        {
            if (c == '%')
            {
                if (p + 3 <= n && Hex.Matches(input[p + 1]) && Hex.Matches(input[p + 2]))
                {
                    return p + 3;
                }
                Fail("Malformed escape pair", p);
            }
            else if (c > 128 && !IsSpaceChar(c) && !IsIsoControl(c))
            {
                // an "other" character
                return p + 1;
            }
            return p;
        }

        private void CheckChars(int start, int end, CharClass cls, string what)
        {
            var p = ScanClass(start, end, cls);
            if (p < end)
            {
                Fail("Illegal character in " + what, p);
            }
        }

        private void CheckChar(int p, CharClass cls, string what) => CheckChars(p, p + 1, cls, what);

        private void Fail(string reason, int p) => throw JavaUri.Fail(reason, input, p);

        private void FailExpecting(string expected, int p) => Fail("Expected " + expected, p);
    }

    // -- Escapes ------------------------------------------------------------------------------

    private const string HexDigits = "0123456789ABCDEF";

    private static void AppendEscape(StringBuilder sb, byte b) =>
        sb.Append('%').Append(HexDigits[(b >> 4) & 0x0f]).Append(HexDigits[b & 0x0f]);

    // Escapes the characters the class doesn't allow: ASCII ones as %hh, and (where escapes are
    // allowed) non-ASCII spaces and controls as their UTF-8 bytes, as Java's quote.
    private static string Quote(string s, CharClass cls)
    {
        StringBuilder? sb = null;
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (c < 0x80)
            {
                if (!cls.Matches(c))
                {
                    sb ??= new StringBuilder(s, 0, i, s.Length + 16);
                    AppendEscape(sb, (byte)c);
                }
                else
                {
                    sb?.Append(c);
                }
            }
            else if (cls.Escaped && (IsSpaceChar(c) || IsIsoControl(c)))
            {
                sb ??= new StringBuilder(s, 0, i, s.Length + 16);
                foreach (var b in Encoding.UTF8.GetBytes(c.ToString()))
                {
                    AppendEscape(sb, b);
                }
            }
            else
            {
                sb?.Append(c);
            }
        }
        return sb?.ToString() ?? s;
    }

    // Decodes the escapes, as Java's decode: each run of escapes is decoded as UTF-8, with
    // U+FFFD for a malformed sequence; a "%" between square brackets is left alone.
    internal static string? Decode(string? s)
    {
        if (s is null || s.IndexOf('%') < 0)
        {
            return s;
        }
        var n = s.Length;
        var sb = new StringBuilder(n);
        var bytes = new List<byte>();
        var betweenBrackets = false;
        var i = 0;
        while (i < n)
        {
            var c = s[i];
            if (c == '[')
            {
                betweenBrackets = true;
            }
            else if (betweenBrackets && c == ']')
            {
                betweenBrackets = false;
            }
            if (c != '%' || betweenBrackets)
            {
                sb.Append(c);
                i++;
                continue;
            }
            bytes.Clear();
            while (i < n && s[i] == '%')
            {
                bytes.Add((byte)((HexValue(s[i + 1]) << 4) | HexValue(s[i + 2])));
                i += 3;
            }
            sb.Append(Encoding.UTF8.GetString(bytes.ToArray()));
        }
        return sb.ToString();
    }

    private static int HexValue(char c) => c <= '9' ? c - '0' : (c | 0x20) - 'a' + 10;
}
