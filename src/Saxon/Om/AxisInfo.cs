// Ported from net/sf/saxon/om/AxisInfo.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Om;

/// <summary>
/// The XPath axes, by number, and what's known about each. (Java <c>AxisInfo</c>.)
/// </summary>
/// <remarks>
/// <para>
/// The axis numbers are <c>int</c> constants, as in the Java, because they index the tables
/// here and are stored in compiled expressions. The Java's public arrays are read-only lists
/// here, so callers can't change them.
/// </para>
/// <para>
/// <see cref="PrecedingOrAncestor"/> is for Saxon's own use (<c>xsl:number</c>); XPath can't
/// name it. As in the Java, <see cref="ContainsNodeKind"/>, <see cref="InverseAxis"/>,
/// <see cref="ExcludeSelfAxis"/> and <see cref="GetTargetUType"/> have no entry for it.
/// </para>
/// </remarks>
internal static class AxisInfo
{
    /// <summary>The ancestor axis.</summary>
    public const int Ancestor = 0;

    /// <summary>The ancestor-or-self axis.</summary>
    public const int AncestorOrSelf = 1;

    /// <summary>The attribute axis.</summary>
    public const int Attribute = 2;

    /// <summary>The child axis.</summary>
    public const int Child = 3;

    /// <summary>The descendant axis.</summary>
    public const int Descendant = 4;

    /// <summary>The descendant-or-self axis.</summary>
    public const int DescendantOrSelf = 5;

    /// <summary>The following axis.</summary>
    public const int Following = 6;

    /// <summary>The following-sibling axis.</summary>
    public const int FollowingSibling = 7;

    /// <summary>The namespace axis.</summary>
    public const int Namespace = 8;

    /// <summary>The parent axis.</summary>
    public const int Parent = 9;

    /// <summary>The preceding axis.</summary>
    public const int Preceding = 10;

    /// <summary>The preceding-sibling axis.</summary>
    public const int PrecedingSibling = 11;

    /// <summary>The self axis.</summary>
    public const int Self = 12;

    /// <summary>The following-or-self axis (XPath 4.0).</summary>
    public const int FollowingOrSelf = 13;

    /// <summary>The following-sibling-or-self axis (XPath 4.0).</summary>
    public const int FollowingSiblingOrSelf = 14;

    /// <summary>The preceding-or-self axis (XPath 4.0).</summary>
    public const int PrecedingOrSelf = 15;

    /// <summary>The preceding-sibling-or-self axis (XPath 4.0).</summary>
    public const int PrecedingSiblingOrSelf = 16;

    /// <summary>
    /// The preceding-or-ancestor axis: the preceding axis with the ancestors added, in reverse
    /// document order. For Saxon's own use only.
    /// </summary>
    public const int PrecedingOrAncestor = 17;

    /// <summary>
    /// Each axis's principal node kind, by axis number: attribute for the attribute axis,
    /// namespace for the namespace axis, element for the others. (Java <c>principalNodeType</c>.)
    /// </summary>
    public static IReadOnlyList<short> PrincipalNodeType { get; } = Array.AsReadOnly(new short[]
    {
        SaxonType.Element, // ancestor
        SaxonType.Element, // ancestor-or-self
        SaxonType.Attribute, // attribute
        SaxonType.Element, // child
        SaxonType.Element, // descendant
        SaxonType.Element, // descendant-or-self
        SaxonType.Element, // following
        SaxonType.Element, // following-sibling
        SaxonType.Namespace, // namespace
        SaxonType.Element, // parent
        SaxonType.Element, // preceding
        SaxonType.Element, // preceding-sibling
        SaxonType.Element, // self
        SaxonType.Element, // following-or-self
        SaxonType.Element, // following-sibling-or-self
        SaxonType.Element, // preceding-or-self
        SaxonType.Element, // preceding-sibling-or-self
        SaxonType.Element, // preceding-or-ancestor
    });

