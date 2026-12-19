// Ported from net/sf/saxon/dom/DocumentWrapper.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Xml;
using Sagain.Om;
using Sagain.Type.GNode;

namespace Sagain.Dom;

/// <summary>
/// A System.Xml DOM document (<see cref="XmlDocument"/>) or document fragment seen as an XDM
/// tree, whose nodes are <see cref="DomNodeWrapper"/>s. (Java <c>DocumentWrapper</c>.)
/// </summary>
/// <remarks>
/// The Java checks that the configuration knows the DOM's object model and can be set to DOM
/// level 2; the port has one DOM, and its order of nodes is the Java's level 2 order.
/// </remarks>
internal class DocumentWrapper : GenericTreeInfo
{
    private Dictionary<string, INodeInfo>? _idIndex;

    /// <summary>Wraps a DOM document or document fragment.</summary>
    /// <param name="doc">The document or fragment.</param>
    /// <param name="baseUri">The base URI of the document, or null.</param>
    /// <param name="config">The configuration.</param>
    /// <exception cref="ArgumentException">The node isn't a document or document fragment.</exception>
    public DocumentWrapper(XmlNode doc, string? baseUri, Configuration config)
        : base(config)
    {
        if (doc is null)
        {
            throw new ArgumentNullException(nameof(doc));
        }
        if (doc.NodeType != XmlNodeType.Document && doc.NodeType != XmlNodeType.DocumentFragment)
        {
            throw new ArgumentException("Node must be a DOM Document or DocumentFragment", nameof(doc));
        }
        DocNode = doc;
        RootWrapper = Wrap(doc);
        RootNode = RootWrapper;
        SystemId = baseUri;
    }

    /// <summary>The wrapped document or fragment; reading the DOM locks it.</summary>
    public XmlNode DocNode { get; }

    // The wrapper of the document node, once made
    internal DomNodeWrapper? RootWrapper { get; }

    /// <summary>Wraps a node of the document.</summary>
    /// <param name="node">The node.</param>
    /// <returns>Its wrapper.</returns>
    public DomNodeWrapper Wrap(XmlNode node) => DomNodeWrapper.MakeWrapper(node, this);

    /// <summary>
    /// The element with an ID: one the DOM's <see cref="XmlDocument.GetElementById"/> finds
    /// (from the DTD), or else one with that <c>xml:id</c>.
    /// </summary>
    public override INodeInfo? SelectId(string id, bool getParent)
    {
        lock (DocNode)
        {
            if (DocNode is XmlDocument document)
            {
                var el = document.GetElementById(id);
                if (el is not null)
                {
                    return Wrap(el);
                }
            }
            // Search for xml:id attributes (which the DOM does not necessarily expose as ID values)
            if (_idIndex is null)
            {
                _idIndex = [];
                var iter = RootNode.IterateDescendantAxis(NodeKindType.Element);
                while (iter.Next() is INodeInfo e)
                {
                    var xmlId = e.GetAttributeValue(NamespaceUri.Xml, "id");
                    if (xmlId is not null)
                    {
                        _idIndex[xmlId] = e;
                    }
                }
            }
            return _idIndex.TryGetValue(id, out var found) ? found : null;
        }
    }

    /// <summary>The names of the unparsed entities the document type declares.</summary>
    /// <remarks>The Java gives each entity's local name, which the DOM doesn't have for an
    /// entity, so every name is null (SAXON-BUGS.md); the port gives the entity's name.</remarks>
    public override IEnumerable<string> GetUnparsedEntityNames()
    {
        lock (DocNode)
        {
            if (DocNode is not XmlDocument document)
            {
                return [];
            }
            var docType = document.DocumentType;
            if (docType is null)
            {
                return [];
            }
            var names = new List<string>();
            foreach (XmlEntity e in docType.Entities)
            {
                if (e.NotationName is not null)
                {
                    // it is an unparsed entity
                    names.Add(e.Name);
                }
            }
            return names;
        }
    }

    /// <summary>
    /// The system ID (made absolute against the document's base URI, if it can be) and public
    /// ID of an unparsed entity, or null if there is no such unparsed entity.
    /// </summary>
    public override IReadOnlyList<string>? GetUnparsedEntity(string name)
    {
        lock (DocNode)
        {
            if (DocNode is not XmlDocument document)
            {
                return null;
            }
            var docType = document.DocumentType;
            if (docType?.Entities.GetNamedItem(name) is not XmlEntity entity || entity.NotationName is null)
            {
                // In the first case, no entity found. In the second case, it's a parsed entity.
                return null;
            }
            var systemId = entity.SystemId ?? "";
            if (System.Uri.TryCreate(systemId, UriKind.RelativeOrAbsolute, out var systemIdUri) && !systemIdUri.IsAbsoluteUri)
            {
                var @base = RootNode.BaseUri;
                if (@base is not null)
                {
                    try
                    {
                        systemId = Functions.ResolveUri.MakeAbsolute(systemId, @base).ToString();
                    }
                    catch (FormatException)
                    {
                        // invalid URI: no action - return the "URI" as written
                    }
                }
                // else base URI unknown: return the relative URI as written
            }
            // A missing public ID is empty, as the tiny tree has it
            return [systemId, entity.PublicId ?? string.Empty];
        }
    }
}
