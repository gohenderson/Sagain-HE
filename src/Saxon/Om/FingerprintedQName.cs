// Ported from net/sf/saxon/om/FingerprintedQName.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Om;

/// <summary>
/// A node name held as a <see cref="Om.StructuredQName"/>, with a fingerprint when one is
/// known.
/// </summary>
/// <remarks>
/// Two names are equal if both have fingerprints and they're the same, otherwise if their
/// local parts and namespace URIs are. (The Java compares fingerprints even if they come from
/// different name pools, and so does the port.)
/// </remarks>
public class FingerprintedQName : INodeName, IEquatable<INodeName>
{
    private readonly StructuredQName _qName;
    private int _fingerprint = -1;

    /// <summary>A name from a prefix, namespace and local part, with no fingerprint yet.</summary>
    public FingerprintedQName(string prefix, NamespaceUri uri, string localName)
    {
        _qName = new StructuredQName(prefix, uri, localName);
    }

    /// <summary>A name from a prefix, namespace and local part, with a known fingerprint.</summary>
    public FingerprintedQName(string prefix, NamespaceUri uri, string localName, int fingerprint)
    {
        _qName = new StructuredQName(prefix, uri, localName);
        _fingerprint = fingerprint;
    }

    /// <summary>A name from a prefix, namespace and local part, allocating its fingerprint from a pool.</summary>
    public FingerprintedQName(string prefix, NamespaceUri uri, string localName, NamePool pool)
    {
        if (pool is null)
        {
            throw new ArgumentNullException(nameof(pool));
        }
        _qName = new StructuredQName(prefix, uri, localName);
        _fingerprint = pool.AllocateFingerprint(uri, localName);
    }

    /// <summary>A name from a <see cref="Om.StructuredQName"/>, with no fingerprint yet.</summary>
    public FingerprintedQName(StructuredQName qName)
    {
        _qName = qName ?? throw new ArgumentNullException(nameof(qName));
    }

    /// <summary>A name from a <see cref="Om.StructuredQName"/>, with a known fingerprint.</summary>
    public FingerprintedQName(StructuredQName qName, int fingerprint)
        : this(qName)
    {
        _fingerprint = fingerprint;
    }

    /// <summary>A name from a <see cref="Om.StructuredQName"/>, allocating its fingerprint from a pool.</summary>
    public FingerprintedQName(StructuredQName qName, NamePool pool)
        : this(qName)
    {
        if (pool is null)
        {
            throw new ArgumentNullException(nameof(pool));
        }
        _fingerprint = pool.AllocateFingerprint(qName.NamespaceUri, qName.LocalPart);
    }

    /// <summary>
    /// A name from Clark notation, <c>{uri}local</c> or <c>local</c>. The prefix is "".
    /// </summary>
    /// <exception cref="ArgumentException">There is no closing brace.</exception>
    public static FingerprintedQName FromClarkName(string expandedName)
    {
        if (expandedName is null)
        {
            throw new ArgumentNullException(nameof(expandedName));
        }
        string ns;
        string localName;
        if (expandedName[0] == '{')
        {
            var closeBrace = expandedName.IndexOf('}');
            if (closeBrace < 0)
            {
                throw new ArgumentException("No closing '}' in Clark name");
            }
            ns = expandedName.Substring(1, closeBrace - 1);
            localName = expandedName.Substring(closeBrace + 1);
        }
        else
        {
            ns = string.Empty;
            localName = expandedName;
        }
        return new FingerprintedQName(string.Empty, NamespaceUri.Of(ns), localName);
    }

    /// <summary>
    /// A name from an EQName, <c>Q{uri}local</c>, or a plain local name in no namespace. The
    /// prefix is "".
    /// </summary>
    /// <exception cref="ArgumentException">There is no closing brace.</exception>
    public static FingerprintedQName FromEQName(string expandedName)
    {
        if (expandedName is null)
        {
            throw new ArgumentNullException(nameof(expandedName));
        }
        string ns;
        string localName;
        if (expandedName.StartsWith("Q{", StringComparison.Ordinal))
        {
            var closeBrace = expandedName.IndexOf('}', 2);
            if (closeBrace < 0)
            {
                throw new ArgumentException("No closing '}' in EQName");
            }
            ns = expandedName.Substring(2, closeBrace - 2);
            localName = expandedName.Substring(closeBrace + 1);
        }
        else
        {
            ns = string.Empty;
            localName = expandedName;
        }
        return new FingerprintedQName(string.Empty, NamespaceUri.Of(ns), localName);
    }

    /// <inheritdoc/>
    public bool HasFingerprint => _fingerprint != -1;

    /// <inheritdoc/>
    public int Fingerprint => _fingerprint;

    /// <inheritdoc/>
    public int ObtainFingerprint(NamePool namePool)
    {
        if (namePool is null)
        {
            throw new ArgumentNullException(nameof(namePool));
        }
        if (_fingerprint == -1)
        {
            _fingerprint = namePool.AllocateFingerprint(NamespaceUri, LocalPart);
        }
        return _fingerprint;
    }

    /// <inheritdoc/>
    public string DisplayName => _qName.DisplayName;

    /// <inheritdoc/>
    public string Prefix => _qName.Prefix;

    /// <inheritdoc/>
    public NamespaceUri NamespaceUri => _qName.NamespaceUri;

    /// <inheritdoc/>
    public string Uri => _qName.Uri;

    /// <inheritdoc/>
    public string LocalPart => _qName.LocalPart;

    /// <inheritdoc/>
    public StructuredQName StructuredQName => _qName;

    /// <inheritdoc/>
    public bool HasUri(NamespaceUri ns) => _qName.HasUri(ns);

    /// <inheritdoc/>
    public NamespaceBinding NamespaceBinding => _qName.NamespaceBinding;

    /// <summary>Always 0, as in the Java (a valid, if weak, identity hash code).</summary>
    public int IdentityHashCode() => 0;

    /// <summary>Whether another node name is the same name (see the class remarks).</summary>
    public override bool Equals(object? obj) => Equals(obj as INodeName);

    /// <summary>Whether another node name is the same name (see the class remarks).</summary>
    public bool Equals(INodeName? other)
    {
        if (other is null)
        {
            return false;
        }
        if (_fingerprint != -1 && other.HasFingerprint)
        {
            return _fingerprint == other.Fingerprint;
        }
        return LocalPart == other.LocalPart && HasUri(other.NamespaceUri);
    }

    /// <summary>A hash code from the namespace URI and local part, as every node name has.</summary>
    public override int GetHashCode() => _qName.GetHashCode();

    /// <summary>Whether another node name is equal to this one and has the same prefix.</summary>
    public bool IsIdentical(IIdentityComparable other) =>
        other is INodeName n && Equals(n) && Prefix == n.Prefix;

    /// <summary>The display name.</summary>
    public override string ToString() => _qName.DisplayName;
}
