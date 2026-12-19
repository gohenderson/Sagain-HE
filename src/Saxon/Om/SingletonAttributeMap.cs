// Ported from net/sf/saxon/om/SingletonAttributeMap.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;
using Sagain.Api;
using Sagain.Type;

namespace Sagain.Om;

/// <summary>
/// The attributes of an element that has exactly one: the attribute is its own map.
/// </summary>
internal class SingletonAttributeMap : AttributeInfo, IAttributeMap
{
    private SingletonAttributeMap(INodeName nodeName, ISimpleType type, string value, ILocation location, int properties)
        : base(nodeName, type, value, location, properties)
    {
    }

    /// <summary>A map holding one attribute: the attribute itself if it's already one.</summary>
    public static SingletonAttributeMap Of(AttributeInfo att)
    {
        if (att is null)
        {
            throw new ArgumentNullException(nameof(att));
        }
        return att as SingletonAttributeMap
            ?? new SingletonAttributeMap(att.NodeName, att.Type, att.Value, att.Location, att.Properties);
    }

    /// <summary>Always 1.</summary>
    public int Count => 1;

    /// <summary>The attribute, for index 0.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The index isn't 0.</exception>
    public AttributeInfo this[int index] =>
        index == 0 ? this : throw new ArgumentOutOfRangeException(nameof(index), index + " of 1");

    /// <summary>The attribute if it has this name, otherwise null.</summary>
    public AttributeInfo? Get(INodeName name) =>
        (name ?? throw new ArgumentNullException(nameof(name))).Equals(NodeName) ? this : null;

    /// <summary>The attribute if it has this namespace URI and local part, otherwise null.</summary>
    public AttributeInfo? Get(NamespaceUri uri, string local) =>
        NodeName.LocalPart == local && NodeName.HasUri(uri) ? this : null;

    /// <summary>The attribute if its name has this fingerprint, otherwise null.</summary>
    public AttributeInfo? GetByFingerprint(int fingerprint, NamePool namePool) =>
        NodeName.ObtainFingerprint(namePool) == fingerprint ? this : null;

    /// <inheritdoc/>
    public string? GetValue(NamespaceUri uri, string local) => AttributeMapDefaults.GetValue(this, uri, local);

    /// <inheritdoc/>
    public string? GetValue(string local) => AttributeMapDefaults.GetValue(this, local);

    /// <summary>A map holding the new attribute instead, if it has the same name, otherwise both.</summary>
    public IAttributeMap Put(AttributeInfo att)
    {
        if (att is null)
        {
            throw new ArgumentNullException(nameof(att));
        }
        if (NodeName.Equals(att.NodeName))
        {
            return Of(att);
        }
        return new SmallAttributeMap([this, att]);
    }

    /// <summary>The empty map if the attribute has this name, otherwise this map.</summary>
    public IAttributeMap Remove(INodeName name) =>
        (name ?? throw new ArgumentNullException(nameof(name))).Equals(NodeName) ? EmptyAttributeMap.Instance : this;

    /// <summary>Does nothing.</summary>
    public void Verify()
    {
    }

    /// <summary>A map holding the attribute with the function applied.</summary>
    public IAttributeMap Apply(Func<AttributeInfo, AttributeInfo> mapper) =>
        Of((mapper ?? throw new ArgumentNullException(nameof(mapper)))(this));

    /// <summary>A new list holding the attribute.</summary>
    public List<AttributeInfo> AsList() => [this];

    /// <summary>Enumerates the attribute.</summary>
    public IEnumerator<AttributeInfo> GetEnumerator()
    {
        yield return this;
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
