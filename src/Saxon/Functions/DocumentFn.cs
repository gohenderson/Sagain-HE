// Ported from net/sf/saxon/functions/DocumentFn.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Expr;
using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Resource;
using Sagain.Trans;
using Sagain.Value;
using ResolveUriFn = Sagain.Functions.ResolveUri;
using ResourceRequest = Sagain.Lib.ResourceRequest;

namespace Sagain.Functions;

/// <summary>
/// Loading a document by its URI, for <c>doc()</c> and <c>doc-available()</c>: the URI is
/// made absolute, looked for in the document pool, resolved by the resource resolvers, and
/// parsed into a tiny tree that joins the pool.
/// </summary>
/// <remarks>
/// <para>
/// The class is also XSLT's <c>document()</c> function. Not ported: stripping type annotations; and <c>preLoadDoc</c> (for
/// pre-evaluation, which isn't ported for <c>doc()</c> either) and <c>sendDoc</c> (for
/// streaming). A stylesheet's whitespace stripping applies to the documents it loads, as in
/// the Java. Not ported: <c>sourceIsTree</c>, which recognizes JAXP sources that are already
/// trees (the port's are <see cref="NodeSource"/>). The Java's <c>DocumentMappingFunction</c>
/// class and its <c>mapItem</c> are the private method <c>Map</c> here (Java override not needed:
/// <c>DocumentMappingFunction</c>, <c>mapItem</c>, the method does their job). The Java's
/// <c>extractFragment</c> returns an array; <c>ExtractFragment</c> returns a tuple (Java override
/// not needed: <c>extractFragment</c>, renamed by its return type).
/// </para>
/// <para>
/// Parsing is as <see cref="Configuration.BuildDocumentTree(Stream, string)"/> parses: the
/// DTD is read for entities and attribute defaults, but nothing outside the document is
/// fetched (SECURITY.md). Java's <c>Feature.RECOGNIZE_URI_QUERY_PARAMETERS</c> (off by
/// default) isn't ported, nor are XPath 4.0's options (DTD and schema validation, XInclude,
/// whitespace stripping).
/// </para>
/// </remarks>
internal class DocumentFn : SystemFunction
{
    private ILocation? _location;

    /// <inheritdoc/>
    public override int GetCardinality(Expression[] args)
    {
        var expression = (args ?? throw new ArgumentNullException(nameof(args)))[0];
        return Cardinality.AllowsMany(expression.Cardinality)
            ? StaticProperty.AllowsZeroOrMore
            : StaticProperty.AllowsZeroOrOne;
    }

    /// <inheritdoc/>
    public override int GetSpecialProperties(Expression[] arguments) =>
        StaticProperty.OrderedNodeset | StaticProperty.PeerNodeset | StaticProperty.NoNodesNewlyCreated;

    /// <inheritdoc/>
    /// <remarks>Pre-evaluation with a literal URI (off by default in the Java) isn't ported.</remarks>
    public override Expression MakeFunctionCall(params Expression[] arguments)
    {
        _location = (arguments ?? throw new ArgumentNullException(nameof(arguments)))[0].Location;
        return base.MakeFunctionCall(arguments);
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var hrefSequence = arguments[0].Iterate();
        string? baseUri = null;
        if (Arity == 2)
        {
            // we can trust the type checking: it must be a node
            var @base = (INodeInfo?)arguments[1].Head();
            if (@base is not null)
            {
                baseUri = @base.BaseUri ?? throw new XPathException(
                    "The second argument to document() is a node with no base URI", "XTDE1162");
            }
        }
        var stylesheetUri = StaticBaseUriString;
        var locator = _location;
        // document() strips whitespace by the rules of the package it is called from
        var packageData = RetainedStaticContext?.PackageData;
        var rule = packageData is Style.StylesheetPackage pack
            ? pack.SpaceStrippingRule ?? NoElementsSpaceStrippingRule.Instance
            : null;
        IItem? Map(IItem item)
        {
            var b = baseUri ?? (item is INodeInfo node ? node.BaseUri : stylesheetUri);
            try
            {
                return MakeDoc(item.StringValue, b, true, context, false, rule, packageData);
            }
            catch (XPathException err) when (StackGuard.PassOn(err.MaybeWithLocation(locator)))
            {
                throw;
            }
        }
        var iter = new ItemMappingIterator(hrefSequence, Map);
        return SequenceTool.ToLazySequence(new DocumentOrderIterator(iter, GlobalOrderComparer.Instance));
    }