    /// <summary>
    /// Each axis's principal node kind as a <see cref="Type.UType"/>, by axis number. (Java
    /// <c>principalNodeUType</c>.)
    /// </summary>
    public static IReadOnlyList<UType> PrincipalNodeUType { get; } = Array.AsReadOnly(new[]
    {
        UType.Element, // ancestor
        UType.Element, // ancestor-or-self
        UType.Attribute, // attribute
        UType.Element, // child
        UType.Element, // descendant
        UType.Element, // descendant-or-self
        UType.Element, // following
        UType.Element, // following-sibling
        UType.Namespace, // namespace
        UType.Element, // parent
        UType.Element, // preceding
        UType.Element, // preceding-sibling
        UType.Element, // self
        UType.Element, // following-or-self
        UType.Element, // following-sibling-or-self
        UType.Element, // preceding-or-self
        UType.Element, // preceding-sibling-or-self
        UType.Element, // preceding-or-ancestor
    });

    /// <summary>
    /// Whether each axis, by number, is a forward axis (true) or a reverse axis (false). (Java
    /// <c>isForwards</c>.)
    /// </summary>
    public static IReadOnlyList<bool> IsForwards { get; } = Array.AsReadOnly(new[]
    {
        false, // ancestor
        false, // ancestor-or-self
        true, // attribute
        true, // child
        true, // descendant
        true, // descendant-or-self
        true, // following
        true, // following-sibling
        true, // namespace
        true, // parent
        false, // preceding
        false, // preceding-sibling
        true, // self
        true, // following-or-self
        true, // following-sibling-or-self
        false, // preceding-or-self
        false, // preceding-sibling-or-self
        false, // preceding-or-ancestor
    });

    /// <summary>
    /// Whether each axis, by number, is a peer axis: one whose nodes are never ancestors or
    /// descendants of each other, so its results need no sorting to remove duplicates. (Java
    /// <c>isPeerAxis</c>.)
    /// </summary>
    public static IReadOnlyList<bool> IsPeerAxis { get; } = Array.AsReadOnly(new[]
    {
        false, // ancestor
        false, // ancestor-or-self
        true, // attribute
        true, // child
        false, // descendant
        false, // descendant-or-self
        false, // following
        true, // following-sibling
        true, // namespace
        true, // parent
        false, // preceding
        true, // preceding-sibling
        true, // self
        false, // following-or-self
        true, // following-sibling-or-self
        false, // preceding-or-self
        true, // preceding-sibling-or-self
        false, // preceding-or-ancestor
    });

    /// <summary>
    /// Whether each axis, by number, stays within the subtree rooted at the starting node.
    /// (Java <c>isSubtreeAxis</c>.)
    /// </summary>
    public static IReadOnlyList<bool> IsSubtreeAxis { get; } = Array.AsReadOnly(new[]
    {
        false, // ancestor
        false, // ancestor-or-self
        true, // attribute
        true, // child
        true, // descendant
        true, // descendant-or-self
        false, // following
        false, // following-sibling
        true, // namespace
        false, // parent
        false, // preceding
        false, // preceding-sibling
        true, // self
        false, // following-or-self
        false, // following-sibling-or-self
        false, // preceding-or-self
        false, // preceding-sibling-or-self
        false, // preceding-or-ancestor
    });

    /// <summary>Each axis's name, by number, as XPath writes it. (Java <c>axisName</c>.)</summary>
    public static IReadOnlyList<string> AxisName { get; } = Array.AsReadOnly(new[]
    {
        "ancestor",
        "ancestor-or-self",
        "attribute",
        "child",
        "descendant",
        "descendant-or-self",
        "following",
        "following-sibling",
        "namespace",
        "parent",
        "preceding",
        "preceding-sibling",
        "self",
        "following-or-self",
        "following-sibling-or-self",
        "preceding-or-self",
        "preceding-sibling-or-self",
        "preceding-or-ancestor",
    });

