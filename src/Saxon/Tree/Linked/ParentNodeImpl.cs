// Ported from net/sf/saxon/tree/linked/ParentNodeImpl.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Pattern.NodeTest;
using Saxon.Str;
using Saxon.Tree.Iter;
using Saxon.Tree.Util;
using Saxon.Type;
using Saxon.Type.GNode;

namespace Saxon.Tree.Linked;

/// <summary>
/// A node of the linked tree that can have children: a document or an element. The children
/// are held as nothing, a single node, or an array. (Java <c>ParentNodeImpl</c>.)
/// </summary>
/// <remarks>
/// The Java synchronizes <c>addChild</c> and <c>compact</c>, which only a builder calls while
/// it builds the tree, so they aren't locked here; the update methods lock the tree.
/// </remarks>
public abstract class ParentNodeImpl : NodeImpl
{
    private object? _children; // null for none; a single NodeImpl; or a NodeImpl[]
    private int _sequence; // sequence number allocated during original tree creation

    /// <summary>The node's position in document order: its sequence number in the top 32 bits, or -1.</summary>
    protected internal sealed override long SequenceNumber =>
        RawSequenceNumber == -1 ? -1L : (long)RawSequenceNumber << 32;

    /// <summary>
    /// The number given to the node, in document order, when the tree was built; -1 for a node
    /// added later.
    /// </summary>
    protected internal int RawSequenceNumber
    {
        get => _sequence;
        set => _sequence = value;
    }

    /// <summary>Sets the children: null, a single node, or an array.</summary>
    /// <param name="children">The children.</param>
    protected internal void SetChildren(object? children) => _children = children;

    /// <summary>Whether the node has children.</summary>
    public sealed override bool HasChildNodes => _children is not null;

    /// <summary>The number of children.</summary>
    public int NumberOfChildren => _children switch
    {
        null => 0,
        NodeImpl => 1,
        _ => ((NodeImpl[])_children).Length,
    };

    /// <summary>The children that satisfy the predicate.</summary>
    /// <param name="predicate">The condition, or null for none.</param>
    public override ISequenceIterator IterateChildAxis(INodePredicate? predicate)
    {
        if (_children is null)
        {
            return EmptyIterator.Instance;
        }
        else if (_children is NodeImpl child)
        {
            if (predicate is null || ReferenceEquals(predicate, AnyGNode.Instance))
            {
                return SingletonIterator.MakeIterator(child);
            }
            return Navigator.FilteredSingleton(child, predicate);
        }
        else
        {
            if (predicate is null || ReferenceEquals(predicate, AnyGNodeType.Instance))
            {
                return new ArrayIterator<NodeImpl>((NodeImpl[])_children);
            }
            return new ChildEnumeration(this, predicate);
        }
    }

    /// <summary>The children.</summary>
    public override IEnumerable<INodeInfo> Children() => _children switch
    {
        null => [],
        NodeImpl child => [child],
        _ => (NodeImpl[])_children,
    };

    /// <summary>The children that satisfy a predicate.</summary>
    /// <param name="filter">The predicate.</param>
    public override IEnumerable<INodeInfo> Children(INodePredicate filter)
    {
        if (_children is null)
        {
            return [];
        }
        else if (filter is null || ReferenceEquals(filter, AnyGNodeType.Instance))
        {
            return Children();
        }
        else if (_children is NodeImpl child)
        {
            return filter.Test(child) ? [child] : [];
        }
        else
        {
            return Filtered((NodeImpl[])_children, filter);
        }
    }

    // The nodes that satisfy the filter, lazily (the Java's IterableUsingIteratorSupplier).
    private static IEnumerable<INodeInfo> Filtered(NodeImpl[] nodeArray, INodePredicate filter)
    {
        foreach (var n in nodeArray)
        {
            if (filter.Test(n))
            {
                yield return n;
            }
        }
    }

