// Ported from net/sf/saxon/resource/DirectoryCollection.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Functions;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Value;

namespace Saxon.Resource;

/// <summary>
/// A collection of the files in a directory (and, with <c>recurse=yes</c>, its subdirectories),
/// filtered by the URI's <c>select</c> or <c>match</c> parameter. (Java <c>DirectoryCollection</c>.)
/// </summary>
/// <remarks>
/// Files are listed in the order the file system gives them, as Java's <c>File.listFiles</c>
/// does. With <c>metadata=yes</c>, the properties <c>canonical-path</c>, <c>can-read</c>,
/// <c>can-write</c> and <c>can-execute</c> are .NET's nearest answers: the full path (symbolic
/// links aren't resolved), whether the file opens for reading, whether it isn't read-only, and
/// (on Unix, from .NET 7) whether an execute permission bit is set, or (elsewhere) true
/// (ARCHITECTURE.md, "Differences").
/// </remarks>
internal class DirectoryCollection : AbstractResourceCollection
{
    private readonly string _dirFile;
    private ISpaceStrippingRule? _whitespaceRules;

    /// <summary>Makes the collection of a directory.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="collectionUri">The collection URI, without its query.</param>
    /// <param name="file">The directory's path.</param>
    /// <param name="parameters">The URI's query parameters, or null.</param>
    /// <exception cref="XPathException">Can't happen: the empty query is valid.</exception>
    public DirectoryCollection(Configuration config, string collectionUri, string file, URIQueryParameters? parameters)
        : base(config)
    {
        CollectionUri = collectionUri ?? throw new ArgumentNullException(nameof(collectionUri));
        _dirFile = file;
        Params = parameters ?? new URIQueryParameters("", config);
    }

    /// <inheritdoc/>
    /// <returns>True: the collection strips its documents as it builds them.</returns>
    public override bool StripWhitespace(ISpaceStrippingRule? rules)
    {
        _whitespaceRules = rules;
        return true;
    }

    /// <inheritdoc/>
    public override IEnumerable<string> GetResourceUris(IXPathContext context) => DirectoryContents(_dirFile, Params);

    /// <inheritdoc/>
    public override IEnumerable<IResource?> GetResources(IXPathContext context)
    {
        var options = OptionsFromQueryParameters(Params, context).WithSpaceStrippingRule(_whitespaceRules);
        var metadata = Params!.MetaData == true;
        var inputs = GetResourceUris(context);
        return Resources();

        IEnumerable<IResource?> Resources()
        {
            foreach (var input in inputs)
            {
                yield return Resource(input);
            }
        }

        IResource? Resource(string input)
        {
            try
            {
                var details = GetInputDetails(input);
                details.ResourceUri = input;
                details.ParseOptions = options;
                if (Params.ContentType is { } ct)
                {
                    details.ContentType = ct;
                }
                IResource? resource = MakeResource(context, details);
                if (resource is not null)
                {
                    return metadata ? MakeMetadataResource(resource, details, context) : resource;
                }
                return null;
            }
            catch (XPathException e)
            {
                var onError = Params.OnError;
                if (onError == URIQueryParameters.OnErrorFail)
                {
                    return new FailedResource(input, e);
                }
                if (onError == URIQueryParameters.OnErrorWarning)
                {
                    context.Controller!.Warning("collection(): failed to parse " + input + ": " + e.Message, e.ShowErrorCode(), null);
                }
                // As in the Java, with no on-error parameter the resource is left out.
                return null;
            }
        }
    }

    private static MetadataResource MakeMetadataResource(IResource resource, InputDetails details, IXPathContext context)
    {
        var properties = new Dictionary<string, IGroundedValue>(StringComparer.Ordinal);
        try
        {
            var uri = new JavaUri(resource.ResourceUri!);
            if (details.ContentType is not null)
            {
                properties["content-type"] = StringValue.MakeStringValue(details.ContentType);
            }
            if (details.Encoding is not null)
            {
                properties["encoding"] = StringValue.MakeStringValue(details.Encoding);
            }
            if (uri.Scheme == "file")
            {
                var file = JavaFile.FromUri(uri);
                var info = new FileInfo(file);
                properties["path"] = StringValue.MakeStringValue(file);
                properties["absolute-path"] = StringValue.MakeStringValue(Path.GetFullPath(file));
                properties["canonical-path"] = StringValue.MakeStringValue(Path.GetFullPath(file));
                properties["can-read"] = BooleanValue.Get(CanRead(file));
                properties["can-write"] = BooleanValue.Get(info.Exists && !info.IsReadOnly);
                properties["can-execute"] = BooleanValue.Get(CanExecute(file));
                properties["is-hidden"] = BooleanValue.Get(info.Exists && (info.Attributes & FileAttributes.Hidden) != 0);
                if (info.Exists)
                {
                    var ms = (long)(info.LastWriteTimeUtc - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
                    properties["last-modified"] = DateTimeValue.FromEpochMilliseconds(ms);
                }
                properties["length"] = new Int64Value(info.Exists ? info.Length : 0);
            }
        }
        catch (Exception e) when (e is FormatException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            // as in the Java: leave out what can't be found
        }
        return new MetadataResource(resource.ResourceUri, resource, properties, context);
    }

    private static bool CanRead(string file)
    {
        try
        {
            using var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static bool CanExecute(string file)
    {
#if NET7_0_OR_GREATER
        if (!OperatingSystem.IsWindows())
        {
            try
            {
                var mode = File.GetUnixFileMode(file);
                return (mode & (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) != 0;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }
#endif
        return File.Exists(file);
    }

    /// <summary>The URIs of the files in a directory, as the query parameters filter them.</summary>
    /// <param name="directory">The directory's path.</param>
    /// <param name="parameters">The query parameters, or null.</param>
    protected static IEnumerable<string> DirectoryContents(string directory, URIQueryParameters? parameters)
    {
        var filter = parameters?.FilenameFilter;
        var recurse = parameters?.Recurse ?? false;
        var directories = new Stack<IEnumerator<string>>();
        directories.Push(ListFiles(directory, filter).GetEnumerator());
        while (directories.Count > 0)
        {
            var files = directories.Peek();
            if (!files.MoveNext())
            {
                directories.Pop();
                continue;
            }
            var nextFile = files.Current;
            if (Directory.Exists(nextFile))
            {
                if (recurse)
                {
                    directories.Push(ListFiles(nextFile, filter).GetEnumerator());
                }
            }
            else
            {
                yield return JavaFile.ToUri(nextFile);
            }
        }
    }

    // Java's File.listFiles(FilenameFilter): the entries in the file system's order.
    private static List<string> ListFiles(string directory, URIQueryParameters.RegexFilter? filter)
    {
        var files = new List<string>();
        foreach (var e in Directory.EnumerateFileSystemEntries(directory))
        {
            if (filter is null || filter.Accept(directory, Path.GetFileName(e)))
            {
                files.Add(e);
            }
        }
        return files;
    }
}
