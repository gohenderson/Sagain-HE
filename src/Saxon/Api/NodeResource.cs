// New in the port: a resource that is a node, as SaxonCS's published API has it.
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api;

/// <summary>A resource that is a node, usually a document.</summary>
public class NodeResource : IResource
{
    /// <summary>A resource for a node.</summary>
    /// <param name="node">The node.</param>
    public NodeResource(XdmNode node)
    {
        Node = node ?? throw new ArgumentNullException(nameof(node));
    }

    /// <summary>The node.</summary>
    public XdmNode Node { get; }

    /// <summary>The node's document URI, or else its base URI, or null.</summary>
    public Uri? ResourceUri => Node.DocumentUri ?? Node.BaseUri;

    /// <summary><c>application/xml</c>.</summary>
    public string ContentType => "application/xml";

    /// <summary>The node.</summary>
    public XdmItem GetXdmItem() => Node;
}
