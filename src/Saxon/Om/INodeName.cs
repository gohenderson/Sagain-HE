// Ported from net/sf/saxon/om/NodeName.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Om;

/// <summary>
/// The name of a node: any QName, but meant for element and attribute names. (Java
/// <c>NodeName</c>.)
/// </summary>
/// <remarks>
/// <para>
/// Any two node names are equal if and only if their local parts and namespace URIs are equal
/// by code point, whatever the implementation, and their hash codes are computed as
/// <see cref="StructuredQName.ComputeHashCode"/> does.
/// </para>
/// <para>
/// Node names carry element and attribute names along the push pipeline. A name may hold a
/// fingerprint from a <see cref="NamePool"/> when one is known, but needn't: names built by a
/// stylesheet and sent to a serializer usually have none. Hash codes can't use fingerprints,
/// which aren't always there, so a <see cref="StructuredQName"/> or a fingerprint makes a
/// better dictionary key than a node name.
/// </para>
/// <para>
/// .NET Framework has no default interface methods, so the Java's <c>getURI()</c> default is
/// written out in each implementation as <see cref="Uri"/>.
/// </para>
/// </remarks>
public interface INodeName : IIdentityComparable
{
    /// <summary>The prefix, or "" if the name has none.</summary>
    string Prefix { get; }

    /// <summary>The namespace URI, <see cref="NamespaceUri.Null"/> for a name in no namespace.</summary>
    NamespaceUri NamespaceUri { get; }

    /// <summary>The namespace URI as a string, "" for no namespace (Java <c>getURI()</c>).</summary>
    string Uri { get; }

    /// <summary>The local part.</summary>
    string LocalPart { get; }

    /// <summary>The name as a lexical QName, <c>prefix:local</c> or <c>local</c>.</summary>
    string DisplayName { get; }

    /// <summary>The name as a <see cref="Om.StructuredQName"/>.</summary>
    StructuredQName StructuredQName { get; }

    /// <summary>Whether the name is in a given namespace.</summary>
    bool HasUri(NamespaceUri ns);

    /// <summary>The binding of this name's prefix to its namespace URI.</summary>
    NamespaceBinding NamespaceBinding { get; }

    /// <summary>Whether the name has a known fingerprint, so <see cref="Fingerprint"/> isn't -1.</summary>
    bool HasFingerprint { get; }

    /// <summary>
    /// The fingerprint if it's known, otherwise -1 (but see <see cref="NoNamespaceName"/>). Getting
    /// it never allocates one.
    /// </summary>
    int Fingerprint { get; }

    /// <summary>The fingerprint, allocated from a name pool if the name hasn't got one yet.</summary>
    int ObtainFingerprint(NamePool namePool);
}
