// Ported from net/sf/saxon/resource/MetadataResource.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Str;
using Sagain.Value;

namespace Sagain.Resource;

/// <summary>
/// A resource seen through its properties: its item is a map of them (such as
/// <c>content-type</c> and <c>last-modified</c>), with <c>name</c>, its URI, and <c>fetch</c>, a
/// function that reads the resource. (Java <c>MetadataResource</c>, for <c>metadata=yes</c>.)
/// </summary>
internal class MetadataResource : IResource
{
    private readonly IDictionary<string, IGroundedValue> _properties;
    private readonly string? _resourceUri;
    private readonly IResource _content;

    /// <summary>Makes the resource.</summary>
    /// <param name="resourceUri">The URI.</param>
    /// <param name="content">The resource itself, read by <c>fetch</c>.</param>
    /// <param name="properties">Its properties.</param>
    /// <param name="context">The dynamic context (unused, as in the Java).</param>
    public MetadataResource(string? resourceUri, IResource content, IDictionary<string, IGroundedValue> properties, IXPathContext? context)
    {
        _resourceUri = resourceUri;
        _content = content ?? throw new ArgumentNullException(nameof(content));
        _properties = properties ?? throw new ArgumentNullException(nameof(properties));
        _ = context;
    }

    /// <inheritdoc/>
    public string? ContentType => _content.ContentType;

    /// <inheritdoc/>
    public string? ResourceUri => _resourceUri;

    /// <inheritdoc/>
    public IItem? GetItem()
    {
        // As in the Java, 10 is passed as the builder's XPath version (it means a size).
        var builder = new StringMapBuilder(10);
        foreach (var entry in _properties)
        {
            builder.Put(StringView.Of(entry.Key), entry.Value);
        }
        builder.Put(new Twine8("name"), StringValue.MakeStringValue(_resourceUri));
        var fetcherFunction = new SimpleLazyFunction(() => (ISequence?)_content.GetItem() ?? EmptySequence.Instance, SequenceType.SingleItem);
        builder.Put(new Twine8("fetch"), fetcherFunction);
        return builder.GetCompletedMap();
    }
}
