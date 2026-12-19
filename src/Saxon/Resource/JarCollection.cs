// Ported from net/sf/saxon/resource/JarCollection.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Resource;

/// <summary>
/// A collection of the entries of a ZIP or JAR file. (Java <c>JarCollection</c>.)
/// </summary>
internal class JarCollection : AbstractResourceCollection
{
    private readonly IXPathContext _context;
    private readonly string _collectionUri;
    private ISpaceStrippingRule? _whitespaceRules;

    /// <summary>Makes the collection of a ZIP or JAR file.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="collectionUri">The file's absolute URI.</param>
    /// <param name="parameters">The URI's query parameters, or null.</param>
    public JarCollection(IXPathContext context, string collectionUri, URIQueryParameters? parameters)
        : base((context ?? throw new ArgumentNullException(nameof(context))).Configuration)
    {
        _context = context;
        _collectionUri = collectionUri;
        Params = parameters;
    }

    /// <inheritdoc/>
    public override bool StripWhitespace(ISpaceStrippingRule? rules)
    {
        _whitespaceRules = rules;
        return true;
    }

    /// <inheritdoc/>
    public override string? CollectionUri => _collectionUri;

    /// <inheritdoc/>
    public override IEnumerable<string> GetResourceUris(IXPathContext context)
    {
        var filter = Params?.FilenameFilter;
        using var zip = GetZipInputStream();
        var result = new List<string>();
        try
        {
            var dirStr = "";
            // Java bug 102: the loop calls getNextEntry() a second time at the end of each pass,
            // so every other entry is skipped. The port reads every entry.
            for (var entry = zip.GetNextEntry(); entry is not null; entry = zip.GetNextEntry())
            {
                if (entry.IsDirectory)
                {
                    dirStr = entry.Name;
                    continue;
                }
                var entryName = entry.Name;
                if (filter is not null)
                {
                    dirStr = DirectoryOf(dirStr, entryName);
                    if (filter.Accept(dirStr, entryName))
                    {
                        result.Add(MakeResourceUri(entryName));
                    }
                }
                else
                {
                    result.Add(MakeResourceUri(entryName));
                }
            }
        }
        catch (IOException e)
        {
            throw new XPathException("Unable to extract entry in JAR/ZIP file: " + _collectionUri, e);
        }
        return result;
    }

    private static string DirectoryOf(string dirStr, string entryName)
    {
        if (dirStr.Length == 0 || !entryName.Contains(dirStr))
        {
            var slash = entryName.LastIndexOf('/');
            return slash >= 0 ? entryName.Substring(0, slash) : "";
        }
        return dirStr;
    }

    // Opens the ZIP file. It's read from the stream, one entry at a time, as Java's
    // ZipInputStream does; a stream that can't seek, and the content of an entry named by a
    // jar: URI, is first copied to a temporary file, deleted when the reader is disposed of.
    private JavaZipInputStream GetZipInputStream()
    {
        // The Java opens the URI with java.net.URL. A jar: URI names an entry of an archive,
        // which is itself read as a ZIP file; one with no entry name fails.
        try
        {
            if (!_collectionUri.StartsWith("jar:", StringComparison.Ordinal))
            {
                return JavaZipInputStream.Open(ResourceLoader.UrlStream(Config, _collectionUri));
            }
            var bang = _collectionUri.IndexOf("!/", StringComparison.Ordinal);
            if (bang < 0)
            {
                throw new XPathException("Malformed JAR/ZIP file URI: " + _collectionUri,
                    new FormatException("no !/ in spec"));
            }
            var entryName = _collectionUri.Substring(bang + 2);
            if (entryName.Length == 0)
            {
                throw new IOException("no entry name specified");
            }
            var outerUri = _collectionUri.Substring(4, bang - 4);
            using var outer = JavaZipInputStream.Open(ResourceLoader.UrlStream(Config, outerUri));
            for (var e = outer.GetNextEntry(); e is not null; e = outer.GetNextEntry())
            {
                if (e.Name == entryName)
                {
                    var temp = JavaZipInputStream.CreateTemporaryFile();
                    try
                    {
                        outer.CopyContentTo(temp);
                        return new JavaZipInputStream(temp);
                    }
                    catch
                    {
                        temp.Dispose();
                        throw;
                    }
                }
            }
            throw new FileNotFoundException("JAR entry " + entryName + " not found in " + outerUri);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Net.WebException)
        {
            throw new XPathException("Unable to get input stream for JAR/ZIP file connection: " + _collectionUri, e);
        }
    }

