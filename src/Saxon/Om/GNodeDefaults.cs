// Ported from net/sf/saxon/om/GNode.java (its default methods) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Pattern.NodeTest;
using Sagain.Tree;
using Sagain.Tree.Iter;
using Sagain.Tree.Util;
using Sagain.Type;

namespace Sagain.Om;

/// <summary>
/// The Java <c>GNode</c> interface's default methods, which implementations of
/// <see cref="IGNode"/> call for the axes they have no better way to navigate (.NET
/// Framework has no default interface methods). They build every axis from the parent,
/// child and sibling axes.
/// </summary>
internal static class GNodeDefaults
{
    /// <summary>The ancestors, by following <see cref="IGNode.Parent"/>.</summary>
    /// <param name="node">The node.</param>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    public static ISequenceIterator IterateAncestorAxis(IGNode node, INodePredicate? predicate)
    {
        var iter = new IncrementalIterator(Check(node), n => n.Parent);
        return predicate is null ? iter : Navigator.Filter(iter, predicate);
    }

    /// <summary>The node and its ancestors: the node's own ancestor axis, with the node first.</summary>
    /// <param name="node">The node.</param>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    public static ISequenceIterator IterateAncestorOrSelfAxis(IGNode node, INodePredicate? predicate)
    {
        var ancestors = Check(node).IterateAncestorAxis(predicate);
        return Navigator.OrSelf(node, ancestors, predicate);
    }

    /// <summary>No attributes.</summary>
    /// <param name="node">The node.</param>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    public static ISequenceIterator IterateAttributeAxis(IGNode node, INodePredicate? predicate) =>
        EmptyIterator.Instance;

    /// <summary>The descendants, by walking the child axis.</summary>
    /// <param name="node">The node.</param>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    public static ISequenceIterator IterateDescendantAxis(IGNode node, INodePredicate? predicate)
    {
        var desc = new Navigator.DescendantIterator(Check(node), false, true);
        return predicate is not null ? Navigator.Filter(desc, predicate) : desc;
    }

    /// <summary>The node and its descendants, by walking the child axis.</summary>
    /// <param name="node">The node.</param>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    public static ISequenceIterator IterateDescendantOrSelfAxis(IGNode node, INodePredicate? predicate)
    {
        var desc = new Navigator.DescendantIterator(Check(node), true, true);
        return predicate is not null ? Navigator.Filter(desc, predicate) : desc;
    }

    /// <summary>The following axis, from the ancestors' following siblings and their descendants.</summary>
    /// <param name="node">The node.</param>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    public static ISequenceIterator IterateFollowingAxis(IGNode node, INodePredicate? predicate)
    {
        var foll = new Navigator.FollowingIterator(Check(node));
        return predicate is not null ? Navigator.Filter(foll, predicate) : foll;
    }

    /// <summary>The node and its own following axis.</summary>
    /// <param name="node">The node.</param>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    public static ISequenceIterator IterateFollowingOrSelfAxis(IGNode node, INodePredicate? predicate)
    {
        var foll = Check(node).IterateFollowingAxis(predicate);
        return Navigator.OrSelf(node, foll, predicate);
    }

    /// <summary>The node and its own following-sibling axis.</summary>
    /// <param name="node">The node.</param>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    public static ISequenceIterator IterateFollowingSiblingOrSelfAxis(IGNode node, INodePredicate? predicate)
    {
        var foll = Check(node).IterateFollowingSiblingAxis(predicate);
        return Navigator.OrSelf(node, foll, predicate);
    }

    /// <summary>
    /// An element's namespace nodes (<see cref="NamespaceNode.MakeIterator"/>); none for other
    /// kinds of node.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    public static ISequenceIterator IterateNamespaceAxis(IGNode node, INodePredicate? predicate)
    {
        if (Check(node).NodeKind == SaxonType.Element)
        {
            return NamespaceNode.MakeIterator((INodeInfo)node, predicate);
        }
        return EmptyIterator.Instance;
    }

    /// <summary>The parent, if there is one and it satisfies the predicate.</summary>
    /// <param name="node">The node.</param>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    public static ISequenceIterator IterateParentAxis(IGNode node, INodePredicate? predicate) =>
        Navigator.FilteredSingleton(Check(node).Parent, predicate);

    /// <summary>The preceding axis, from the ancestors' preceding siblings and their descendants.</summary>
    /// <param name="node">The node.</param>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    public static ISequenceIterator IteratePrecedingAxis(IGNode node, INodePredicate? predicate)
    {
        var prec = new Navigator.PrecedingIterator(Check(node), false);
        return predicate is not null ? Navigator.Filter(prec, predicate) : prec;
    }

    /// <summary>The node and its own preceding axis.</summary>
    /// <param name="node">The node.</param>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    public static ISequenceIterator IteratePrecedingOrSelfAxis(IGNode node, INodePredicate? predicate)
    {
        var prec = Check(node).IteratePrecedingAxis(predicate);
        return predicate is null || predicate.Test(node) ? new PrependIterator(node, prec) : prec;
    }

    /// <summary>The node and its own preceding-sibling axis.</summary>
    /// <param name="node">The node.</param>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    public static ISequenceIterator IteratePrecedingSiblingOrSelfAxis(IGNode node, INodePredicate? predicate)
    {
        var prec = Check(node).IteratePrecedingSiblingAxis(predicate);
        return predicate is null || predicate.Test(node) ? new PrependIterator(node, prec) : prec;
    }

    /// <summary>The node, if it satisfies the predicate.</summary>
    /// <param name="node">The node.</param>
    /// <param name="predicate">The condition nodes must satisfy, or null for all.</param>
    public static ISequenceIterator IterateSelfAxis(IGNode node, INodePredicate? predicate) =>
        Navigator.FilteredSingleton(Check(node), predicate);

    private static IGNode Check(IGNode node) => node ?? throw new ArgumentNullException(nameof(node));
}
