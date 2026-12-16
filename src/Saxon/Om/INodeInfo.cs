// Ported from net/sf/saxon/om/NodeInfo.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Pattern.NodeTest;
using Sagain.Type;

namespace Sagain.Om;

/// <summary>
/// A node in an XML tree, as XPath's data model sees it: a document, element, attribute, text
/// node, comment, processing instruction or namespace node. Every tree model (the tiny tree,
/// the linked tree, wrappers round other models) implements it. (Java <c>NodeInfo</c>.)
/// </summary>
/// <remarks>
/// <para>
/// Two objects that stand for the same node must be equal: implementations override
/// <see cref="object.Equals(object)"/> and <see cref="object.GetHashCode"/> (the Java declares
/// them abstract), because a tree may make a new object each time it's asked for a node. The
/// Java's <c>isSameNodeInfo</c>, which only calls <c>equals</c>, isn't ported.
/// </para>
/// <para>
/// .NET Framework has no default interface methods, so the Java's defaults are in
/// <see cref="NodeInfoDefaults"/> (and <see cref="GNodeDefaults"/> and
/// <see cref="ItemDefaults"/>), which implementations call.
/// </para>
/// <para>
/// The Java's <c>NodeInfo</c> is also an <c>ActiveSource</c>; here <c>deliver</c> and
/// <c>asActiveSource</c> are <see cref="NodeInfoDefaults.Deliver"/> and
/// <see cref="NodeInfoDefaults.AsActiveSource"/>, and <see cref="Event.Sender"/> sends a node
/// given as a <see cref="NodeSource"/>. <c>setSystemId</c> is the setter of
/// <see cref="SystemId"/>.
/// </para>
/// </remarks>
internal interface INodeInfo : IGNode, ILocation
{
    /// <summary>The tree this node is in, which knows things about the whole document.</summary>
    ITreeInfo TreeInfo { get; }

    /// <summary>The configuration the tree belongs to (default: the tree's).</summary>
    Configuration Configuration { get; }

    /// <summary>
    /// The system identifier: the URI of the entity (or document) the node came from, or null
    /// if it isn't known. Unlike <see cref="BaseUri"/>, <c>xml:base</c> doesn't change it.
    /// Setting it is meaningful only for a root node; other nodes may ignore it.
    /// </summary>
    new string? SystemId { get; set; }

    /// <summary>
    /// The base URI, as XPath's <c>base-uri()</c> gives it (taking <c>xml:base</c> into
    /// account), or null if there's none (as for a namespace node).
    /// </summary>
    string? BaseUri { get; }

    /// <summary>
    /// Whether the node has a name and that name is known by its fingerprint in the
    /// configuration's name pool, so <see cref="Fingerprint"/> can be used.
    /// </summary>
    bool HasFingerprint { get; }

    /// <summary>
    /// The fingerprint of the node's name, when <see cref="HasFingerprint"/> is true; otherwise
    /// -1 or an exception, depending on the implementation.
    /// </summary>
    int Fingerprint { get; }

    /// <summary>The node's name as a QName (default: from <see cref="Prefix"/>, <see cref="NamespaceUri"/> and <see cref="LocalPart"/>).</summary>
    StructuredQName QName { get; }

    /// <summary>The local part of the name, or "" for a node with no name.</summary>
    string LocalPart { get; }

    /// <summary>The namespace of the name: <see cref="NamespaceUri.Null"/> for none, or for a node with no name.</summary>
    NamespaceUri NamespaceUri { get; }

    /// <summary>The namespace of the name as a string, "" for none (Java <c>getURI()</c>).</summary>
    string Uri { get; }

    /// <summary>The name as a lexical QName, <c>prefix:local</c> or <c>local</c>; "" for a node with no name.</summary>
    string DisplayName { get; }

    /// <summary>The prefix of the name, "" if it has none.</summary>
    string Prefix { get; }

    /// <summary>
    /// The type annotation: by default xs:untyped for documents and elements, xs:untypedAtomic
    /// for attributes, and null for other kinds.
    /// </summary>
    ISchemaType? SchemaType { get; }

    /// <summary>
    /// The value of an attribute of this element, or null if it hasn't got one (or isn't an
    /// element).
    /// </summary>
    /// <param name="uri">The attribute's namespace (<see cref="NamespaceUri.Null"/> for none).</param>
    /// <param name="local">The attribute's local name.</param>
    string? GetAttributeValue(NamespaceUri uri, string local);

    /// <summary>The root of the tree: the node with no parent above this one.</summary>
    INodeInfo Root { get; }

    /// <summary>The children, for <c>foreach</c> (default: the child axis).</summary>
    IEnumerable<INodeInfo> Children();

    /// <summary>The children that satisfy a predicate, for <c>foreach</c>.</summary>
    /// <param name="filter">The condition.</param>
    IEnumerable<INodeInfo> Children(INodePredicate filter);

    /// <summary>
    /// An element's attributes as an attribute map (default: built from the attribute axis);
    /// empty for other kinds of node.
    /// </summary>
    IAttributeMap Attributes();

    /// <summary>
    /// The namespace bindings declared on this element (not those inherited), or null if it
    /// isn't an element. <paramref name="buffer"/> may be used for the result if it's big
    /// enough, in which case a binding of null marks the end.
    /// </summary>
    /// <param name="buffer">An array to reuse, or null.</param>
    NamespaceBinding[]? GetDeclaredNamespaces(NamespaceBinding[]? buffer);

    /// <summary>All the namespace bindings in scope for this element, or null if it isn't an element.</summary>
    NamespaceMap? AllNamespaces { get; }

    /// <summary>Whether this node has the is-id property (default: false).</summary>
    bool IsId { get; }

    /// <summary>Whether this node has the is-idrefs property (default: false).</summary>
    bool IsIdref { get; }

    /// <summary>Whether this node has the nilled property (default: false).</summary>
    bool IsNilled { get; }

    /// <summary>Whether this is a streamed node (default: false; streaming needs Saxon-EE).</summary>
    bool IsStreamed { get; }

    /// <summary>
    /// Copies this node and its subtree to a receiver, as tree events (default:
    /// <see cref="NodeInfoDefaults.Copy"/>).
    /// </summary>
    /// <param name="receiver">The receiver.</param>
    /// <param name="copyOptions">What to copy, as <see cref="CopyOptions"/> flags.</param>
    /// <param name="location">The location to give the copied nodes.</param>
    /// <exception cref="ArgumentException">This node is an attribute or namespace node, which can't be copied on its own.</exception>
    void Copy(Event.IReceiver receiver, int copyOptions, ILocation location);
}
