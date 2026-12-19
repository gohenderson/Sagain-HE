// Ported from net/sf/saxon/tree/wrapper/SpaceStrippedDocument.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Om;
using Sagain.Tree.Tiny;
using Sagain.Type.GNode;

namespace Sagain.Tree.Wrapper;

/// <summary>
/// A view of a tree with whitespace text nodes stripped as a space-stripping rule says, used
/// when a tree built without stripping is given to a stylesheet that has
/// <c>xsl:strip-space</c>. (Java <c>SpaceStrippedDocument</c>.)
/// </summary>
/// <remarks>Saxon-HE has no schema-typed trees, so the Java's test for complex types with
/// assertions always finds none.</remarks>
internal class SpaceStrippedDocument : GenericTreeInfo
{
    private readonly ITreeInfo _underlyingTree;

    /// <summary>Wraps a tree.</summary>
    /// <param name="doc">The tree.</param>
    /// <param name="strippingRule">Which whitespace text nodes to strip.</param>
    public SpaceStrippedDocument(ITreeInfo doc, ISpaceStrippingRule strippingRule)
        : base((doc ?? throw new ArgumentNullException(nameof(doc))).Configuration)
    {
        StrippingRule = strippingRule ?? throw new ArgumentNullException(nameof(strippingRule));
        _underlyingTree = doc;
        ContainsPreserveSpace = FindPreserveSpace(doc);
        Durability = doc.Durability;
        RootNode = Wrap(doc.RootNode);
    }

    /// <summary>Wraps a node of the underlying tree.</summary>
    /// <param name="node">The node.</param>
    public SpaceStrippedNode Wrap(INodeInfo node) => SpaceStrippedNode.MakeWrapper(node, this, null);

    /// <inheritdoc/>
    public override bool IsTyped => _underlyingTree.IsTyped;

    /// <summary>Which whitespace text nodes are stripped.</summary>
    public ISpaceStrippingRule StrippingRule { get; }

    /// <summary>The tree that is wrapped.</summary>
    public ITreeInfo UnderlyingTree => _underlyingTree;

    /// <inheritdoc/>
    public override INodeInfo? SelectId(string id, bool getParent)
    {
        var n = _underlyingTree.SelectId(id, false);
        return n is null ? null : Wrap(n);
    }

    /// <inheritdoc/>
    public override IEnumerable<string> GetUnparsedEntityNames() => _underlyingTree.GetUnparsedEntityNames();

    /// <inheritdoc/>
    public override IReadOnlyList<string>? GetUnparsedEntity(string name) => _underlyingTree.GetUnparsedEntity(name);

    private static bool FindPreserveSpace(ITreeInfo doc)
    {
        if (doc is TinyTree tiny)
        {
            return tiny.HasXmlSpacePreserveAttribute();
        }
        using var iter = doc.RootNode.IterateDescendantAxis(NodeKindType.Element);
        while (iter.Next() is INodeInfo node)
        {
            if (node.GetAttributeValue(NamespaceUri.Xml, "space") == "preserve")
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Whether any element has <c>xml:space="preserve"</c>.</summary>
    public bool ContainsPreserveSpace { get; }

    /// <summary>Whether any element has a type with assertions: never, in Saxon-HE.</summary>
    public static bool ContainsAssertions => false;
}