    /// <summary>
    /// The number of the axis XPath names <paramref name="name"/>. "preceding-or-ancestor"
    /// isn't accepted: it's for Saxon's own use.
    /// </summary>
    /// <param name="name">The axis name, such as "following-sibling".</param>
    /// <exception cref="XPathException">There's no axis of that name.</exception>
    public static int GetAxisNumber(string name) => name switch
    {
        "ancestor" => Ancestor,
        "ancestor-or-self" => AncestorOrSelf,
        "attribute" => Attribute,
        "child" => Child,
        "descendant" => Descendant,
        "descendant-or-self" => DescendantOrSelf,
        "following" => Following,
        "following-or-self" => FollowingOrSelf,
        "following-sibling" => FollowingSibling,
        "following-sibling-or-self" => FollowingSiblingOrSelf,
        "namespace" => Namespace,
        "parent" => Parent,
        "preceding" => Preceding,
        "preceding-or-self" => PrecedingOrSelf,
        "preceding-sibling" => PrecedingSibling,
        "preceding-sibling-or-self" => PrecedingSiblingOrSelf,
        "self" => Self,
        _ => throw new XPathException("Unknown axis name: " + name),
    };

    private const int Doc = 1 << SaxonType.Document;
    private const int Ele = 1 << SaxonType.Element;
    private const int Att = 1 << SaxonType.Attribute;
    private const int Tex = 1 << SaxonType.Text;
    private const int Pin = 1 << SaxonType.ProcessingInstruction;
    private const int Com = 1 << SaxonType.Comment;
    private const int Nam = 1 << SaxonType.Namespace;

    // For each axis, the kinds of starting node from which it is always empty.
    private static readonly int[] VoidAxisTable =
    [
        Doc, // ancestor
        0, // ancestor-or-self
        Doc | Att | Tex | Pin | Com | Nam, // attribute
        Att | Tex | Pin | Com | Nam, // child
        Att | Tex | Pin | Com | Nam, // descendant
        0, // descendant-or-self
        Doc, // following
        Doc | Att | Nam, // following-sibling
        Doc | Att | Tex | Pin | Com | Nam, // namespace
        Doc, // parent
        Doc, // preceding
        Doc | Att | Nam, // preceding-sibling
        0, // self
        0, // following-or-self
        0, // following-sibling-or-self
        0, // preceding-or-self
        0, // preceding-sibling-or-self
        0, // preceding-or-ancestor
    ];

    /// <summary>
    /// Whether an axis is always empty from a node of a given kind (for example the child axis
    /// from an attribute).
    /// </summary>
    /// <param name="axis">The axis number.</param>
    /// <param name="nodeKind">The kind of the starting node, such as <see cref="SaxonType.Element"/>.</param>
    public static bool IsAlwaysEmpty(int axis, int nodeKind) => (VoidAxisTable[axis] & (1 << nodeKind)) != 0;

    // For each axis, the kinds of node it can contain.
    private static readonly int[] NodeKindTable =
    [
        Doc | Ele, // ancestor
        Doc | Ele | Att | Tex | Pin | Com | Nam, // ancestor-or-self
        Att, // attribute
        Ele | Tex | Pin | Com, // child
        Ele | Tex | Pin | Com, // descendant
        Doc | Ele | Att | Tex | Pin | Com | Nam, // descendant-or-self
        Ele | Tex | Pin | Com, // following
        Ele | Tex | Pin | Com, // following-sibling
        Nam, // namespace
        Doc | Ele, // parent
        Ele | Tex | Pin | Com, // preceding
        Ele | Tex | Pin | Com, // preceding-sibling
        Doc | Ele | Att | Tex | Pin | Com | Nam, // self
        Doc | Ele | Att | Tex | Pin | Com | Nam, // following-or-self
        Doc | Ele | Att | Tex | Pin | Com | Nam, // following-sibling-or-self
        Doc | Ele | Att | Tex | Pin | Com | Nam, // preceding-or-self
        Doc | Ele | Att | Tex | Pin | Com | Nam, // preceding-sibling-or-self
    ];

