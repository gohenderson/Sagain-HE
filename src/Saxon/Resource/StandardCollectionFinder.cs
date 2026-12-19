// Ported from net/sf/saxon/resource/StandardCollectionFinder.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Regex;
using Sagain.Str;
using Sagain.Trans;

namespace Sagain.Resource;

/// <summary>
/// The default <see cref="CollectionFinder"/>: a <c>file:</c> URI of a directory is a
/// <see cref="DirectoryCollection"/>, a ZIP or JAR file a <see cref="JarCollection"/>, and
/// anything else a <see cref="CatalogCollection"/> (an XML catalog of documents). (Java
/// <c>StandardCollectionFinder</c>.)
/// </summary>
/// <remarks>
/// A URI whose scheme <see cref="Configuration.ProtocolRestrictor"/> doesn't allow is refused.
/// The Java takes the pattern for ZIP URIs from <c>Feature.ZIP_URI_PATTERN</c>, which isn't ported either, so the
/// default pattern is used.
/// </remarks>
internal class StandardCollectionFinder
{
    private const string DefaultZipUriPattern = "^jar:|\\.jar$|\\.zip$|\\.docx$|\\.xlsx$";

    /// <summary>Finds the collection for a URI (the <see cref="CollectionFinder"/> delegate).</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="collectionUri">The absolute collection URI, with any query parameters.</param>
    /// <exception cref="XPathException">The URI is invalid (FODC0004), or names a file that
    /// doesn't exist (FODC0002), or has invalid query parameters.</exception>
    public virtual IResourceCollection? FindCollection(IXPathContext context, string collectionUri)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        AbstractResourceCollection.CheckNotNull(collectionUri, context);
        URIQueryParameters? parameters = null;
        try
        {
            var relativeUri = new JavaUri(ResolveUri.EscapeSpaces(collectionUri));
            var query = relativeUri.DecodedQuery;
            if (query is not null)
            {
                var q = collectionUri.IndexOf('?');
                parameters = new URIQueryParameters(query, context.Configuration);
                collectionUri = ResolveUri.EscapeSpaces(collectionUri.Substring(0, q));
            }
        }
        catch (FormatException)
        {
            throw new XPathException("Invalid relative URI " + Err.Wrap(collectionUri, Err.Value)
                                     + " passed to collection() function")
                .WithErrorCode("FODC0004").WithXPathContext(context);
        }
        JavaUri resolvedUri;
        try
        {
            resolvedUri = new JavaUri(collectionUri);
        }
        catch (FormatException e)
        {
            throw new XPathException(e.Message, e);
        }
        if (!context.Configuration.ProtocolRestrictor.Test(resolvedUri))
        {
            throw new XPathException("URI scheme '" + resolvedUri.Scheme + "' has been disallowed");
        }
        if (resolvedUri.Scheme == "file")
        {
            // Java bug 103: new File(URI) fails with an IllegalArgumentException for a file: URI
            // with an authority, a fragment or no hierarchical path, which escapes Saxon as a
            // Java exception. The port raises FODC0002, with the same message.
            string file;
            try
            {
                file = JavaFile.FromUri(resolvedUri);
            }
            catch (ArgumentException e)
            {
                throw new XPathException(e.Message, "FODC0002", context);
            }
            CheckFileExists(file, resolvedUri, context);
            if (Directory.Exists(file))
            {
                return new DirectoryCollection(context.Configuration, collectionUri, file, parameters);
            }
        }
        if (IsJarFileUri(collectionUri) ||
            ARegularExpression.Compile(DefaultZipUriPattern, "").ContainsMatch(StringView.Tidy(collectionUri)))
        {
            return new JarCollection(context, collectionUri, parameters);
        }
        return new CatalogCollection(context.Configuration, collectionUri);
    }

    /// <summary>Whether a URI is of a JAR, ZIP or DOCX file, or a <c>jar:</c> URI.</summary>
    /// <param name="collectionUri">The URI.</param>
    protected virtual bool IsJarFileUri(string collectionUri)
    {
        if (collectionUri is null)
        {
            throw new ArgumentNullException(nameof(collectionUri));
        }
        return collectionUri.EndsWith(".jar", StringComparison.Ordinal) ||
               collectionUri.EndsWith(".zip", StringComparison.Ordinal) ||
               collectionUri.EndsWith(".docx", StringComparison.Ordinal) ||
               collectionUri.StartsWith("jar:", StringComparison.Ordinal);
    }

    /// <summary>Fails with FODC0002 if a file or directory doesn't exist.</summary>
    /// <param name="file">The file's path.</param>
    /// <param name="resolvedUri">Its URI, for the message.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">It doesn't exist.</exception>
    internal static void CheckFileExists(string file, JavaUri resolvedUri, IXPathContext? context)
    {
        if (!File.Exists(file) && !Directory.Exists(file))
        {
            throw new XPathException("The file or directory " + resolvedUri + " does not exist")
                .WithErrorCode("FODC0002")
                .WithXPathContext(context);
        }
    }
}
