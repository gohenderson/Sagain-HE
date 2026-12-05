// Ported from net/sf/saxon/om/NoNamespaceName.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Om;

/// <summary>A node name in no namespace: the common case.</summary>
public sealed class NoNamespaceName : INodeName, IEquatable<INodeName>
{
    private readonly string _localName;
    private int _nameCode = -1;

    /// <summary>A name with a local part and no fingerprint yet.</summary>
    public NoNamespaceName(string localName)
    {
        _localName = localName ?? throw new ArgumentNullException(nameof(localName));
    }

    /// <summary>A name with a local part and a known name code (or -1).</summary>
    public NoNamespaceName(string localName, int nameCode)
        : this(localName)
    {
        _nameCode = nameCode;
    }

    /// <inheritdoc/>
    public string Prefix => string.Empty;

    /// <inheritdoc/>
    public NamespaceUri NamespaceUri => NamespaceUri.Null;

    /// <inheritdoc/>
    public string Uri => string.Empty;

    /// <inheritdoc/>
    public string LocalPart => _localName;

    /// <inheritdoc/>
    public string DisplayName => _localName;

    /// <inheritdoc/>
    public StructuredQName StructuredQName => new(string.Empty, NamespaceUri.Null, _localName);

    /// <inheritdoc/>
    public bool HasUri(NamespaceUri ns) => (ns ?? throw new ArgumentNullException(nameof(ns))).IsEmpty;

    /// <inheritdoc/>
    public NamespaceBinding NamespaceBinding => NamespaceBinding.DefaultUndeclaration;

    /// <inheritdoc/>
    public bool HasFingerprint => _nameCode != -1;

    /// <summary>
    /// The fingerprint: the name code's low 20 bits. As in the Java, a name with no name code
    /// gives <see cref="NamePool.FpMask"/> here, not -1; check <see cref="HasFingerprint"/> first.
    /// </summary>
    public int Fingerprint => _nameCode & NamePool.FpMask;

    /// <inheritdoc/>
    public int ObtainFingerprint(NamePool namePool)
    {
        if (namePool is null)
        {
            throw new ArgumentNullException(nameof(namePool));
        }
        if (_nameCode == -1)
        {
            return _nameCode = namePool.AllocateFingerprint(NamespaceUri.Null, _localName);
        }
        return _nameCode;
    }

    /// <summary>A hash code from the namespace URI and local part, as every node name has.</summary>
    public override int GetHashCode() => StructuredQName.ComputeHashCode(NamespaceUri.Null, _localName);

    /// <summary>Whether another node name has this local part and no namespace.</summary>
    public override bool Equals(object? obj) => Equals(obj as INodeName);

    /// <summary>Whether another node name has this local part and no namespace.</summary>
    public bool Equals(INodeName? other) =>
        other is not null && other.LocalPart == _localName && other.HasUri(NamespaceUri.Null);

    /// <summary>The local part.</summary>
    public override string ToString() => _localName;

    /// <summary>Whether another node name is equal to this one and also has no prefix.</summary>
    public bool IsIdentical(IIdentityComparable other) =>
        other is INodeName n && Equals(n) && n.Prefix.Length == 0;

    /// <inheritdoc/>
    public int IdentityHashCode() => GetHashCode() ^ Str.StringTool.JavaHashCode(Prefix);
}
