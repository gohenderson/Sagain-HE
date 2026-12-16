// New in the port: a LINQ to XML document seen as an XDM tree, for SaxonCS's
// DocumentBuilder.Wrap(XDocument). Modelled on net/sf/saxon/dom/DocumentWrapper.java.
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Xml.Linq;
using Sagain.Om;
using Sagain.Type.GNode;

namespace Sagain.Linq;

/// <summary>
/// A LINQ to XML document (<see cref="XDocument"/>) seen as an XDM tree, whose nodes are
/// <see cref="XObjectWrapper"/>s. The document isn't copied, so changes to it show; it must not
/// be changed while a query or transformation reads it.
/// </summary>
internal class XDocumentWrapper : GenericTreeInfo
{
    private Dictionary<string, INodeInfo>? _idIndex;

    /// <summary>Wraps a document.</summary>
    /// <param name="doc">The document.</param>
    /// <param name="baseUri">The base URI of the document, or null for the document's own
    /// <see cref="XObject.BaseUri"/>, if it has one.</param>
    /// <param name="config">The configuration.</param>
    public XDocumentWrapper(XDocument doc, string? baseUri, Configuration config)
        : base(config)
    {
        DocNode = doc ?? throw new ArgumentNullException(nameof(doc));
        RootWrapper = Wrap(doc);
        RootNode = RootWrapper;
        SystemId = baseUri ?? (string.IsNullOrEmpty(doc.BaseUri) ? null : doc.BaseUri);
    }

    /// <summary>The wrapped document; reading it locks it.</summary>
    public XDocument DocNode { get; }

    // The wrapper of the document node, once made
    internal XObjectWrapper? RootWrapper { get; }

    /// <summary>Wraps a node of the document: an <see cref="XNode"/> or an
    /// <see cref="XAttribute"/>.</summary>
    /// <param name="node">The node.</param>
    /// <returns>Its wrapper.</returns>
    public XObjectWrapper Wrap(XObject node) => XObjectWrapper.MakeWrapper(node, this);

    /// <summary>The element with that <c>xml:id</c>: LINQ to XML keeps no DTD, so only
    /// <c>xml:id</c> attributes are IDs.</summary>
    public override INodeInfo? SelectId(string id, bool getParent)
    {
        lock (DocNode)
        {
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
}