    /// <summary>
    /// Whether an axis can contain nodes of a given kind. <see cref="SaxonType.XNode"/>,
    /// <see cref="SaxonType.GNode"/> and <see cref="SaxonType.Item"/> count as every kind.
    /// </summary>
    /// <param name="axis">The axis number (not <see cref="PrecedingOrAncestor"/>).</param>
    /// <param name="nodeKind">The node kind.</param>
    public static bool ContainsNodeKind(int axis, int nodeKind) =>
        nodeKind == SaxonType.XNode
        || nodeKind == SaxonType.GNode
        || nodeKind == SaxonType.Item
        || (NodeKindTable[axis] & (1 << nodeKind)) != 0;

    /// <summary>
    /// The axis that leads back, by axis number: if a node is on axis A from N, N is on the
    /// inverse of A from that node (descendant for ancestor, parent for child and so on).
    /// (Java <c>inverseAxis</c>.)
    /// </summary>
    public static IReadOnlyList<int> InverseAxis { get; } = Array.AsReadOnly(new[]
    {
        Descendant, // ancestor
        DescendantOrSelf, // ancestor-or-self
        Parent, // attribute
        Parent, // child
        Ancestor, // descendant
        AncestorOrSelf, // descendant-or-self
        Preceding, // following
        PrecedingSibling, // following-sibling
        Parent, // namespace
        Child, // parent
        Following, // preceding
        FollowingSibling, // preceding-sibling
        Self, // self
        PrecedingOrSelf, // following-or-self
        PrecedingSiblingOrSelf, // following-sibling-or-self
        FollowingOrSelf, // preceding-or-self
        FollowingSiblingOrSelf, // preceding-sibling-or-self
    });

    /// <summary>
    /// The axis without the starting node, by axis number: ancestor for ancestor-or-self and so
    /// on; the axis itself for the others. (Java <c>excludeSelfAxis</c>.)
    /// </summary>
    public static IReadOnlyList<int> ExcludeSelfAxis { get; } = Array.AsReadOnly(new[]
    {
        Ancestor, // ancestor
        Ancestor, // ancestor-or-self
        Attribute, // attribute
        Child, // child
        Descendant, // descendant
        Descendant, // descendant-or-self
        Following, // following
        FollowingSibling, // following-sibling
        Namespace, // namespace
        Parent, // parent
        Preceding, // preceding
        PrecedingSibling, // preceding-sibling
        Self, // self
        Following, // following-or-self
        FollowingSibling, // following-sibling-or-self
        Preceding, // preceding-or-self
        PrecedingSibling, // preceding-sibling-or-self
    });

    private static readonly Dictionary<(PrimitiveUType Origin, int Axis), UType> AxisTransitions = MakeAxisTransitions();

    /// <summary>
    /// The kinds of node an axis can reach from nodes of the given kinds: for example the child
    /// axis from a document or element reaches elements, text nodes, comments and processing
    /// instructions. JNodes reach JNodes.
    /// </summary>
    /// <param name="origin">The kinds of the starting nodes.</param>
    /// <param name="axis">The axis number (not <see cref="PrecedingOrAncestor"/>).</param>
    /// <exception cref="InvalidOperationException">
    /// There's no entry for the axis (the Java's <c>AssertionError</c>).
    /// </exception>
    public static UType GetTargetUType(UType origin, int axis)
    {
        if (origin is null)
        {
            throw new ArgumentNullException(nameof(origin));
        }
        var resultType = UType.Void;
        if (origin == UType.JNode)
        {
            return UType.JNode;
        }
        foreach (var u in origin.Intersection(UType.XNode).Decompose())
        {
            if (!AxisTransitions.TryGetValue((u, axis), out var r))
            {
                throw new InvalidOperationException("Unknown transitions for primitive type " + u + "::" + axis);
            }
            resultType = resultType.Union(r);
        }
        if (origin.Overlaps(UType.JNode))
        {
            resultType = resultType.Union(UType.JNode);
        }
        return resultType;
    }

