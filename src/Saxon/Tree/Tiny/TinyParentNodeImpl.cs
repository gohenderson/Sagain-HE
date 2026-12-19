// Ported from net/sf/saxon/tree/tiny/TinyParentNodeImpl.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Str;
using Sagain.Type;

namespace Sagain.Tree.Tiny;

/// <summary>
/// A node of a tiny tree that can have children: a document or element.
/// (Java <c>TinyParentNodeImpl</c>.)
/// </summary>
internal abstract class TinyParentNodeImpl : TinyNodeImpl
{
    /// <summary>A document or element node of a tree.</summary>
    /// <param name="tree">The tree.</param>
    /// <param name="nodeNr">The node number.</param>
    protected TinyParentNodeImpl(TinyTree tree, int nodeNr)
        : base(tree, nodeNr)
    {
    }

    /// <summary>Whether the node has children.</summary>
    public override bool HasChildNodes =>
        nodeNr + 1 < tree.numberOfNodes && tree.depth[nodeNr + 1] > tree.depth[nodeNr];

    /// <summary>The string value: the text of all the descendant text nodes.</summary>
    public override UnicodeString UnicodeStringValue => GetStringValue(tree, nodeNr);

    /// <summary>The string value of a document or element, without making the node object.</summary>
    /// <param name="tree">The tree.</param>
    /// <param name="nodeNr">The node number.</param>
    public static UnicodeString GetStringValue(TinyTree tree, int nodeNr)
    {
        if (tree is null)
        {
            throw new ArgumentNullException(nameof(tree));
        }
        int level = tree.depth[nodeNr];

        // note, we can't rely on the value being contiguously stored because of whitespace
        // nodes: the data for these is still in the text buffer, but it isn't necessarily
        // at the right place.

        var next = nodeNr + 1;

        // we optimize two special cases: firstly, where the node has no children, and
        // secondly, where it has a single text node as a child.

        if (tree.nodeKind[nodeNr] == SaxonType.TextualElement)
        {
            return TinyTextImpl.GetStringValue(tree, nodeNr);
        }
        else if (next < tree.numberOfNodes)
        {
            // bug 4445
            if (tree.depth[next] <= level)
            {
                return EmptyUnicodeString.Instance;
            }
            else if (tree.nodeKind[next] == SaxonType.Text
                     && (next + 1 >= tree.numberOfNodes || tree.depth[next + 1] <= level))
            {
                return TinyTextImpl.GetStringValue(tree, next);
            }
        }

        // now handle the general case

        UnicodeBuilder? sb = null;
        while (next < tree.numberOfNodes && tree.depth[next] > level)
        {
            int kind = tree.nodeKind[next];
            if (kind is SaxonType.Text or SaxonType.TextualElement)
            {
                sb ??= new UnicodeBuilder();
                sb.Accept(TinyTextImpl.GetStringValue(tree, next));
            }
            else if (kind == SaxonType.WhitespaceText)
            {
                sb ??= new UnicodeBuilder();
                WhitespaceTextImpl.AppendStringValue(tree, next, sb);
            }
            next++;
        }
        if (sb is null)
        {
            return EmptyUnicodeString.Instance;
        }
        return sb.ToUnicodeString();
    }
}