    /// <summary>
    /// Loads the document at a URI, or the element that the URI's fragment identifier names
    /// in it.
    /// </summary>
    /// <param name="href">The URI, perhaps relative, with any fragment identifier.</param>
    /// <param name="baseUri">The base URI, or null.</param>
    /// <param name="stable">Whether a second request for the same URI must give the same
    /// document (doc() is stable unless XPath 4.0's options say otherwise).</param>
    /// <param name="c">The dynamic context.</param>
    /// <param name="silent">Whether parsing errors go unreported (for <c>doc-available()</c>);
    /// the port's parser reports none anyway.</param>
    /// <returns>The document node, or the element the fragment identifier names; null if
    /// there's no element with that ID.</returns>
    /// <exception cref="XPathException">The document can't be read (FODC0002), the URI isn't
    /// valid (FODC0005), or the fragment identifier isn't an NCName (XTDE1160).</exception>
    public static INodeInfo? MakeDoc(string href, string? baseUri, bool stable, IXPathContext c, bool silent) =>
        MakeDoc(href, baseUri, stable, c, silent, null);

    /// <summary>
    /// Loads the document at a URI, or the element that the URI's fragment identifier names
    /// in it, stripping whitespace text nodes by a given rule (Java
    /// <c>makeDoc(href, baseURI, packageData, options, c, locator, silent)</c>, with the
    /// options' space stripping rule).
    /// </summary>
    /// <param name="href">The URI, perhaps relative, with any fragment identifier.</param>
    /// <param name="baseUri">The base URI, or null.</param>
    /// <param name="stable">Whether a second request for the same URI must give the same
    /// document.</param>
    /// <param name="c">The dynamic context.</param>
    /// <param name="silent">Whether parsing errors go unreported.</param>
    /// <param name="spaceStrippingRule">The rule for stripping whitespace text nodes, or null
    /// for the stylesheet's (as for <c>doc()</c>). A document stripped by a rule other than
    /// the stylesheet's is kept apart from the one <c>doc()</c> loads, its key marked
    /// <c>?StripAll</c> or <c>?StripNone</c> as in the Java.</param>
    /// <returns>The document node, or the element the fragment identifier names; null if
    /// there's no element with that ID.</returns>
    /// <exception cref="XPathException">The document can't be read (FODC0002), the URI isn't
    /// valid (FODC0005), or the fragment identifier isn't an NCName (XTDE1160).</exception>
    public static INodeInfo? MakeDoc(string href, string? baseUri, bool stable, IXPathContext c, bool silent,
                                     ISpaceStrippingRule? spaceStrippingRule) =>
        MakeDoc(href, baseUri, stable, c, silent, spaceStrippingRule, null);

