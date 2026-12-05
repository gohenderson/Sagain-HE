// Ported from net/sf/saxon/om/AttributeMap.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Om;

/// <summary>
/// The attributes of an element: an immutable collection of <see cref="AttributeInfo"/>, in
/// document order. (Java <c>AttributeMap</c>.)
/// </summary>
/// <remarks>
/// .NET Framework has no default interface methods, so the Java's defaults are in
/// <see cref="AttributeMapDefaults"/>, which implementations call for the members they don't
/// do better themselves. <c>size()</c> is <see cref="IReadOnlyCollection{T}.Count"/>, and
/// <c>itemAt(index)</c> the indexer.
/// </remarks>
public interface IAttributeMap : IReadOnlyList<AttributeInfo>
{
    /// <summary>The attribute with a name, or null if there is none.</summary>
    AttributeInfo? Get(INodeName name);

    /// <summary>The attribute with a namespace URI and local part, or null if there is none.</summary>
    AttributeInfo? Get(NamespaceUri uri, string local);

    /// <summary>The attribute whose name has a fingerprint in a name pool, or null if there is none.</summary>
    AttributeInfo? GetByFingerprint(int fingerprint, NamePool namePool);

    /// <summary>The value of the attribute with a namespace URI and local part, or null if there is none.</summary>
    string? GetValue(NamespaceUri uri, string local);

    /// <summary>The value of the attribute in no namespace with a local part, or null if there is none.</summary>
    string? GetValue(string local);

    /// <summary>A new map with an attribute added, or replacing the one of the same name.</summary>
    IAttributeMap Put(AttributeInfo att);

    /// <summary>A map without the attribute of a name: a new one, or this map (or an equivalent) if there is none.</summary>
    IAttributeMap Remove(INodeName name);

    /// <summary>
    /// Checks the map is consistent: implementations may check for duplicates, for valid names,
    /// for misuse of the xml and xmlns namespaces, and that attributes in a namespace have a
    /// prefix. The default does nothing.
    /// </summary>
    /// <exception cref="InvalidOperationException">The map isn't valid.</exception>
    void Verify();

    /// <summary>A new map with a function applied to every attribute.</summary>
    IAttributeMap Apply(Func<AttributeInfo, AttributeInfo> mapper);

    /// <summary>
    /// The attributes as a list, in the same order as enumeration and the indexer. Changing the
    /// list doesn't change the map.
    /// </summary>
    List<AttributeInfo> AsList();
}
