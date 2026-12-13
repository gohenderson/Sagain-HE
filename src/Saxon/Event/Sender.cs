// Ported from net/sf/saxon/event/Sender.java (in part) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Xml;
using Saxon.Api;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Resource;
using Saxon.Trans;

namespace Saxon.Event;

/// <summary>Sends the contents of a source to a receiver, by parsing it.</summary>
/// <remarks>
/// Only a <see cref="StreamSource"/>, a <see cref="NodeSource"/> and a source that is an
/// <see cref="IActiveSource"/> (such as <see cref="Sapling.SaplingDocument.AsSource"/>) are ported, each possibly
/// in an <see cref="AugmentedSource"/> whose filters are applied. A source with neither stream
/// nor reader is read from its system ID, as the Java's XML parser does.
/// <see cref="Send(Source, IReceiver, ParseOptions)"/> applies parse options as the Java does
/// (filters, space stripping, closing the source); <see cref="Send(Source, IReceiver)"/>, new in
/// the port, applies none, and the caller puts what it needs in the pipeline. Validation isn't
/// ported (Java <c>makeValidator</c>): Saxon-HE has no schema validator, and the port's parser
/// can't validate against a DTD.
/// Parsing is as <see cref="Configuration.BuildDocumentTree(Stream, string)"/> parses
/// (SECURITY.md).
/// </remarks>
public static class Sender
{
    /// <summary>
    /// Parses a source and sends its events to a receiver, applying parse options: the
    /// configuration's defaults fill in what isn't set (<see cref="ParseOptions.ApplyDefaults"/>),
    /// the space-stripping rule's stripper sees the events first, then each filter in order, and
    /// the source's stream or reader is closed afterwards if the options ask for it.
    /// </summary>
    /// <param name="source">The source. An <see cref="AugmentedSource"/>'s filters are added
    /// after the options' own.</param>
    /// <param name="receiver">The receiver.</param>
    /// <param name="options">The options, or null for the configuration's.</param>
    /// <exception cref="XPathException">The source isn't supported, can't be read (SXXP0003), or
    /// isn't well-formed (SXXP0003).</exception>
    /// <remarks>The Java closes the source only when it is an <c>AugmentedSource</c> that asks
    /// for it; the port's <see cref="AugmentedSource"/> carries no options, so the options given
    /// here say whether to close it.</remarks>
    public static void Send(Source source, IReceiver receiver, ParseOptions? options)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        if (receiver is null)
        {
            throw new ArgumentNullException(nameof(receiver));
        }
        var suppliedSource = source;
        var pipe = receiver.PipelineConfiguration;
        options ??= pipe.Configuration.ParseOptions;
        var systemId = source.SystemId;
        if (source is AugmentedSource augmented)
        {
            foreach (var ff in augmented.Filters)
            {
                options = options.WithFilter(ff);
            }
            source = augmented.ContainedSource;
        }
        options = options.ApplyDefaults(pipe.Configuration);