    /// <summary>
    /// Loads a document as <see cref="MakeDoc(string, string?, bool, IXPathContext, bool, ISpaceStrippingRule?)"/>
    /// does, for a call in a package: a document stripped by the package's own selection of
    /// elements, when that isn't the stylesheet's, is kept apart under the package's name and
    /// version, as in the Java.
    /// </summary>
    /// <param name="href">The URI, perhaps relative, with any fragment identifier.</param>
    /// <param name="baseUri">The base URI, or null.</param>
    /// <param name="stable">Whether a second request for the same URI must give the same document.</param>
    /// <param name="c">The dynamic context.</param>
    /// <param name="silent">Whether parsing errors go unreported.</param>
    /// <param name="spaceStrippingRule">The rule for stripping whitespace text nodes, or null for the stylesheet's.</param>
    /// <param name="packageData">The package the call is in, or null.</param>
    /// <returns>The document node, or the element the fragment identifier names; null if
    /// there's no element with that ID.</returns>
    /// <exception cref="XPathException">The document can't be read (FODC0002), the URI isn't
    /// valid (FODC0005), or the fragment identifier isn't an NCName (XTDE1160).</exception>
    public static INodeInfo? MakeDoc(string href, string? baseUri, bool stable, IXPathContext c, bool silent,
                                     ISpaceStrippingRule? spaceStrippingRule, PackageData? packageData)
    {
        if (href is null)
        {
            throw new ArgumentNullException(nameof(href));
        }
        if (c is null)
        {
            throw new ArgumentNullException(nameof(c));
        }
        _ = silent;
        var config = c.Configuration;

        // If the href contains a fragment identifier, strip it out now
        var (hrefOnly, fragmentId) = ExtractFragment(href);
        href = hrefOnly;

        var controller = c.Controller ?? throw new XPathException("doc() function is not available in this environment");

        // Resolve relative URI
        var defaultRule = controller.IsStylesheetContainingStripSpace ? controller.SpaceStrippingRule : null;
        var rule = spaceStrippingRule ?? defaultRule;
        var documentKey = ComputeDocumentKey(href, baseUri);
        if (spaceStrippingRule is not null && !IsSameStripping(spaceStrippingRule, defaultRule))
        {
            if (spaceStrippingRule is AllElementsSpaceStrippingRule)
            {
                documentKey = new DocumentKey(documentKey + "?StripAll");
            }
            else if (spaceStrippingRule is NoElementsSpaceStrippingRule)
            {
                documentKey = new DocumentKey(documentKey + "?StripNone");
            }
            else if (spaceStrippingRule is SelectedElementsSpaceStrippingRule &&
                     packageData is Style.StylesheetPackage { PackageName: { } packageName } pack)
            {
                documentKey = new DocumentKey(documentKey.ToString(), packageName, pack.PackageVersion);
            }
        }

        // see if the document is already loaded
        var pool = controller.DocumentPool;

        if (stable)
        {
            var global = config.GlobalDocumentPool.Find(documentKey);
            if (global is not null)
            {
                return global.RootNode;
            }
            lock (controller)
            {
                var doc = pool.Find(documentKey);
                if (doc is not null)
                {
                    return GetFragment(doc, fragmentId);
                }
                // check that the document was not written by this transformation
                if (controller is XsltController xc && !xc.CheckUniqueOutputDestination(documentKey))
                {
                    pool.MarkUnavailable(documentKey);
                    var err = new XPathException(
                        "Cannot read a document that was written during the same transformation: " + documentKey, "XTRE1500");
                    err.MaybeSetContext(c);
                    throw err;
                }
                if (pool.IsMarkedUnavailable(documentKey))
                {
                    var err = new XPathException("Document has been marked not available: " + documentKey, "FODC0002");
                    err.MaybeSetContext(c);
                    throw err;
                }
            }
        }

        try
        {
            // Get a Source from the resource resolvers
            var source = ResolveUri(href, baseUri, documentKey.ToString(), c);
            if (source is EmptySource)
            {
                return null;
            }
            // Java: sourceIsTree(source), for a tree the resolver supplies (NodeSource; the
            // port has no DOMSource), stripped as the stylesheet asks
            var newDoc = source is NodeSource ns
                ? (controller.PrepareInputTree(ns.Node) ?? ns.Node).TreeInfo
                : Parse(source, config, rule is NoElementsSpaceStrippingRule ? null : rule, controller.Model);

            // Another thread may have built the same document and put it in the pool: if so,
            // use that one.
            if (stable)
            {
                lock (controller)
                {
                    var doc = pool.Find(documentKey);
                    if (doc is not null)
                    {
                        return GetFragment(doc, fragmentId);
                    }
                    controller.RegisterDocument(newDoc, documentKey);
                }
            }
            return GetFragment(newDoc, fragmentId);
        }
        catch (XPathException err)
        {
            pool.MarkUnavailable(documentKey);
            var code = err.InnerException is FormatException ? "FODC0005" : "FODC0002";
            err.MaybeSetErrorCode(code);
            throw;
        }
    }

