// Ported from net/sf/saxon/om/NameOfNode.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Str;
using Saxon.Tree.Wrapper;

namespace Saxon.Om;

/// <summary>
/// A node's name as an <see cref="INodeName"/>, read from the node when asked rather than
/// copied. (Java <c>NameOfNode</c>.)
/// </summary>
/// <remarks>
/// Not ported yet: <see cref="MakeName"/>'s special cases for mutable nodes (it copies their
/// name, which may change) and virtual nodes (it reads the underlying node); they come with
/// those tree models.
/// </remarks>
internal sealed class NameOfNode : INodeName, IEquatable<INodeName>
{
    private readonly INodeInfo _node;

    private NameOfNode(INodeInfo node)
    {
        _node = node;
    }

    /// <summary>The name of <paramref name="node"/>: a <see cref="NameOfNode"/>, unless the node is
    /// mutable, in which case an immutable copy of its name is returned.</summary>
    /// <param name="node">The node.</param>
    public static INodeName MakeName(INodeInfo node) => node switch
    {
        null => throw new ArgumentNullException(nameof(node)),
        IMutableNodeInfo => new FingerprintedQName(node.QName),
        AbstractVirtualNode virtualNode => new NameOfNode(virtualNode.UnderlyingNode),
        _ => new NameOfNode(node),
    };

    /// <inheritdoc/>
    public string Prefix => _node.Prefix;

    /// <inheritdoc/>
    public NamespaceUri NamespaceUri => _node.NamespaceUri;

    /// <inheritdoc/>
    public string Uri => NamespaceUri.ToString();

    /// <inheritdoc/>
    public string LocalPart => _node.LocalPart;

    /// <inheritdoc/>
    public string DisplayName => _node.DisplayName;

    /// <inheritdoc/>
    public StructuredQName StructuredQName => new(Prefix, NamespaceUri, LocalPart);

    /// <inheritdoc/>
    public bool HasUri(NamespaceUri ns) =>
        _node is Tree.Tiny.TinyNodeImpl tiny
            ? tiny.HasUri(ns) // fast path (avoids object allocation)
            : _node.NamespaceUri.Equals(ns);

    /// <inheritdoc/>
    public NamespaceBinding NamespaceBinding => new(Prefix, NamespaceUri);

    /// <inheritdoc/>
    public bool HasFingerprint => _node.HasFingerprint;

    /// <inheritdoc/>
    public int Fingerprint => HasFingerprint ? _node.Fingerprint : -1;

    /// <inheritdoc/>
    public int ObtainFingerprint(NamePool namePool) =>
        _node.HasFingerprint
            ? _node.Fingerprint
            : (namePool ?? throw new ArgumentNullException(nameof(namePool))).AllocateFingerprint(_node.NamespaceUri, _node.LocalPart);

    /// <summary>The hash code every node name has for this name (<see cref="StructuredQName.ComputeHashCode"/>).</summary>
    public override int GetHashCode() => StructuredQName.ComputeHashCode(NamespaceUri, LocalPart);

    /// <summary>Whether <paramref name="obj"/> is a node name equal to this one.</summary>
    public override bool Equals(object? obj) => Equals(obj as INodeName);

    /// <summary>
    /// Whether <paramref name="other"/> is the same name: the same fingerprint if both have
    /// one, otherwise the same local part and namespace.
    /// </summary>
    public bool Equals(INodeName? other)
    {
        if (other is null)
        {
            return false;
        }
        if (_node.HasFingerprint && other.HasFingerprint)
        {
            return _node.Fingerprint == other.Fingerprint;
        }
        return other.LocalPart == _node.LocalPart && other.HasUri(_node.NamespaceUri);
    }

    /// <summary>Whether <paramref name="other"/> is an equal node name with the same prefix.</summary>
    public bool IsIdentical(IIdentityComparable other) =>
        other is INodeName n && Equals(n) && Prefix == n.Prefix;

    /// <summary>A hash code that also depends on the prefix.</summary>
    public int IdentityHashCode() => GetHashCode() ^ StringTool.JavaHashCode(Prefix);
}
