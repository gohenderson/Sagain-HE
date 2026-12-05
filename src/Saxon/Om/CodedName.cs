// Ported from net/sf/saxon/om/CodedName.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Om;

/// <summary>
/// A node name held as a fingerprint, a prefix and the <see cref="NamePool"/> the fingerprint
/// comes from.
/// </summary>
public class CodedName : INodeName, IEquatable<INodeName>
{
    private readonly int _fingerprint;
    private readonly string _prefix;
    private readonly NamePool _pool;

    /// <summary>A name from a fingerprint, a prefix ("" for none) and the pool that allocated the fingerprint.</summary>
    public CodedName(int fingerprint, string prefix, NamePool pool)
    {
        _fingerprint = fingerprint;
        _prefix = prefix ?? throw new ArgumentNullException(nameof(prefix));
        _pool = pool ?? throw new ArgumentNullException(nameof(pool));
    }

    /// <inheritdoc/>
    public string Prefix => _prefix;

    /// <inheritdoc/>
    public NamespaceUri NamespaceUri => _pool.GetUri(_fingerprint);

    /// <inheritdoc/>
    public string Uri => NamespaceUri.ToString();

    /// <inheritdoc/>
    public string LocalPart => _pool.GetLocalName(_fingerprint);

    /// <inheritdoc/>
    public string DisplayName => _prefix.Length == 0 ? LocalPart : _prefix + ":" + LocalPart;

    /// <inheritdoc/>
    public StructuredQName StructuredQName
    {
        get
        {
            var qn = _pool.GetUnprefixedQName(_fingerprint)!;
            return _prefix.Length == 0 ? qn : new StructuredQName(_prefix, qn.NamespaceUri, qn.LocalPart);
        }
    }

    /// <inheritdoc/>
    public bool HasUri(NamespaceUri ns) => _pool.GetStructuredQName(_fingerprint)!.HasUri(ns);

    /// <inheritdoc/>
    public NamespaceBinding NamespaceBinding => new(_prefix, _pool.GetUri(_fingerprint));

    /// <summary>Always true.</summary>
    public bool HasFingerprint => true;

    /// <inheritdoc/>
    public int Fingerprint => _fingerprint;

    /// <summary>The fingerprint this name already has (the pool isn't used).</summary>
    public int ObtainFingerprint(NamePool namePool) => _fingerprint;

    /// <summary>A hash code from the namespace URI and local part, as every node name has.</summary>
    public override int GetHashCode() => StructuredQName.ComputeHashCode(NamespaceUri, LocalPart);

    /// <summary>
    /// Whether another node name is the same name: by fingerprint if it has one, otherwise by
    /// local part and namespace URI.
    /// </summary>
    public override bool Equals(object? obj) => Equals(obj as INodeName);

    /// <summary>
    /// Whether another node name is the same name: by fingerprint if it has one, otherwise by
    /// local part and namespace URI.
    /// </summary>
    public bool Equals(INodeName? other)
    {
        if (other is null)
        {
            return false;
        }
        if (other.HasFingerprint)
        {
            return _fingerprint == other.Fingerprint;
        }
        return other.LocalPart == LocalPart && other.HasUri(NamespaceUri);
    }

    /// <summary>Whether another node name is equal to this one and has the same prefix.</summary>
    public bool IsIdentical(IIdentityComparable other) =>
        other is INodeName n && Equals(n) && _prefix == n.Prefix;

    /// <inheritdoc/>
    public int IdentityHashCode() => GetHashCode() ^ Str.StringTool.JavaHashCode(_prefix);

    /// <summary>The display name.</summary>
    public override string ToString() => DisplayName;
}
