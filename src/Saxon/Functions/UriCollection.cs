// Ported from net/sf/saxon/functions/UriCollection.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Saxon.Expr;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Value;

namespace Saxon.Functions;

/// <summary>
/// <c>fn:uri-collection()</c>: the URIs of the resources in a collection. Unlike
/// <c>collection()</c>, an unknown collection URI is an error (FODC0002). (Java
/// <c>UriCollection</c>.)
/// </summary>
internal class UriCollection : SystemFunction
{
    private static IteratorWrapper GetUris(string? absoluteUri, IXPathContext context)
    {
        var collection = absoluteUri is null ? null : context.Configuration.GetRegisteredCollection(absoluteUri);
        if (collection is null && absoluteUri is not null && context.Controller?.CollectionFinder is { } finder)
        {
            collection = finder(context, absoluteUri);
        }
        if (collection is null)
        {
            throw new XPathException("No collection has been defined for href: " + (absoluteUri ?? ""))
                .WithErrorCode("FODC0002").WithXPathContext(context);
        }
        var sources = collection.GetResourceUris(context);
        return new IteratorWrapper(AnyUris(sources).GetEnumerator());
    }

    // The Java's MappingJavaIterator from each URI to an xs:anyURI.
    private static IEnumerable<IItem> AnyUris(IEnumerable<string> uris)
    {
        foreach (var s in uris)
        {
            yield return new AnyUriValue(s);
        }
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var href = arguments.Length == 0 ? null : arguments[0].Head()?.StringValue;
        if (href is null)
        {
            href = context.Configuration.DefaultCollection;
            if (href is null)
            {
                throw new XPathException("No default collection has been defined", "FODC0002");
            }
        }
        var abs = CollectionFn.GetAbsoluteCollectionUri(RetainedStaticContext.StaticBaseUriString, href, context);
        return new LazySequence(GetUris(abs, context));
    }
}
