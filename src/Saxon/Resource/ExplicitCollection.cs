// Ported from net/sf/saxon/resource/ExplicitCollection.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Lib;
using Saxon.Om;

namespace Saxon.Resource;

/// <summary>
/// A collection of resources supplied by the application, for registering with
/// <see cref="Configuration.RegisterCollection"/>. (Java <c>ExplicitCollection</c>.)
/// </summary>
internal class ExplicitCollection : AbstractResourceCollection
{
    private readonly IList<IResource> _resources;

    /// <summary>Makes a collection of the given resources.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="collectionUri">The collection URI.</param>
    /// <param name="resources">The resources.</param>
    public ExplicitCollection(Configuration config, string collectionUri, IList<IResource> resources)
        : base(config)
    {
        CollectionUri = collectionUri ?? throw new ArgumentNullException(nameof(collectionUri));
        _resources = resources ?? throw new ArgumentNullException(nameof(resources));
    }

    /// <inheritdoc/>
    /// <returns>False: the documents are as supplied, so the caller strips them.</returns>
    public override bool StripWhitespace(ISpaceStrippingRule? rules) => false;

    /// <inheritdoc/>
    public override IEnumerable<string> GetResourceUris(IXPathContext context)
    {
        // The Java's MappingJavaIterator over the resources.
        foreach (var r in _resources)
        {
            yield return r.ResourceUri!;
        }
    }

    /// <inheritdoc/>
    public override IEnumerable<IResource?> GetResources(IXPathContext context) => _resources;
}
