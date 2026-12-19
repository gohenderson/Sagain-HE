// Ported from net/sf/saxon/functions/CollectionFn.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Resource;
using Sagain.Str;
using Sagain.Style;
using Sagain.Trans;
using Sagain.Tree.Wrapper;
using Sagain.Type;

namespace Sagain.Functions;

/// <summary>
/// <c>fn:collection()</c>: the items of a collection, found first among the collections
/// registered with the configuration, then by the controller's collection finder. An unknown
/// URI gives the empty collection. (Java <c>CollectionFn</c>.)
/// </summary>
internal class CollectionFn : SystemFunction, ICallable
{
    /// <summary>The URI of the empty collection.</summary>
    public const string EmptyCollectionUri = "http://saxon.sf.net/collection/empty";

    /// <summary>The empty collection.</summary>
    public static readonly IResourceCollection EmptyCollection = new EmptyResourceCollection(EmptyCollectionUri);

    /// <summary>The empty collection (Java <c>EmptyCollection</c>).</summary>
    private sealed class EmptyResourceCollection(string collectionUri) : IResourceCollection
    {
        public string? CollectionUri => collectionUri;

        public IEnumerable<string> GetResourceUris(IXPathContext context) => [];

        public IEnumerable<IResource?> GetResources(IXPathContext context) => [];

        public bool IsStable(IXPathContext context) => true;
    }

    /// <inheritdoc/>
    public override int GetSpecialProperties(Expression[] arguments) =>
        (base.GetSpecialProperties(arguments) & ~StaticProperty.NoNodesNewlyCreated) | StaticProperty.PeerNodeset;

    /// <summary>Makes a collection URI absolute.</summary>
    /// <param name="baseUri">The static base URI, or null.</param>
    /// <param name="href">The collection URI, or null for the default collection.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">FODC0004 for an invalid URI; FODC0002 for a relative
    /// URI with no base URI.</exception>
    public static string? GetAbsoluteCollectionUri(string? baseUri, string? href, IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (href is null)
        {
            return context.Configuration.DefaultCollection;
        }
        JavaUri uri;
        try
        {
            uri = new JavaUri(href);
        }
        catch (FormatException)
        {
            href = IriToUri.DoIriToUri(StringView.Tidy(href)).ToString();
            try
            {
                uri = new JavaUri(href);
            }
            catch (FormatException e2)
            {
                throw new XPathException(e2.Message, "FODC0004");
            }
        }
        try
        {
            if (uri.IsAbsolute)
            {
                return uri.ToString();
            }
            if (baseUri is not null)
            {
                return ResolveUri.MakeAbsolute(href, baseUri).ToString();
            }
            throw new XPathException("Relative collection URI cannot be resolved: no base URI available", "FODC0002");
        }
        catch (FormatException e)
        {
            throw new XPathException(e.Message, "FODC0004");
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
        var controller = context.Controller!;
        string? href;
        if (Arity == 0)
        {
            href = controller.DefaultCollection;
        }
        else
        {
            href = arguments[0].Head()?.StringValue ?? controller.DefaultCollection;
        }
        if (href is null)
        {
            throw new XPathException("No default collection has been defined", "FODC0002");
        }
        var absoluteUri = GetAbsoluteCollectionUri(RetainedStaticContext.StaticBaseUriString, href, context)!;
        var packageData = RetainedStaticContext.PackageData;
        ISpaceStrippingRule? whitespaceRule = NoElementsSpaceStrippingRule.Instance;
        var collectionKey = absoluteUri;
        if (packageData.IsXslt && packageData is StylesheetPackage sp)
        {
            whitespaceRule = sp.SpaceStrippingRule ?? NoElementsSpaceStrippingRule.Instance;
            if (whitespaceRule != NoElementsSpaceStrippingRule.Instance)
            {
                collectionKey = sp.PackageName + sp.PackageVersion + " " + absoluteUri;
            }
        }
        if (controller.GetUserData("saxon:collections", collectionKey) is IGroundedValue cachedCollection)
        {
            return cachedCollection;
        }
        var collection = context.Configuration.GetRegisteredCollection(absoluteUri);
        if (collection is null && controller.CollectionFinder is { } finder)
        {
            collection = finder(context, absoluteUri);
        }
        collection ??= new EmptyResourceCollection(EmptyCollectionUri);
        if (packageData is StylesheetPackage && whitespaceRule != NoElementsSpaceStrippingRule.Instance
            && collection is AbstractResourceCollection arc && arc.StripWhitespace(whitespaceRule))
        {
            whitespaceRule = null;
        }

        // The Java wraps each resource in an ObjectValue and maps it to its item; null
        // resources are skipped by the collections' own iterators, and null items by the mapping.
        // GetResources is called now, as in the Java: a catalog is read here, which tells
        // IsStable whether the collection is stable.
        var resources = collection.GetResources(context);
        ISequenceIterator result = new IteratorWrapper(Items(resources).GetEnumerator());
        if (whitespaceRule is not null)
        {
            var rule = whitespaceRule;
            result = ItemMappingIterator.Map(result, item =>
            {
                if (item is INodeInfo { NodeKind: SaxonType.Document } node)
                {
                    var treeInfo = node.TreeInfo;
                    if (treeInfo.SpaceStrippingRule != rule)
                    {
                        return new SpaceStrippedDocument(treeInfo, rule).RootNode;
                    }
                }
                return item;
            });
        }
        if (collection.IsStable(context) || context.Configuration.StableCollectionUri)
        {
            var docPool = controller.DocumentPool;
            var grounded = SequenceTool.ToGroundedValue(result);
            var iter = grounded.Iterate();
            for (var item = iter.Next(); item is not null; item = iter.Next())
            {
                if (item is INodeInfo { NodeKind: SaxonType.Document } node)
                {
                    var docUri = node.SystemId!;
                    var docKey = packageData is StylesheetPackage pack
                        ? new DocumentKey(docUri, pack.PackageName, pack.PackageVersion)
                        : new DocumentKey(docUri);
                    if (docPool.Find(docKey) is null)
                    {
                        docPool.Add(item as ITreeInfo ?? new GenericTreeInfo(controller.Configuration, node), docKey);
                    }
                }
            }
            controller.SetUserData("saxon:collections", collectionKey, grounded);
            return grounded;
        }
        return new LazySequence(result);
    }

    private static IEnumerable<IItem> Items(IEnumerable<IResource?> resources)
    {
        foreach (var resource in resources)
        {
            if (resource?.GetItem() is { } item)
            {
                yield return item;
            }
        }
    }
}
