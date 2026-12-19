// Ported from net/sf/saxon/lib/StandardResultDocumentResolver.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using System.Text;
using Sagain.Event;
using Sagain.Expr;
using Sagain.Functions;
using Sagain.Resource;
using Sagain.Serialize;
using Sagain.Str;
using Sagain.Trans;

namespace Sagain.Lib;

/// <summary>
/// The default <see cref="IResultDocumentResolver"/>: resolves the <c>href</c> of
/// <c>xsl:result-document</c> against the base output URI and serializes the result to that
/// file.
/// </summary>
/// <remarks>
/// Only <c>file:</c> URIs are written (SECURITY.md); the Java also opens a connection for
/// other schemes. The file is written in the serialization's encoding; the Java's character
/// references for characters the encoding can't represent come with the byte-level
/// serializer.
/// </remarks>
internal class StandardResultDocumentResolver : IResultDocumentResolver
{
    /// <summary>The shared instance.</summary>
    public static StandardResultDocumentResolver Instance { get; } = new();

    /// <inheritdoc/>
    public virtual IReceiver Resolve(IXPathContext context, string href, string? baseUri, SerializationProperties properties)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (properties is null)
        {
            throw new ArgumentNullException(nameof(properties));
        }
        var absoluteUri = ResolveUri(href, baseUri);
        var writer = CreateWriter(absoluteUri, properties);
        var factory = context.Configuration.SerializerFactory;
        var pipe = context.Controller!.MakePipelineConfiguration();
        // The Java's close(Result) closes the file once the result is written.
        var receiver = new ClosingReceiver(factory.GetReceiver(writer, properties, pipe), writer)
        {
            SystemId = absoluteUri,
        };
        return receiver;
    }

    // Closes the file after the serializer is closed.
    private sealed class ClosingReceiver(IReceiver next, IUnicodeWriter writer) : ProxyReceiver(next)
    {
        public override void Close()
        {
            try
            {
                base.Close();
            }
            catch
            {
                try
                {
                    writer.Close();
                }
                catch (IOException)
                {
                    // the original error is the one to report
                }
                throw;
            }
            try
            {
                writer.Close();
            }
            catch (IOException err)
            {
                throw new XPathException("Failed while closing output file", err);
            }
        }
    }

    /// <summary>Resolves an <c>href</c> against the base output URI.</summary>
    /// <param name="href">The URI, or empty for the base output URI.</param>
    /// <param name="baseUri">The base output URI, or null if it's unknown.</param>
    /// <returns>The absolute URI.</returns>
    /// <exception cref="XPathException">A URI isn't valid, or a relative one has no base.</exception>
    public static string ResolveUri(string href, string? baseUri)
    {
        if (href is null)
        {
            throw new ArgumentNullException(nameof(href));
        }
        var which = "base";
        try
        {
            JavaUri absoluteUri;
            if (href.Length == 0)
            {
                absoluteUri = new JavaUri(baseUri ?? throw new XPathException("The system identifier of the principal output file is unknown"));
            }
            else
            {
                which = "relative";
                absoluteUri = new JavaUri(href);
            }
            if (absoluteUri.Scheme is null)
            {
                if (baseUri is null)
                {
                    throw new XPathException("The system identifier of the principal output file is unknown");
                }
                which = "base";
                var b = new JavaUri(baseUri);
                which = "relative";
                absoluteUri = b.Resolve(href);
            }
            return absoluteUri.ToString();
        }
        catch (FormatException err)
        {
            throw new XPathException("Invalid syntax for " + which + " URI", err);
        }
    }

    /// <summary>Opens the destination of an absolute URI for writing.</summary>
    /// <param name="absoluteUri">The URI.</param>
    /// <param name="properties">The serialization parameters, which give the encoding.</param>
    /// <exception cref="XPathException">The URI isn't a <c>file:</c> URI, or the file can't be written.</exception>
    protected virtual IUnicodeWriter CreateWriter(string absoluteUri, SerializationProperties properties)
    {
        if (absoluteUri is null)
        {
            throw new ArgumentNullException(nameof(absoluteUri));
        }
        if (properties is null)
        {
            throw new ArgumentNullException(nameof(properties));
        }
        if (!absoluteUri.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
        {
            throw new XPathException("Specified protocol does not allow output: " + absoluteUri);
        }
        var encoding = GetEncoding(properties.GetProperty(OutputKeys.Encoding));
        return new UnicodeWriterToWriter(new StreamWriter(MakeOutputFile(absoluteUri), encoding));
    }

    /// <summary>Opens a file for writing, creating it or replacing what's there.</summary>
    /// <param name="absoluteUri">The file's <c>file:</c> URI.</param>
    /// <exception cref="XPathException">SXRD0004: the file is a directory or can't be written.</exception>
    public static Stream MakeOutputFile(string absoluteUri)
    {
        lock (Instance)
        {
            string path;
            try
            {
                path = ResourceLoader.FileUrlToPath(absoluteUri);
            }
            catch (IOException e)
            {
                throw new XPathException("Cannot write to URI " + absoluteUri + " (" + e.Message + ")");
            }
            if (Directory.Exists(path))
            {
                throw new XPathException("Cannot write to a directory: " + absoluteUri, SaxonErrorCode.SXRD0004);
            }
            try
            {
                var dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                return new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                throw new XPathException("Cannot write to URI " + absoluteUri, SaxonErrorCode.SXRD0004);
            }
        }
    }

    internal static Encoding GetEncoding(string? name)
    {
        if (name is null || string.Equals(name, "UTF-8", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, "UTF8", StringComparison.OrdinalIgnoreCase))
        {
            return new UTF8Encoding(false);
        }
        try
        {
            return Encoding.GetEncoding(name);
        }
        catch (ArgumentException)
        {
            throw new XPathException("Unknown encoding requested: " + name, "SESU0007");
        }
    }
}
