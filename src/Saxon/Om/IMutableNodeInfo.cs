// Ported from net/sf/saxon/om/MutableNodeInfo.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Str;
using Sagain.Type;

namespace Sagain.Om;

/// <summary>
/// A node that can be changed in place: the operations XQuery Update needs (in Saxon-HE, only
/// the linked tree and orphan nodes have them). (Java <c>MutableNodeInfo</c>.)
/// </summary>
/// <remarks>
/// The Java's default methods <c>removeNamespace</c> and <c>addNamespace(String, NamespaceUri)</c>
/// are interface members here (.NET Framework 4.8 has no default interface methods); a node
/// that has no use for them does nothing.
/// </remarks>
internal interface IMutableNodeInfo : INodeInfo
{
    /// <summary>Sets the node's type annotation (for elements and attributes).</summary>
    /// <param name="type">The type.</param>
    void SetTypeAnnotation(ISchemaType type);

    /// <summary>Inserts copies of nodes as children of this node.</summary>
    /// <param name="source">The nodes to insert: elements, text, comments and processing instructions.</param>
    /// <param name="atStart">True to insert them before the existing children, false after.</param>
    /// <param name="inherit">Whether inserted elements inherit this node's namespaces.</param>
    void InsertChildren(INodeInfo[] source, bool atStart, bool inherit);

    /// <summary>Inserts copies of nodes as siblings of this node.</summary>
    /// <param name="source">The nodes to insert.</param>
    /// <param name="before">True to insert them before this node, false after.</param>
    /// <param name="inherit">Whether inserted elements inherit the parent's namespaces.</param>
    void InsertSiblings(INodeInfo[] source, bool before, bool inherit);

    /// <summary>Replaces the attributes of an element.</summary>
    /// <param name="attributes">The new attributes.</param>
    void SetAttributes(IAttributeMap attributes);

    /// <summary>Removes an attribute from this element; does nothing if it isn't one of its attributes.</summary>
    /// <param name="attribute">The attribute node.</param>
    void RemoveAttribute(INodeInfo attribute);

    /// <summary>Adds an attribute to this element (replacing one of the same name, as the tree decides).</summary>
    /// <param name="name">The attribute's name.</param>
    /// <param name="attType">Its type annotation.</param>
    /// <param name="value">Its string value.</param>
    /// <param name="properties">Receiver options, such as <see cref="ReceiverOption.IsId"/>.</param>
    /// <param name="inheritNamespaces">Whether a namespace added for its name is inherited by the children.</param>
    void AddAttribute(INodeName name, ISimpleType attType, string value, int properties, bool inheritNamespaces);

    /// <summary>Removes a namespace binding from this element (Java's default method does nothing).</summary>
    /// <param name="prefix">The prefix.</param>
    void RemoveNamespace(string prefix);

    /// <summary>Adds a namespace binding to this element (Java's default method does nothing).</summary>
    /// <param name="prefix">The prefix.</param>
    /// <param name="uri">The namespace.</param>
    void AddNamespace(string prefix, NamespaceUri uri);

    /// <summary>Deletes the node: it is detached from its parent.</summary>
    void Delete();

    /// <summary>Whether the node, or one of its ancestors, has been deleted.</summary>
    bool IsDeleted { get; }

    /// <summary>Replaces this node with other nodes.</summary>
    /// <param name="replacement">The new nodes.</param>
    /// <param name="inherit">Whether inserted elements inherit the parent's namespaces.</param>
    void Replace(INodeInfo[] replacement, bool inherit);

    /// <summary>Replaces the node's string value (an element's children become one text node).</summary>
    /// <param name="stringValue">The new value.</param>
    void ReplaceStringValue(UnicodeString stringValue);

    /// <summary>Renames the node.</summary>
    /// <param name="newName">The new name.</param>
    /// <param name="inherit">Whether a namespace added for the name is inherited by the children.</param>
    void Rename(INodeName newName, bool inherit);

    /// <summary>Adds a namespace binding to this element.</summary>
    /// <param name="binding">The binding.</param>
    /// <param name="inherit">Whether the children inherit it.</param>
    void AddNamespace(NamespaceBinding binding, bool inherit);

    /// <summary>Removes the type annotation of this node and of its ancestors.</summary>
    void RemoveTypeAnnotation();

    /// <summary>A builder for making nodes to insert into this tree.</summary>
    Builder NewBuilder();
}