    private static Dictionary<(PrimitiveUType, int), UType> MakeAxisTransitions()
    {
        var t = new Dictionary<(PrimitiveUType, int), UType>();
        void E(PrimitiveUType origin, int axis, UType target) => t[(origin, axis)] = target;

        E(PrimitiveUType.Document, Ancestor, UType.Void);
        E(PrimitiveUType.Document, AncestorOrSelf, UType.Document);
        E(PrimitiveUType.Document, Attribute, UType.Void);
        E(PrimitiveUType.Document, Child, UType.ChildNodeKinds);
        E(PrimitiveUType.Document, Descendant, UType.ChildNodeKinds);
        E(PrimitiveUType.Document, DescendantOrSelf, UType.Document.Union(UType.ChildNodeKinds));
        E(PrimitiveUType.Document, Following, UType.Void);
        E(PrimitiveUType.Document, FollowingSibling, UType.Void);
        E(PrimitiveUType.Document, Namespace, UType.Void);
        E(PrimitiveUType.Document, Parent, UType.Void);
        E(PrimitiveUType.Document, Preceding, UType.Void);
        E(PrimitiveUType.Document, PrecedingSibling, UType.Void);
        E(PrimitiveUType.Document, Self, UType.Document);
        E(PrimitiveUType.Document, FollowingOrSelf, UType.Document);
        E(PrimitiveUType.Document, FollowingSiblingOrSelf, UType.Document);
        E(PrimitiveUType.Document, PrecedingOrSelf, UType.Document);
        E(PrimitiveUType.Document, PrecedingSiblingOrSelf, UType.Document);

        E(PrimitiveUType.Element, Ancestor, UType.ParentNodeKinds);
        E(PrimitiveUType.Element, AncestorOrSelf, UType.ParentNodeKinds);
        E(PrimitiveUType.Element, Attribute, UType.Attribute);
        E(PrimitiveUType.Element, Child, UType.ChildNodeKinds);
        E(PrimitiveUType.Element, Descendant, UType.ChildNodeKinds);
        E(PrimitiveUType.Element, DescendantOrSelf, UType.ChildNodeKinds);
        E(PrimitiveUType.Element, Following, UType.ChildNodeKinds);
        E(PrimitiveUType.Element, FollowingSibling, UType.ChildNodeKinds);
        E(PrimitiveUType.Element, Namespace, UType.Namespace);
        E(PrimitiveUType.Element, Parent, UType.ParentNodeKinds);
        E(PrimitiveUType.Element, Preceding, UType.ChildNodeKinds);
        E(PrimitiveUType.Element, PrecedingSibling, UType.ChildNodeKinds);
        E(PrimitiveUType.Element, Self, UType.Element);
        E(PrimitiveUType.Element, FollowingOrSelf, UType.ChildNodeKinds);
        E(PrimitiveUType.Element, FollowingSiblingOrSelf, UType.ChildNodeKinds);
        E(PrimitiveUType.Element, PrecedingOrSelf, UType.ChildNodeKinds);
        E(PrimitiveUType.Element, PrecedingSiblingOrSelf, UType.ChildNodeKinds);

        E(PrimitiveUType.Attribute, Ancestor, UType.ParentNodeKinds);
        E(PrimitiveUType.Attribute, AncestorOrSelf, UType.Attribute.Union(UType.ParentNodeKinds));
        E(PrimitiveUType.Attribute, Attribute, UType.Void);
        E(PrimitiveUType.Attribute, Child, UType.Void);
        E(PrimitiveUType.Attribute, Descendant, UType.Void);
        E(PrimitiveUType.Attribute, DescendantOrSelf, UType.Attribute);
        E(PrimitiveUType.Attribute, Following, UType.ChildNodeKinds);
        E(PrimitiveUType.Attribute, FollowingSibling, UType.Void);
        E(PrimitiveUType.Attribute, Namespace, UType.Void);
        E(PrimitiveUType.Attribute, Parent, UType.Element);
        E(PrimitiveUType.Attribute, Preceding, UType.ChildNodeKinds);
        E(PrimitiveUType.Attribute, PrecedingSibling, UType.Void);
        E(PrimitiveUType.Attribute, Self, UType.Attribute);
        E(PrimitiveUType.Attribute, FollowingOrSelf, UType.ChildNodeKinds.Union(UType.Attribute));
        E(PrimitiveUType.Attribute, FollowingSiblingOrSelf, UType.Attribute);
        E(PrimitiveUType.Attribute, PrecedingOrSelf, UType.ChildNodeKinds.Union(UType.Attribute));
        E(PrimitiveUType.Attribute, PrecedingSiblingOrSelf, UType.Attribute);

        foreach (var (kind, self) in new[]
                 {
                     (PrimitiveUType.Text, UType.Text),
                     (PrimitiveUType.Pi, UType.Pi),
                     (PrimitiveUType.Comment, UType.Comment),
                 })
        {
            // Text nodes, processing instructions and comments: the Java lists the same
            // transitions for each.
            E(kind, Ancestor, UType.ParentNodeKinds);
            E(kind, AncestorOrSelf, self.Union(UType.ParentNodeKinds));
            E(kind, Attribute, UType.Void);
            E(kind, Child, UType.Void);
            E(kind, Descendant, UType.Void);
            E(kind, DescendantOrSelf, self);
            E(kind, Following, UType.ChildNodeKinds);
            E(kind, FollowingSibling, UType.ChildNodeKinds);
            E(kind, Namespace, UType.Void);
            E(kind, Parent, UType.ParentNodeKinds);
            E(kind, Preceding, UType.ChildNodeKinds);
            E(kind, PrecedingSibling, UType.ChildNodeKinds);
            E(kind, Self, self);
            E(kind, FollowingOrSelf, UType.ChildNodeKinds);
            E(kind, FollowingSiblingOrSelf, UType.ChildNodeKinds);
            E(kind, PrecedingOrSelf, UType.ChildNodeKinds);
            E(kind, PrecedingSiblingOrSelf, UType.ChildNodeKinds);
        }

        E(PrimitiveUType.Namespace, Ancestor, UType.ParentNodeKinds);
        E(PrimitiveUType.Namespace, AncestorOrSelf, UType.Namespace.Union(UType.ParentNodeKinds));
        E(PrimitiveUType.Namespace, Attribute, UType.Void);
        E(PrimitiveUType.Namespace, Child, UType.Void);
        E(PrimitiveUType.Namespace, Descendant, UType.Void);
        E(PrimitiveUType.Namespace, DescendantOrSelf, UType.Namespace);
        E(PrimitiveUType.Namespace, Following, UType.ChildNodeKinds);
        E(PrimitiveUType.Namespace, FollowingSibling, UType.Void);
        E(PrimitiveUType.Namespace, Namespace, UType.Void);
        E(PrimitiveUType.Namespace, Parent, UType.Element);
        E(PrimitiveUType.Namespace, Preceding, UType.ChildNodeKinds);
        E(PrimitiveUType.Namespace, PrecedingSibling, UType.Void);
        E(PrimitiveUType.Namespace, Self, UType.Namespace);
        E(PrimitiveUType.Namespace, FollowingOrSelf, UType.ChildNodeKinds.Union(UType.Namespace));
        E(PrimitiveUType.Namespace, FollowingSiblingOrSelf, UType.Namespace);
        E(PrimitiveUType.Namespace, PrecedingOrSelf, UType.ChildNodeKinds.Union(UType.Namespace));
        E(PrimitiveUType.Namespace, PrecedingSiblingOrSelf, UType.Namespace);
        return t;
    }
}