    /// <summary>The first child, or null if there is none.</summary>
    public sealed override NodeImpl? FirstChild => _children switch
    {
        null => null,
        NodeImpl child => child,
        _ => ((NodeImpl[])_children)[0],
    };

    /// <summary>The last child, or null if there is none.</summary>
    public sealed override NodeImpl? LastChild
    {
        get
        {
            if (_children is null)
            {
                return null;
            }
            if (_children is NodeImpl child)
            {
                return child;
            }
            var n = (NodeImpl[])_children;
            return n[n.Length - 1];
        }
    }

    /// <summary>The child at a position (from 0), or null if there is none.</summary>
    /// <param name="n">The position.</param>
    protected internal NodeImpl? GetNthChild(int n)
    {
        if (_children is null)
        {
            return null;
        }
        if (_children is NodeImpl child)
        {
            return n == 0 ? child : null;
        }
        var nodes = (NodeImpl[])_children;
        if (n < 0 || n >= nodes.Length)
        {
            return null;
        }
        return nodes[n];
    }

    /// <summary>Removes a child; adjacent text nodes left by the removal are merged.</summary>
    /// <param name="child">The child.</param>
    protected internal void RemoveChild(NodeImpl child)
    {
        if (_children is null)
        {
            return;
        }
        if (ReferenceEquals(_children, child))
        {
            _children = null;
            return;
        }
        var nodes = (NodeImpl[])_children;
        for (var i = 0; i < nodes.Length; i++)
        {
            if (ReferenceEquals(nodes[i], child))
            {
                if (nodes.Length == 2)
                {
                    _children = nodes[1 - i];
                }
                else
                {
                    var n2 = new NodeImpl[nodes.Length - 1];
                    if (i > 0)
                    {
                        Array.Copy(nodes, 0, n2, 0, i);
                    }
                    if (i < nodes.Length - 1)
                    {
                        Array.Copy(nodes, i + 1, n2, i, nodes.Length - i - 1);
                    }
                    _children = CleanUpChildren(n2);
                }
                break;
            }
        }
    }

    // Tidies the children after a change: merges adjacent text nodes, drops empty ones, and
    // renumbers the sibling positions.
    private static NodeImpl[] CleanUpChildren(NodeImpl[] children)
    {
        var prevText = false;
        var j = 0;
        var c2 = new NodeImpl[children.Length];
        foreach (var node in children)
        {
            if (node is TextImpl)
            {
                if (prevText)
                {
                    var prev = (TextImpl)c2[j - 1];
                    prev.ReplaceStringValue(prev.UnicodeStringValue.Concat(node.UnicodeStringValue));
                }
                else if (!node.UnicodeStringValue.IsEmpty)
                {
                    prevText = true;
                    node.SetSiblingPosition(j);
                    c2[j++] = node;
                }
            }
            else
            {
                node.SetSiblingPosition(j);
                c2[j++] = node;
                prevText = false;
            }
        }
        if (j == c2.Length)
        {
            return c2;
        }
        Array.Resize(ref c2, j);
        return c2;
    }

    /// <summary>The string value: the text of the descendant text nodes, in document order.</summary>
    public override UnicodeString UnicodeStringValue
    {
        get
        {
            UnicodeBuilder? sb = null;
            var next = FirstChild;
            while (next is not null)
            {
                if (next is TextImpl)
                {
                    sb ??= new UnicodeBuilder();
                    sb.Accept(next.UnicodeStringValue);
                }
                next = next.GetNextInDocument(this);
            }
            if (sb is null)
            {
                return EmptyUnicodeString.Instance;
            }
            return sb.ToUnicodeString();
        }
    }

    /// <summary>Adds a child while the tree is being built.</summary>
    /// <param name="node">The child.</param>
    /// <param name="index">Its position.</param>
    protected internal void AddChild(NodeImpl node, int index)
    {
        if (node is null)
        {
            throw new ArgumentNullException(nameof(node));
        }
        NodeImpl[] c;
        if (_children is null)
        {
            c = new NodeImpl[10];
        }
        else if (_children is NodeImpl child)
        {
            c = new NodeImpl[10];
            c[0] = child;
        }
        else
        {
            c = (NodeImpl[])_children;
        }
        if (index >= c.Length)
        {
            Array.Resize(ref c, c.Length * 2);
        }
        c[index] = node;
        node.RawParent = this;
        node.SetSiblingPosition(index);
        _children = c;
    }