    // Java: Sender.send(source, builder, options), for a StreamSource, and the conversion of
    // the parser's errors to FODC0002. A source with neither stream nor reader is read from
    // its system ID, as the Java's XML parser does.
    // parserErrorCode is the code for the parser's errors: doc()'s FODC0002, or saxon:doc()'s
    // SXXP0003, which the Java's saxon:doc leaves as the parser reports it.
    // model is the tree model to build: the controller's (Java Controller.makeBuilder).
    internal static ITreeInfo Parse(Source source, Configuration config, ISpaceStrippingRule? spaceStrippingRule,
                                    Om.TreeModel model, string parserErrorCode = "FODC0002")
    {
        var systemId = source.SystemId;
        var ss = source as StreamSource ?? throw new XPathException(
            "A resource resolver returned a " + source.GetType().Name + ", which doc() can't read; only a StreamSource is ported");
        var stream = ss.Stream;
        var reader = ss.Reader;
        try
        {
            if (stream is null && reader is null)
            {
                if (systemId is null)
                {
                    throw new XPathException("Resource resolver returned a StreamSource with no input and no system ID");
                }
                try
                {
                    stream = ResourceLoader.UrlStream(config, systemId);
                }
                catch (Exception e) when (e is IOException or ArgumentException or NotSupportedException or UnauthorizedAccessException)
                {
                    throw new XPathException("I/O error reported by XML parser processing " + systemId, e).WithErrorCode("SXXP0003");
                }
            }
            return config.BuildDocumentTree(reader, reader is null ? stream : null, systemId, spaceStrippingRule, model);
        }
        catch (IOException e)
        {
            throw new XPathException("I/O error reported by XML parser processing " + systemId, e).WithErrorCode(parserErrorCode);
        }
        catch (XPathException err)
        {
            if (err.ErrorCodeQName is null || err.HasErrorCode("SXXP0003"))
            {
                err.SetErrorCode(parserErrorCode);
            }
            throw;
        }
        finally
        {
            // The Java closes what it was given only if asked to (pleaseCloseAfterUse); every
            // stream a resolver returns here is read once, so it is always closed.
            reader?.Dispose();
            stream?.Dispose();
        }
    }

    // Whether two rules strip the same text nodes (null strips none).
    private static bool IsSameStripping(ISpaceStrippingRule rule, ISpaceStrippingRule? defaultRule) =>
        ReferenceEquals(rule, defaultRule) || (rule is NoElementsSpaceStrippingRule && defaultRule is null);

    // Splits off a fragment identifier, which must be an NCName; a "#" at the end is ignored.
    private static (string Href, string? FragmentId) ExtractFragment(string href)
    {
        var hash = href.IndexOf('#');
        string? fragmentId = null;
        if (hash >= 0)
        {
            if (hash == href.Length - 1)
            {
                href = href.Substring(0, hash);
            }
            else
            {
                fragmentId = href.Substring(hash + 1);
                href = href.Substring(0, hash);
                if (!NameChecker.IsValidNCName(fragmentId))
                {
                    throw new XPathException(
                        "The fragment identifier " + Err.Wrap(fragmentId) + " is not a valid NCName", "XTDE1160");
                }
            }
        }
        return (href, fragmentId);
    }

