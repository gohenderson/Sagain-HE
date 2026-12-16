// Ported from net/sf/saxon/resource/ResourceLoader.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;

namespace Sagain.Resource;

/// <summary>
/// Opens resources by their URIs: the default way <c>doc()</c>, <c>unparsed-text()</c> and the
/// rest read a resource that no resolver has supplied.
/// </summary>
/// <remarks>
/// Only <c>file:</c> URIs are read (SECURITY.md: no network access by default). Saxon on Java
/// reads any URL Java can open, following HTTP redirects; here, a URI in another scheme fails
/// as an unreadable resource does, and an application that wants to read <c>http:</c> or other
/// resources supplies an <see cref="Lib.IResourceResolver"/>. Java's <c>classpath:</c> scheme has
/// no .NET equivalent either.
/// </remarks>
internal static class ResourceLoader
{
    /// <summary>Opens the resource at a URI for reading.</summary>
    /// <param name="config">The configuration, or null.</param>
    /// <param name="url">The absolute URI.</param>
    /// <exception cref="IOException">It can't be opened (including a URI in a scheme other than <c>file:</c>).</exception>
    public static Stream UrlStream(Configuration? config, string url)
    {
        if (url is null)
        {
            throw new ArgumentNullException(nameof(url));
        }
        if (config is not null && url.StartsWith("classpath:", StringComparison.Ordinal))
        {
            throw new IOException("classpath: URIs aren't supported on .NET: " + url);
        }
        return OpenUrl(url);
    }

    /// <summary>
    /// Opens a URI as text: in the requested encoding (UTF-8 by default), unless a byte order
    /// mark or XML declaration at its start shows another.
    /// </summary>
    /// <param name="config">The configuration, or null.</param>
    /// <param name="url">The absolute URI.</param>
    /// <param name="requestedEncoding">The encoding asked for, or null.</param>
    /// <exception cref="IOException">It can't be opened, or the encoding isn't known.</exception>
    public static TextReader UrlReader(Configuration? config, string url, string? requestedEncoding)
    {
        var stream = UrlStream(config, url);
        // (Content types only come from network connections, which aren't made.)
        string resourceEncoding;
        try
        {
            resourceEncoding = EncodingDetector.InferStreamEncoding(stream, requestedEncoding ?? "UTF-8", null, out stream);
        }
        catch (IOException)
        {
            resourceEncoding = "UTF-8";
        }
        return GetReaderFromStream(stream, resourceEncoding, false);
    }

    /// <summary>A reader of a stream in the named encoding (Java's name for it).</summary>
    /// <param name="stream">The bytes.</param>
    /// <param name="resourceEncoding">The encoding.</param>
    /// <param name="fallback">Whether to put U+FFFD for bytes that can't be decoded, instead of failing.</param>
    /// <exception cref="UnsupportedEncodingException">The encoding isn't known.</exception>
    public static TextReader GetReaderFromStream(Stream stream, string resourceEncoding, bool fallback)
    {
        try
        {
            return JavaCharsets.MakeReader(stream ?? throw new ArgumentNullException(nameof(stream)),
                resourceEncoding ?? throw new ArgumentNullException(nameof(resourceEncoding)), fallback);
        }
        catch (ArgumentException)
        {
            // The Java leaves the stream for the garbage collector to close; here it's closed
            // now, as Windows won't delete an open file.
            stream.Dispose();
            throw new UnsupportedEncodingException("Unable to get reader with encoding: " + resourceEncoding);
        }
    }

    // Opens a file: URI as Java's file URL handler does: the path, with its escapes decoded as
    // UTF-8, of a URI with no host or the host "localhost".
    private static FileStream OpenUrl(string url)
    {
        var path = FileUrlToPath(url);
        if (Directory.Exists(path))
        {
            throw new IOException(path + " (Is a directory)");
        }
        try
        {
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new IOException(path + " (" + e.Message + ")", e);
        }
    }

    // The local path of a file: URI, as Java's file URL handler finds it.
    internal static string FileUrlToPath(string url)
    {
        var colon = url.IndexOf(':');
        if (colon <= 0)
        {
            throw new IOException("no protocol: " + url);
        }
        var scheme = url.Substring(0, colon).ToLowerInvariant();
        if (scheme != "file")
        {
            throw new IOException("The default resource resolver reads only file: URIs (SECURITY.md): " + url);
        }
        var rest = url.Substring(colon + 1);
        var end = rest.IndexOfAny(['?', '#']);
        if (end >= 0)
        {
            rest = rest.Substring(0, end);
        }
        if (rest.StartsWith("//", StringComparison.Ordinal))
        {
            var slash = rest.IndexOf('/', 2);
            var host = slash < 0 ? rest.Substring(2) : rest.Substring(2, slash - 2);
            if (host.Length != 0 && !host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException("The default resource resolver doesn't read files on other hosts: " + url);
            }
            rest = slash < 0 ? "/" : rest.Substring(slash);
        }
        var path = DecodePath(rest);
        if (Path.DirectorySeparatorChar == '\\' && path.Length >= 3 && path[0] == '/' && path[2] == ':')
        {
            path = path.Substring(1); // /C:/dir/file
        }
        return path;
    }

    // Decodes %hh escapes, each run of them as UTF-8.
    private static string DecodePath(string s)
    {
        if (s.IndexOf('%') < 0)
        {
            return s;
        }
        var sb = new StringBuilder(s.Length);
        var bytes = new List<byte>();
        var i = 0;
        while (i < s.Length)
        {
            if (s[i] != '%')
            {
                sb.Append(s[i++]);
                continue;
            }
            bytes.Clear();
            while (i + 2 < s.Length && s[i] == '%' && Uri.IsHexDigit(s[i + 1]) && Uri.IsHexDigit(s[i + 2]))
            {
                bytes.Add(Convert.ToByte(s.Substring(i + 1, 2), 16));
                i += 3;
            }
            if (bytes.Count == 0)
            {
                sb.Append(s[i++]);
            }
            else
            {
                sb.Append(Encoding.UTF8.GetString(bytes.ToArray()));
            }
        }
        return sb.ToString();
    }
}

/// <summary>An encoding that isn't known (Java's <c>UnsupportedEncodingException</c>).</summary>
internal class UnsupportedEncodingException : IOException
{
    /// <summary>Creates the exception.</summary>
    public UnsupportedEncodingException()
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">The message.</param>
    public UnsupportedEncodingException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public UnsupportedEncodingException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
