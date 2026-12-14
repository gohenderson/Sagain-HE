// Ported from net/sf/saxon/tree/linked/AttributeMapWithIdentity.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;
using Saxon.Om;
using Saxon.Tree.Iter;

namespace Saxon.Tree.Linked;

/// <summary>
/// The attributes of a linked-tree element that has been changed in place: deleting an
/// attribute leaves a <see cref="DeletedAttributeInfo"/> in its slot, so that the other
/// attributes keep their positions, and with them the identity of their
/// <see cref="AttributeImpl"/> nodes. (Java <c>AttributeMapWithIdentity</c>.)
/// </summary>
/// <remarks>
/// As in the Java, <see cref="Count"/>, enumeration and the lookups by name skip deleted
/// attributes, while the indexer (Java <c>itemAt</c>) and <see cref="GetByFingerprint"/> see
/// every slot.
/// </remarks>
internal class AttributeMapWithIdentity : IAttributeMap
{
    private readonly List<AttributeInfo> _attributes;

    internal AttributeMapWithIdentity(List<AttributeInfo> attributes)
    {
        _attributes = attributes;
    }

    /// <summary>The number of attributes, not counting deleted ones.</summary>
    public int Count
    {
        get
        {
            var count = 0;
            foreach (var att in _attributes)
            {
                if (att is not DeletedAttributeInfo)
                {
                    count++;
                }
            }
            return count;
        }
    }

    /// <summary>The attributes, as nodes of an element, skipping deleted ones.</summary>
    /// <param name="owner">The element.</param>
    public ISequenceIterator IterateAttributes(ElementImpl owner)
    {
        var list = new List<INodeInfo>(_attributes.Count);
        for (var i = 0; i < _attributes.Count; i++)
        {
            var att = _attributes[i];
            if (att is not DeletedAttributeInfo)
            {
                list.Add(new AttributeImpl(owner, i));
            }
        }
        return new ListIterator<INodeInfo>(list);
    }

    /// <summary>The attribute with a name, or null.</summary>
    /// <param name="name">The name.</param>
    public AttributeInfo? Get(INodeName name)
    {
        foreach (var info in _attributes)
        {
            if (info.NodeName.Equals(name) && info is not DeletedAttributeInfo)
            {
                return info;
            }
        }
        return null;
    }

    /// <summary>The attribute with a namespace and local name, or null.</summary>
    /// <param name="uri">The namespace.</param>
    /// <param name="local">The local name.</param>
    public AttributeInfo? Get(NamespaceUri uri, string local)
    {
        foreach (var info in _attributes)
        {
            var name = info.NodeName;
            if (name.LocalPart == local && name.HasUri(uri) && info is not DeletedAttributeInfo)
            {
                return info;
            }
        }
        return null;
    }

    /// <summary>A copy with the attribute at a position replaced (or, at the end, added).</summary>
    /// <param name="index">The position.</param>
    /// <param name="info">The attribute.</param>
    public AttributeMapWithIdentity Set(int index, AttributeInfo info)
    {
        var newList = new List<AttributeInfo>(_attributes);
        if (index >= 0 && index < _attributes.Count)
        {
            newList[index] = info;
        }
        else if (index == _attributes.Count)
        {
            newList.Add(info);
        }
        return new AttributeMapWithIdentity(newList);
    }

    /// <summary>A copy with an attribute added at the end.</summary>
    /// <param name="info">The attribute.</param>
    public AttributeMapWithIdentity Add(AttributeInfo info)
    {
        var newList = new List<AttributeInfo>(_attributes) { info };
        return new AttributeMapWithIdentity(newList);
    }

    /// <summary>A copy with the attribute at a position marked deleted.</summary>
    /// <param name="index">The position.</param>
    public AttributeMapWithIdentity Remove(int index)
    {
        var newList = new List<AttributeInfo>(_attributes);
        if (index >= 0 && index < _attributes.Count)
        {
            var del = new DeletedAttributeInfo(_attributes[index]);
            newList[index] = del;
        }
        return new AttributeMapWithIdentity(newList);
    }

    /// <summary>The attribute whose name has a fingerprint, or null (deleted ones included).</summary>
    /// <param name="fingerprint">The fingerprint.</param>
    /// <param name="namePool">The name pool.</param>
    public AttributeInfo? GetByFingerprint(int fingerprint, NamePool namePool)
    {
        foreach (var info in _attributes)
        {
            var name = info.NodeName;
            if (name.ObtainFingerprint(namePool) == fingerprint)
            {
                return info;
            }
        }
        return null;
    }

    /// <summary>The attribute in a slot, deleted or not (Java <c>itemAt</c>).</summary>
    /// <param name="index">The position.</param>
    public AttributeInfo this[int index] => _attributes[index];

    /// <inheritdoc/>
    public string? GetValue(NamespaceUri uri, string local) => AttributeMapDefaults.GetValue(this, uri, local);

    /// <inheritdoc/>
    public string? GetValue(string local) => AttributeMapDefaults.GetValue(this, local);

    /// <inheritdoc/>
    public IAttributeMap Put(AttributeInfo att) => AttributeMapDefaults.Put(this, att);

    /// <inheritdoc/>
    public IAttributeMap Remove(INodeName name) => AttributeMapDefaults.Remove(this, name);

    /// <inheritdoc/>
    public void Verify()
    {
    }

    /// <inheritdoc/>
    public IAttributeMap Apply(Func<AttributeInfo, AttributeInfo> mapper) => AttributeMapDefaults.Apply(this, mapper);

    /// <summary>The attributes, skipping deleted ones.</summary>
    public List<AttributeInfo> AsList()
    {
        var list = new List<AttributeInfo>();
        foreach (var info in _attributes)
        {
            if (info is not DeletedAttributeInfo)
            {
                list.Add(info);
            }
        }
        return list;
    }

    /// <summary>The attributes, skipping deleted ones.</summary>
    public IEnumerator<AttributeInfo> GetEnumerator()
    {
        foreach (var att in _attributes)
        {
            if (att is not DeletedAttributeInfo)
            {
                yield return att;
            }
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