    /// <summary>Asks the resource resolvers for a source for the document at a URI.</summary>
    /// <param name="href">The URI, perhaps relative, without a fragment identifier.</param>
    /// <param name="baseUri">The base URI, or null.</param>
    /// <param name="documentKey">The absolute URI, if known.</param>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The source.</returns>
    /// <exception cref="XPathException">The URI can't be resolved (FODC0005 by default).</exception>
    public static Source ResolveUri(string href, string? baseUri, string? documentKey, IXPathContext context)
    {
        if (href is null)
        {
            throw new ArgumentNullException(nameof(href));
        }
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var config = context.Configuration;
        if (href.IndexOf(' ') >= 0)
        {
            href = ResolveUriFn.EscapeSpaces(href);
        }

        if (baseUri is null)
        {
            JavaUri uri;
            try
            {
                uri = new JavaUri(href);
            }
            catch (FormatException)
            {
                throw new XPathException("Invalid URI passed to document() function: " + href, "FODC0005");
            }
            if (!uri.IsAbsolute)
            {
                throw new XPathException("Relative URI passed to document() function (" + href +
                    "); but no base URI is available", "XTDE1162");
            }
        }

        var request = new ResourceRequest { RelativeUri = href, Uri = href };
        if (baseUri is not null)
        {
            request.BaseUri = baseUri;
            if (baseUri.Length != 0)
            {
                // A same-document reference ("") is the base URI itself. The Java resolves with
                // the XML resolver library's URIUtils, which also knows jar:file: URIs.
                try
                {
                    request.Uri = href.Length == 0 ? baseUri : new JavaUri(baseUri).Resolve(href).ToString();
                }
                catch (Exception e) when (e is FormatException or ArgumentException)
                {
                    // never mind: leave it relative
                }
            }
        }

        // Whatever else, the request's URI must be absolute: the document key, which is,
        // serves as the base of last resort.
        if (documentKey is not null)
        {
            try
            {
                request.Uri = new JavaUri(documentKey).Resolve(request.Uri!).ToString();
            }
            catch (ArgumentException)
            {
                // an utterly invalid URI, such as ":/": it will fail later anyway
                request.Uri = documentKey;
            }
            catch (FormatException)
            {
                // a malformed key: it will fail later
            }
        }

        request.Nature = ResourceRequest.XmlNature;
        request.Purpose = ResourceRequest.AnyPurpose;
        try
        {
            return request.Resolve(context.ResourceResolver, config.ResourceResolver, new DirectResourceResolver(config))
                ?? throw new XPathException("Resource resolver failed to resolve `"
                    + href + (string.IsNullOrEmpty(baseUri) ? "" : "` with base URI `" + baseUri) + "`");
        }
        catch (XPathException err) when (StackGuard.PassOn(err.MaybeWithErrorCode("FODC0005").MaybeWithContext(context)))
        {
            throw;
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or XPathException))
        {
            throw new XPathException("Exception thrown by resource resolver resolving `"
                + href + (string.IsNullOrEmpty(baseUri) ? "" : "` with base URI `" + baseUri) + "`", ex);
        }
    }

    /// <summary>
    /// Sends a document, by its URI, to a receiver as events, without building a tree when it
    /// isn't already loaded. (Java <c>sendDoc</c>, used for streaming and by
    /// <c>stream-available</c>.)
    /// </summary>
    /// <param name="href">The URI, perhaps relative.</param>
    /// <param name="baseUri">The base URI, or null.</param>
    /// <param name="packageData">The package of the call (which makes no difference to the
    /// document's key).</param>
    /// <param name="context">The dynamic context.</param>
    /// <param name="locator">The location of the call, for errors.</param>
    /// <param name="output">The receiver of the events.</param>
    /// <param name="parseOptions">The options for parsing, or null for the receiver's pipeline's.</param>
    /// <exception cref="XPathException">The document can't be read (FODC0005 or FODC0002).</exception>
    /// <remarks>
    /// With a fragment identifier, only the element with that ID is sent (<see cref="IDFilter"/>).
    /// There is no streaming, so the Java's <c>request.streamable</c> makes no difference.
    /// </remarks>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Style", "IDE0060:Remove unused parameter", Justification = "As in the Java.")]
    public static void SendDoc(string href, string? baseUri, PackageData? packageData, IXPathContext context, ILocation? locator,
                               IReceiver output, ParseOptions? parseOptions)
    {
        if (href is null)
        {
            throw new ArgumentNullException(nameof(href));
        }
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (output is null)
        {
            throw new ArgumentNullException(nameof(output));
        }
        var controller = context.Controller ?? throw new XPathException("doc() function is not available in this environment");
        var pipe = output.PipelineConfiguration;
        if (pipe is null)
        {
            pipe = controller.MakePipelineConfiguration();
            pipe.XPathContext = context;
            output.PipelineConfiguration = pipe;
        }

        // As in the Java, the href loses its "#" only when there is a fragment identifier: a
        // "#" at the end stays.
        var (hrefOnly, fragmentId) = ExtractFragment(href);
        if (fragmentId is not null)
        {
            href = hrefOnly;
            output = new IDFilter(output, fragmentId);
        }

        var documentKey = ComputeDocumentKey(href, baseUri);
        var doc = controller.DocumentPool.Find(documentKey);
        Source source;
        if (doc is not null)
        {
            source = new NodeSource(doc.RootNode);
        }
        else
        {
            try
            {
                source = ResolveUri(href, baseUri, documentKey.ToString(), context);
            }
            catch (XPathException err) when (StackGuard.PassOn(err.MaybeWithLocation(locator).MaybeWithErrorCode("FODC0005")))
            {
                throw;
            }
            if (source is NodeSource ns)
            {
                var startNode = controller.PrepareInputTree(ns.Node) ?? ns.Node;
                source = new NodeSource(startNode.Root);
            }
        }
        if (controller.Configuration.IsTiming)
        {
            controller.Configuration.Logger.LogInfo("Streaming input document " + source.SystemId);
        }
        output.PipelineConfiguration = pipe;
        try
        {
            Sender.Send(source, output, parseOptions);
        }
        catch (XPathException e)
        {
            e.MaybeWithLocation(locator).MaybeWithErrorCode("FODC0002").ReplacingErrorCode("SXXP0003", "FODC0002");
            throw;
        }
    }

    /// <summary>The key for a stylesheet module: its absolute URI.</summary>
    /// <param name="href">The URI, perhaps relative.</param>
    /// <param name="baseUri">The base URI, or null.</param>
    /// <param name="packageData">The package being compiled (which, for stylesheet parsing
    /// options, makes no difference to the key).</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Style", "IDE0060:Remove unused parameter", Justification = "As in the Java.")]
    public static DocumentKey ComputeStylesheetDocumentKey(string href, string? baseUri, PackageData? packageData) =>
        ComputeDocumentKey(href, baseUri);

    /// <summary>
    /// The key for a document: its absolute URI, which shows whether it is already loaded.
    /// </summary>
    /// <param name="href">The URI, perhaps relative.</param>
    /// <param name="baseUri">The base URI, or null.</param>
    /// <returns>The key.</returns>
    /// <remarks>
    /// The Java adds <c>?XI</c>, <c>?StripAll</c> or <c>?StripNone</c> for parsing options
    /// that change the document (XInclude, and stylesheets' space stripping); those come with
    /// the options. With doc()'s default options, the key is the absolute URI.
    /// </remarks>
    /// <exception cref="NotSupportedException">The base is a <c>jar:</c> or <c>file:////</c>
    /// URI, which isn't ported yet.</exception>
    public static DocumentKey ComputeDocumentKey(string href, string? baseUri)
    {
        if (href is null)
        {
            throw new ArgumentNullException(nameof(href));
        }
        string absUri;
        href = ResolveUriFn.EscapeSpaces(href);
        if (baseUri is null)
        {
            try
            {
                // the href might be an absolute URI
                absUri = new JavaUri(href).ToString();
            }
            catch (FormatException)
            {
                // it isn't; but the URI resolver might know how to cope
                absUri = '/' + href;
            }
        }
        else if (href.Length == 0)
        {
            // common case in XSLT, which java.net.URI#resolve() does not handle correctly
            absUri = baseUri;
        }
        else
        {
            try
            {
                absUri = ResolveUriFn.MakeAbsolute(href, baseUri).ToString();
            }
            catch (Exception e) when (e is FormatException or ArgumentException)
            {
                absUri = baseUri + "/../" + href;
            }
        }
        return new DocumentKey(absUri);
    }

    // The document node, or the element whose ID is the fragment identifier (null if none
    // has it). Only one kind of fragment identifier, an ID, is supported, whatever the media
    // type.
    private static INodeInfo? GetFragment(ITreeInfo doc, string? fragmentId)
    {
        if (fragmentId is null)
        {
            return doc.RootNode;
        }
        // The Java warns (XTDE1160) and gives the document node for a fragment identifier that
        // isn't an NCName; ExtractFragment has already rejected one, so that can't happen.
        if (!NameChecker.IsValidNCName(fragmentId))
        {
            return doc.RootNode;
        }
        return doc.SelectId(fragmentId, false);
    }
}
