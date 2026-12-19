// Ported from net/sf/saxon/functions/ResolveURI.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:resolve-uri()</c>.</summary>
/// <remarks>
/// URIs are parsed and resolved as Java's <c>java.net.URI</c> does (<see cref="JavaUri"/>), so
/// the results are Saxon's on Java. A base URI in the <c>jar:</c> scheme, or a Windows UNC
/// base (<c>file:////</c>), which the Java resolves with <c>java.net.URL</c> and its protocol
/// handlers, isn't supported yet.
/// </remarks>
internal class ResolveUri : SystemFunction
{
    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var arg0 = (AtomicValue?)arguments[0].Head();
        if (arg0 is null)
        {
            return EmptySequence.Instance;
        }
        var relative = arg0.StringValue;
        string base_;
        IItem? baseArg = null;
        if (Arity == 2)
        {
            baseArg = arguments[1].Head();
        }
        if (baseArg is not null)
        {
            base_ = baseArg.StringValue;
        }
        else
        {
            base_ = StaticBaseUriString
                ?? throw new XPathException("Base URI in static context of resolve-uri() is unknown", "FONS0005", context);
        }
        return Resolve(base_, relative, context);
    }

    private static AnyUriValue Resolve(string @base, string relative, IXPathContext context)
    {
        // Rule 4: resolve as RFC 3986 does, treating any character that isn't allowed in a URI
        // as an unreserved character, with no percent-encoding. Java's URI rejects spaces, so
        // they are escaped here and unescaped at the end (so any %20 in the input comes out as a
        // space too).
        var escaped = false;
        var original = relative;
        if (relative.IndexOf(' ') >= 0)
        {
            relative = EscapeSpaces(relative);
            escaped = true;
        }
        if (@base.IndexOf(' ') >= 0)
        {
            @base = EscapeSpaces(@base);
            escaped = true;
        }

        JavaUri relativeUri;
        try
        {
            relativeUri = new JavaUri(relative);
        }
        catch (FormatException e)
        {
            throw new XPathException("Relative URI " + Err.Wrap(relative) + " is invalid: " + e.Message,
                "FORG0002", context);
        }
        if (relativeUri.IsAbsolute)
        {
            // Java bug not kept: the Java returns the relative URI with its spaces escaped
            // (resolve-uri('http://x/a b') gives http://x/a%20b), though nothing is to be
            // percent-encoded; it's returned as it was given (SAXON-BUGS.md).
            return new AnyUriValue(original);
        }

        JavaUri absoluteUri;
        try
        {
            absoluteUri = new JavaUri(@base);
        }
        catch (FormatException e)
        {
            throw new XPathException("Base URI " + Err.Wrap(@base) + " is invalid: " + e.Message,
                "FORG0002", context);
        }
        if (!absoluteUri.IsAbsolute)
        {
            throw new XPathException("Base URI " + Err.Wrap(@base) + " is not an absolute URI", "FORG0002", context);
        }
        var isJar = @base.StartsWith("jar:", StringComparison.Ordinal);
        if (absoluteUri.IsOpaque && !isJar)
        {
            // jar: URIs are allowed, though they aren't hierarchic
            throw new XPathException("Base URI " + Err.Wrap(@base) + " is a non-hierarchic URI", "FORG0002", context);
        }
        var fragment = absoluteUri.Fragment;
        if (!string.IsNullOrEmpty(fragment))
        {
            throw new XPathException("Base URI " + Err.Wrap(@base) + " contains a fragment identifier", "FORG0002", context);
        }
        if (!isJar && absoluteUri.Path is not null && absoluteUri.Path.Length == 0)
        {
            // http://www.example.com becomes http://www.example.com/
            try
            {
                absoluteUri = JavaUri.FromComponents(absoluteUri.Scheme, absoluteUri.DecodedUserInfo,
                    absoluteUri.Host, absoluteUri.Port, "/", absoluteUri.DecodedQuery, absoluteUri.DecodedFragment);
            }
            catch (FormatException)
            {
                throw new XPathException("Failed to parse JAR scheme URI " + Err.Wrap(absoluteUri.ToAsciiString()),
                    "FORG0002", context);
            }
            @base = absoluteUri.ToString();
        }

        JavaUri resolved;
        try
        {
            resolved = MakeAbsolute(relative, @base);
        }
        catch (FormatException e)
        {
            throw new XPathException(e.Message, "FORG0002");
        }
        if (!resolved.ToAsciiString().StartsWith("file:////", StringComparison.Ordinal))
        {
            resolved = resolved.Normalize();
        }
        // Escapes in the input stay escaped in the output (with non-ASCII characters escaped too).
        var inputIsPercentEncoded = @base.IndexOf('%') >= 0 || relative.IndexOf('%') >= 0;
        var resolvedString = inputIsPercentEncoded ? resolved.ToAsciiString() : resolved.ToString();
        var result = escaped ? UnescapeSpaces(resolvedString) : resolvedString;
        // Even normalized, a URI can end with ".." or "../" segments (XSLT 3.0's resolve-uri-022);
        // they are taken off.
        while (result.EndsWith("..", StringComparison.Ordinal))
        {
            result = result.Substring(0, result.Length - 2);
        }
        while (result.EndsWith("../", StringComparison.Ordinal))
        {
            result = result.Substring(0, result.Length - 3);
        }
        return new AnyUriValue(result);
    }

    /// <summary>
    /// Makes a URI absolute by resolving it against a base, as Java's <c>URI.resolve</c> does.
    /// </summary>
    /// <param name="relativeUri">The URI to resolve; null if the base is absolute.</param>
    /// <param name="base">The base URI; null or empty if the relative URI is absolute.</param>
    /// <exception cref="FormatException">A URI isn't valid, or can't be resolved (Java
    /// <c>URISyntaxException</c>).</exception>
    /// <exception cref="NotSupportedException">The base is a <c>jar:</c> or <c>file:////</c>
    /// URI; these aren't ported yet.</exception>
    internal static JavaUri MakeAbsolute(string? relativeUri, string? @base)
    {
        JavaUri absoluteUri;
        if (relativeUri is null)
        {
            if (@base is null)
            {
                throw Failure("", "Relative and Base URI must not both be null");
            }
            absoluteUri = new JavaUri(EscapeSpaces(@base));
            if (!absoluteUri.IsAbsolute)
            {
                throw Failure(@base, "Relative URI not supplied, so base URI must be absolute");
            }
            return absoluteUri;
        }

        if (relativeUri.StartsWith("classpath:", StringComparison.Ordinal)
            || relativeUri.StartsWith("data:", StringComparison.Ordinal))
        {
            // These are absolute already
            return new JavaUri(relativeUri);
        }

        try
        {
            if (string.IsNullOrEmpty(@base))
            {
                absoluteUri = new JavaUri(relativeUri);
                if (!absoluteUri.IsAbsolute)
                {
                    var expandedBase = TryToExpand(@base);
                    if (expandedBase != @base)
                    {
                        // prevent infinite recursion
                        return MakeAbsolute(relativeUri, expandedBase);
                    }
                }
            }
            else if (@base!.StartsWith("jar:", StringComparison.Ordinal)
                || @base.StartsWith("file:////", StringComparison.Ordinal))
            {
                // The Java resolves these with java.net.URL, as java.net.URI can't
                throw new NotSupportedException("Resolving against a jar: or file://// base URI (java.net.URL) isn't ported yet");
            }
            else if (@base.StartsWith("classpath:", StringComparison.Ordinal))
            {
                absoluteUri = new JavaUri(relativeUri);
                if (!absoluteUri.IsAbsolute)
                {
                    // Resolve against a file: URI with the same path, then put the scheme back
                    var path = @base.Substring(10);
                    var fakeUri = path.StartsWith("/", StringComparison.Ordinal)
                        ? JavaUri.Create("file://" + path).Resolve(relativeUri)
                        : JavaUri.Create("file:///" + path).Resolve(relativeUri);
                    var cpath = fakeUri.DecodedPath!.Substring(1);
                    if (cpath.StartsWith("../", StringComparison.Ordinal))
                    {
                        throw new ArgumentException("Attempt to navigate above root: classpath:" + cpath);
                    }
                    absoluteUri = JavaUri.Create("classpath:" + cpath);
                }
            }
            else
            {
                JavaUri baseUri;
                try
                {
                    baseUri = new JavaUri(@base);
                }
                catch (FormatException e)
                {
                    throw Failure(@base, "Invalid base URI: " + e.Message);
                }
                var hash = @base.IndexOf('#');
                if (hash >= 0)
                {
                    @base = @base.Substring(0, hash);
                    try
                    {
                        baseUri = new JavaUri(@base);
                    }
                    catch (FormatException e)
                    {
                        throw Failure(@base, "Invalid base URI: " + e.Message);
                    }
                }
                JavaUri absOrRel;
                try
                {
                    absOrRel = new JavaUri(relativeUri); // to check it
                }
                catch (FormatException e)
                {
                    throw Failure(@base, "Invalid relative URI: " + e.Message);
                }
                absoluteUri = absOrRel.IsAbsolute ? absOrRel
                    : relativeUri.Length == 0 ? baseUri : baseUri.Resolve(relativeUri);
            }
        }
        catch (ArgumentException)
        {
            // as thrown by Resolve for a bad URI
            throw Failure(relativeUri, "Cannot resolve URI against base " + Err.Wrap(@base));
        }
        return absoluteUri;
    }

    // Java: new URISyntaxException(input, reason), whose message is reason + ": " + input.
    private static FormatException Failure(string input, string reason) => new(reason + ": " + input);

    /// <summary>Replaces each space with <c>%20</c>.</summary>
    /// <param name="s">The string.</param>
    public static string EscapeSpaces(string s) =>
        (s ?? throw new ArgumentNullException(nameof(s))).Replace(" ", "%20");

    /// <summary>Replaces each <c>%20</c> with a space.</summary>
    /// <param name="uri">The URI.</param>
    public static string UnescapeSpaces(string uri) =>
        (uri ?? throw new ArgumentNullException(nameof(uri))).Replace("%20", " ");

    /// <summary>
    /// Makes a system ID absolute if it isn't a URL already, by resolving it against the current
    /// directory; an empty or null system ID becomes the current directory's URI.
    /// </summary>
    /// <param name="systemId">The system ID, or null.</param>
    /// <returns>The URL, or the system ID unchanged if it can't be resolved.</returns>
    public static string TryToExpand(string? systemId)
    {
        if (string.IsNullOrEmpty(systemId))
        {
            return ResolveAgainstCurrentDirectory("");
        }
        return IsJavaUrl(systemId!) ? systemId! : ResolveAgainstCurrentDirectory(systemId!);
    }

    // new URL(s) succeeds: s starts with a scheme that java.net.URL has a handler for.
    private static bool IsJavaUrl(string s)
    {
        var colon = s.IndexOf(':');
        if (colon < 1)
        {
            return false;
        }
        var scheme = s.Substring(0, colon).ToLowerInvariant();
        return scheme is "http" or "https" or "ftp" or "file" or "jar" or "mailto" or "jrt";
    }

    private static string ResolveAgainstCurrentDirectory(string systemId)
    {
        var dir = Environment.CurrentDirectory;
        if (!(dir.EndsWith("/", StringComparison.Ordinal) || systemId.StartsWith("/", StringComparison.Ordinal)))
        {
            dir += '/';
        }
        try
        {
            var currentDirectoryUri = JavaUri.Create(Resource.JavaFile.ToUri(dir));
            return currentDirectoryUri.Resolve(systemId).ToString();
        }
        catch (Exception e) when (e is FormatException or ArgumentException)
        {
            return systemId;
        }
    }
}