    /// <summary>Inserts nodes as children, before or after the existing ones.</summary>
    /// <param name="source">The nodes to insert (nodes of other trees are copied).</param>
    /// <param name="atStart">True to insert them first, false last.</param>
    /// <param name="inherit">Whether inserted elements inherit this node's namespaces.</param>
    public override void InsertChildren(INodeInfo[] source, bool atStart, bool inherit)
    {
        if (atStart)
        {
            InsertChildrenAt(source, 0, inherit);
        }
        else
        {
            InsertChildrenAt(source, NumberOfChildren, inherit);
        }
    }

    /// <summary>Inserts nodes as children at a position.</summary>
    /// <param name="source">The nodes to insert.</param>
    /// <param name="index">The position: the nodes go before the child now there.</param>
    /// <param name="inherit">Whether inserted elements inherit this node's namespaces.</param>
    protected internal void InsertChildrenAt(INodeInfo[] source, int index, bool inherit)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        lock (SyncRoot)
        {
            if (source.Length == 0)
            {
                return;
            }
            var source2 = AdjustSuppliedNodeArray(source, inherit);
            if (_children is null)
            {
                if (source2.Length == 1)
                {
                    _children = source2[0];
                    source2[0].SetSiblingPosition(0);
                }
                else
                {
                    _children = CleanUpChildren(source2);
                }
            }
            else if (_children is NodeImpl only)
            {
                var adjacent = index == 0 ? source2.Length - 1 : 0;
                if (only is TextImpl text && source2[adjacent] is TextImpl)
                {
                    if (index == 0)
                    {
                        source2[adjacent].ReplaceStringValue(
                            source2[adjacent].UnicodeStringValue.Concat(text.UnicodeStringValue));
                    }
                    else
                    {
                        source2[adjacent].ReplaceStringValue(
                            text.UnicodeStringValue.Concat(source2[adjacent].UnicodeStringValue));
                    }
                    _children = CleanUpChildren(source2);
                }
                else
                {
                    var n2 = new NodeImpl[source2.Length + 1];
                    if (index == 0)
                    {
                        Array.Copy(source2, 0, n2, 0, source2.Length);
                        n2[source2.Length] = only;
                    }
                    else
                    {
                        n2[0] = only;
                        Array.Copy(source2, 0, n2, 1, source2.Length);
                    }
                    _children = CleanUpChildren(n2);
                }
            }
            else
            {
                var n0 = (NodeImpl[])_children;
                var n2 = new NodeImpl[n0.Length + source2.Length];
                Array.Copy(n0, 0, n2, 0, index);
                Array.Copy(source2, 0, n2, index, source2.Length);
                Array.Copy(n0, index, n2, index + source2.Length, n0.Length - index);
                _children = CleanUpChildren(n2);
            }
        }
    }

    // A node of this tree as it is; a node of another tree model copied into this one. The copy
    // of an element has no sequence numbers, like other nodes added after the tree was built;
    // the Java's has sequence numbers from 1, which clash with this tree's (generate-id() gives
    // the same ID as another element, and document order is wrong): SAXON-BUGS.md, bug 76.
    private NodeImpl ConvertForeignNode(INodeInfo source)
    {
        if (source is not NodeImpl)
        {
            switch (source.NodeKind)
            {
                case SaxonType.Text:
                    return new TextImpl(source.UnicodeStringValue);
                case SaxonType.Comment:
                    return new CommentImpl(source.UnicodeStringValue);
                case SaxonType.ProcessingInstruction:
                    return new ProcInstImpl(source.LocalPart, source.UnicodeStringValue);
                case SaxonType.Element:
                    var builder = new LinkedTreeBuilder(Configuration.MakePipelineConfiguration(), Durability.Mutable)
                    {
                        // (the Java numbers the copy's elements from 1, as in a tree of their own:
                        // SAXON-BUGS.md, bug 76)
                        AllocateSequenceNumbers = false,
                    };
                    try
                    {
                        builder.Open();
                        source.Copy(builder, CopyOptions.AllNamespaces, Loc.None);
                        builder.Close();
                    }
                    catch (Trans.XPathException)
                    {
                        throw new ArgumentException(
                            "Failed to convert inserted element node to an instance of net.sf.saxon.om.tree.ElementImpl");
                    }
                    return (NodeImpl)builder.CurrentRoot!;
                default:
                    throw new ArgumentException(
                        "Cannot insert a node unless it is an element, comment, text node, or processing instruction");
            }
        }
        return (NodeImpl)source;
    }

    /// <summary>Replaces the child at a position with other nodes.</summary>
    /// <param name="source">The new nodes.</param>
    /// <param name="index">The child's position.</param>
    /// <param name="inherit">Whether inserted elements inherit this node's namespaces.</param>
    /// <remarks>
    /// Where a single child is replaced by a single node, the Java leaves that node's sibling
    /// position as it was (in the tree it came from), so it can be its own previous or next
    /// sibling; here it is set to 0 (SAXON-BUGS.md, bug 75).
    /// </remarks>
    protected internal void ReplaceChildrenAt(INodeInfo[] source, int index, bool inherit)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }
        lock (SyncRoot)
        {
            if (_children is null)
            {
                return;
            }
            var source2 = AdjustSuppliedNodeArray(source, inherit);
            if (_children is NodeImpl)
            {
                if (source2.Length == 0)
                {
                    _children = null;
                }
                else if (source2.Length == 1)
                {
                    _children = source2[0];
                    source2[0].SetSiblingPosition(0);
                }
                else
                {
                    var n2 = new NodeImpl[source2.Length];
                    Array.Copy(source2, 0, n2, 0, source.Length);
                    _children = CleanUpChildren(n2);
                }
            }
            else
            {
                var n0 = (NodeImpl[])_children;
                var n2 = new NodeImpl[n0.Length + source2.Length - 1];
                Array.Copy(n0, 0, n2, 0, index);
                Array.Copy(source2, 0, n2, index, source2.Length);
                Array.Copy(n0, index + 1, n2, index + source2.Length, n0.Length - index - 1);
                _children = CleanUpChildren(n2);
            }
        }
    }

    // The nodes to insert, as nodes of this tree with this node as their parent.
    private NodeImpl[] AdjustSuppliedNodeArray(INodeInfo[] source, bool inherit)
    {
        var source2 = new NodeImpl[source.Length];
        for (var i = 0; i < source.Length; i++)
        {
            source2[i] = ConvertForeignNode(source[i]);
            var child = source2[i];
            child.RawParent = this;
            if (child is ElementImpl element)
            {
                // If the child has no xmlns="xxx" declaration, then add an xmlns="" to prevent
                // false inheritance from the new parent
                element.FixupInsertedNamespaces(inherit);
            }
        }
        return source2;
    }

    /// <summary>
    /// Trims the array of children to its final size once the builder has added them all.
    /// </summary>
    /// <param name="size">The number of children.</param>
    public virtual void Compact(int size)
    {
        if (size == 0)
        {
            _children = null;
        }
        else if (size == 1)
        {
            if (_children is NodeImpl[] array)
            {
                _children = array[0];
            }
        }
        else
        {
            // Always a new array, as Arrays.copyOf gives: the builder lends each element an array
            // from its pool, and Array.Resize would keep that array when the size is its length.
            var array = new NodeImpl[size];
            Array.Copy((NodeImpl[])_children!, array, size);
            _children = array;
        }
    }

    // The tree's lock, for changes to it.
    private object SyncRoot => PhysicalRoot!.SyncRoot;
}