    /// <inheritdoc/>
    public override IEnumerable<IResource?> GetResources(IXPathContext context)
    {
        var filter = Params?.FilenameFilter;
        var zip = GetZipInputStream();
        return Iterate(zip, filter);
    }

    private string MakeResourceUri(string entryName) =>
        (_collectionUri.StartsWith("jar:", StringComparison.Ordinal) ? "" : "jar:") + _collectionUri + "!/" + entryName;

    // Java JarIterator.
    private IEnumerable<IResource> Iterate(JavaZipInputStream zip, URIQueryParameters.RegexFilter? filter)
    {
        // The file is closed (and a temporary copy deleted) when the iteration ends or is
        // disposed of.
        try
        {
            var options = OptionsFromQueryParameters(Params, _context).WithSpaceStrippingRule(_whitespaceRules);
            var metadata = Params?.MetaData == true;
            var dirStr = "";
            while (true)
            {
                JavaZipEntry? entry;
                IResource next;
                FailedResource? failed = null;
                try
                {
                    entry = zip.GetNextEntry();
                }
                catch (IOException e)
                {
                    entry = null;
                    failed = new FailedResource(null, new XPathException(JavaZipInputStream.JavaToString(e), e));
                }
                if (failed is not null)
                {
                    // The port stops here: reading on from a corrupt header would fail again.
                    yield return failed;
                    yield break;
                }
                if (entry is null)
                {
                    yield break;
                }
                if (entry.IsDirectory)
                {
                    dirStr = entry.Name;
                    continue;
                }
                var entryName = entry.Name;
                if (filter is not null)
                {
                    dirStr = DirectoryOf(dirStr, entryName);
                    if (!filter.Accept(dirStr, entryName))
                    {
                        continue;
                    }
                }
                byte[] content;
                try
                {
                    content = zip.ReadContent();
                }
                catch (IOException err)
                {
                    // The Java throws this as an UncheckedXPathException, which ends the collection
                    // rather than giving a failed resource.
                    throw new XPathException(JavaZipInputStream.JavaToString(err), err);
                }
                string? resourceUri = null;
                try
                {
                    var details = new InputDetails { BinaryContent = content };
                    details.ContentType = Params?.ContentType ?? GuessContentTypeFromName(entry.Name)
                        ?? GuessContentTypeFromContent(details.BinaryContent);
                    details.ParseOptions = options;
                    resourceUri = MakeResourceUri(entry.Name);
                    details.ResourceUri = resourceUri;
                    next = MakeResource(_context, details);
                    if (metadata)
                    {
                        next = new MetadataResource(resourceUri, next, MakeProperties(entry), _context);
                    }
                }
                catch (XPathException e)
                {
                    next = new FailedResource(resourceUri, e);
                }
                yield return next;
            }
        }
        finally
        {
            zip.Dispose();
        }
    }

    /// <summary>The metadata of an entry (Java <c>makeProperties(ZipEntry)</c>).</summary>
    /// <param name="entry">The entry.</param>
    private static Dictionary<string, IGroundedValue> MakeProperties(JavaZipEntry entry)
    {
        var map = new Dictionary<string, IGroundedValue>(10, StringComparer.Ordinal)
        {
            // ZipInputStream never reads an entry's comment, so this is always "".
            ["comment"] = StringValue.MakeStringValue(null),
            ["compressed-size"] = new Int64Value(entry.CompressedSize),
            ["crc"] = new Int64Value(entry.Crc),
        };
        if (entry.Extra is { } extra)
        {
            map["extra"] = new Base64BinaryValue(extra);
        }
        map["compression-method"] = new Int64Value(entry.Method);
        map["entry-name"] = StringValue.MakeStringValue(entry.Name);
        map["size"] = new Int64Value(entry.Size);
        try
        {
            map["last-modified"] = DateTimeValue.FromEpochMilliseconds(entry.Time);
        }
        catch (XPathException)
        {
            // As in the Java, a time that can't be represented is left out.
        }
        return map;
    }
}