        receiver.SystemId = systemId;
        var next = receiver;
        if (options.Filters is { } filters)
        {
            for (var i = filters.Count - 1; i >= 0; i--)
            {
                var filter = filters[i](next);
                filter.SystemId = source.SystemId;
                next = filter;
            }
        }
        var strippingRule = options.SpaceStrippingRule;
        if (strippingRule is not null && strippingRule is not NoElementsSpaceStrippingRule)
        {
            next = strippingRule.MakeStripper(next) ?? next;
        }
        try
        {
            if (source is IActiveSource active)
            {
                active.Deliver(next, options);
            }
            else
            {
                Send(source, next);
            }
        }
        finally
        {
            if (options.IsPleaseCloseAfterUse)
            {
                ParseOptions.Close(suppliedSource);
            }
        }
    }

    /// <summary>Parses a source and sends its events to a receiver.</summary>
    /// <param name="source">The source.</param>
    /// <param name="receiver">The receiver.</param>
    /// <exception cref="XPathException">The source isn't supported, can't be read (SXXP0003), or
    /// isn't well-formed (SXXP0003).</exception>
    public static void Send(Source source, IReceiver receiver)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        if (receiver is null)
        {
            throw new ArgumentNullException(nameof(receiver));
        }
        var systemId = source.SystemId;
        receiver.SystemId = systemId;
        if (source is AugmentedSource augmented)
        {
            source = augmented.ContainedSource;
            var filters = augmented.Filters;
            for (var i = filters.Count - 1; i >= 0; i--)
            {
                var filter = filters[i](receiver);
                filter.SystemId = source.SystemId;
                receiver = filter;
            }
        }
        if (source is NodeSource ns)
        {
            SendDocumentInfo(ns.Node, receiver, new Expr.Parser.Loc(systemId, -1, -1));
            return;
        }
        if (source is IActiveSource active)
        {
            active.Deliver(receiver, null);
            return;
        }
        if (source is not StreamSource ss)
        {
            throw new XPathException("A source of type " + source.GetType().Name + " is not supported in this environment");
        }
        var config = receiver.PipelineConfiguration.Configuration;
        var stream = ss.Stream;
        var textReader = ss.Reader;
        var opened = false;
        if (stream is null && textReader is null)
        {
            if (systemId is null)
            {
                throw new XPathException("A StreamSource has no input and no system ID");
            }
            try
            {
                stream = ResourceLoader.UrlStream(config, systemId);
                opened = true;
            }
            catch (Exception e) when (e is IOException or ArgumentException or NotSupportedException or UnauthorizedAccessException)
            {
                throw new XPathException("I/O error reported by XML parser processing " + systemId, e)
                    .WithErrorCode("SXXP0003");
            }
        }
        try
        {
            using var reader = textReader is not null
                ? XmlReaderSender.CreateReader(config, textReader, systemId)
                : XmlReaderSender.CreateReader(config, stream!, systemId);
            XmlReaderSender.Send(reader, receiver, systemId);
        }
        catch (IOException e)
        {
            throw new XPathException("I/O error reported by XML parser processing " + systemId, e)
                .WithErrorCode("SXXP0003");
        }
        finally
        {
            if (opened)
            {
                stream!.Dispose();
            }
        }
    }

    /// <summary>Sends a document or element node to a receiver as a document, keeping the
    /// elements' locations.</summary>
    /// <param name="top">The node.</param>
    /// <param name="receiver">The receiver, which is opened and closed.</param>
    /// <param name="location">The location of the copy.</param>
    /// <exception cref="ArgumentException">The node is neither a document nor an element.</exception>
    public static void SendDocumentInfo(INodeInfo top, IReceiver receiver, ILocation location)
    {
        if (top is null)
        {
            throw new ArgumentNullException(nameof(top));
        }
        if (receiver is null)
        {
            throw new ArgumentNullException(nameof(receiver));
        }
        if (location is null)
        {
            throw new ArgumentNullException(nameof(location));
        }
        var pipe = receiver.PipelineConfiguration;
        var targetNamePool = pipe.Configuration.NamePool;
        if (top.Configuration.NamePool != targetNamePool)
        {
            // This allows a document in one Configuration to be copied to another, changing
            // name codes as necessary
            receiver = new NamePoolConverter(receiver, top.Configuration.NamePool, targetNamePool);
        }
        var copier = new LocationCopier(top.NodeKind == Type.SaxonType.Document, location.SystemId);
        pipe.SetComponent(LocationCopier.ComponentName, copier);
        pipe.CopyInformee = copier.NotifyElementNode;
        receiver.Open();
        switch (top.NodeKind)
        {
            case Type.SaxonType.Document:
                top.Copy(receiver, CopyOptions.AllNamespaces | CopyOptions.TypeAnnotations, location);
                break;
            case Type.SaxonType.Element:
                receiver.StartDocument(ReceiverOption.None);
                top.Copy(receiver, CopyOptions.AllNamespaces | CopyOptions.TypeAnnotations, location);
                receiver.EndDocument();
                break;
            default:
                throw new ArgumentException("Expected document or element node", nameof(top));
        }
        receiver.Close();
    }
}
