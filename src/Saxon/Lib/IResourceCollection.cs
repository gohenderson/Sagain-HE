// Ported from net/sf/saxon/lib/ResourceCollection.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Trans;

namespace Sagain.Lib;

/// <summary>
/// A collection, as <c>fn:collection</c> and <c>fn:uri-collection</c> see it: the URIs of its
/// resources, and the resources. (Java <c>ResourceCollection</c>.)
/// </summary>
internal interface IResourceCollection
{
    /// <summary>The URI of the collection.</summary>
    string? CollectionUri { get; }

    /// <summary>The URIs of the resources, for <c>fn:uri-collection</c>.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The URIs, read lazily. (The Java's is an <c>Iterator</c>.)</returns>
    /// <exception cref="XPathException">The collection can't be read.</exception>
    IEnumerable<string> GetResourceUris(IXPathContext context);

    /// <summary>The resources, for <c>fn:collection</c>.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The resources, read lazily; a null entry is a resource left out. (The Java's is
    /// an <c>Iterator</c>, closed when it implements <c>Closeable</c>: an enumerator is
    /// disposed when the enumeration ends.)</returns>
    /// <exception cref="XPathException">The collection can't be read.</exception>
    IEnumerable<IResource?> GetResources(IXPathContext context);

    /// <summary>Whether the collection is stable: two calls in one execution give the same result.</summary>
    /// <param name="context">The dynamic context.</param>
    bool IsStable(IXPathContext context);
}
