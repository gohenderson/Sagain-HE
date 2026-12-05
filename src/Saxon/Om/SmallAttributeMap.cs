// Ported from net/sf/saxon/om/SmallAttributeMap.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;

namespace Saxon.Om;

/// <summary>
/// The attributes of an element with a few (up to <see cref="Limit"/>), held in a list and
/// searched in order.
/// </summary>
/// <remarks>
/// As in the Java, names aren't checked for duplicates. <see cref="AsList"/> returns a copy;
/// the Java hands out its own list, against the interface's contract that changing the list
/// doesn't change the map.
/// </remarks>
public class SmallAttributeMap : IAttributeMap
{
    /// <summary>The most attributes a small map is used for. (Java <c>LIMIT</c>.)</summary>
    public const int Limit = 8;

    private readonly List<AttributeInfo> _attributes;

    /// <summary>A map of attributes, in order (they're copied).</summary>
    public SmallAttributeMap(IEnumerable<AttributeInfo> attributes)
    {
        _attributes = new List<AttributeInfo>(attributes ?? throw new ArgumentNullException(nameof(attributes)));
    }

    /// <inheritdoc/>
    public int Count => _attributes.Count;

    /// <inheritdoc/>
    public AttributeInfo this[int index] => _attributes[index];

    /// <inheritdoc/>
    public AttributeInfo? Get(INodeName name)
    {
        foreach (var info in _attributes)
        {
            if (info.NodeName.Equals(name))
            {
                return info;
            }
        }
        return null;
    }

    /// <inheritdoc/>
    public AttributeInfo? Get(NamespaceUri uri, string local)
    {
        foreach (var info in _attributes)
        {
            var name = info.NodeName;
            if (name.LocalPart == local && name.HasUri(uri))
            {
                return info;
            }
        }
        return null;
    }

    /// <inheritdoc/>
    public AttributeInfo? GetByFingerprint(int fingerprint, NamePool namePool)
    {
        foreach (var info in _attributes)
        {
            if (info.NodeName.ObtainFingerprint(namePool) == fingerprint)
            {
                return info;
            }
        }
        return null;
    }

    /// <inheritdoc/>
    public string? GetValue(NamespaceUri uri, string local) => AttributeMapDefaults.GetValue(this, uri, local);

    /// <inheritdoc/>
    public string? GetValue(string local) => AttributeMapDefaults.GetValue(this, local);

    /// <inheritdoc/>
    public IAttributeMap Put(AttributeInfo att) => AttributeMapDefaults.Put(this, att);

    /// <inheritdoc/>
    public IAttributeMap Remove(INodeName name) => AttributeMapDefaults.Remove(this, name);

    /// <summary>Does nothing.</summary>
    public void Verify()
    {
    }

    /// <inheritdoc/>
    public IAttributeMap Apply(Func<AttributeInfo, AttributeInfo> mapper) => AttributeMapDefaults.Apply(this, mapper);

    /// <summary>A copy of the list of attributes.</summary>
    public List<AttributeInfo> AsList() => new(_attributes);

    /// <inheritdoc/>
    public IEnumerator<AttributeInfo> GetEnumerator() => _attributes.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
