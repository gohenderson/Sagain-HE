// Ported from net/sf/saxon/om/LargeAttributeMap.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;
using System.Text;

namespace Saxon.Om;

/// <summary>
/// The attributes of an element with many, held in order with an index by name.
/// </summary>
/// <remarks>
/// The Java uses a <c>LinkedHashMap</c> (a hash map that remembers insertion order); .NET
/// Framework has no generic equivalent, so the port keeps a list of the attributes and a
/// dictionary from each name to its position. The behaviour is the same: lookups by name are
/// hashed, enumeration is in order, and replacing an attribute keeps its position.
/// </remarks>
public class LargeAttributeMap : IAttributeMap
{
    private readonly List<AttributeInfo> _attributes;
    private readonly Dictionary<INodeName, int> _index;

    /// <summary>A map of attributes, in order.</summary>
    /// <exception cref="ArgumentException">Two attributes have the same name.</exception>
    public LargeAttributeMap(IEnumerable<AttributeInfo> atts)
    {
        if (atts is null)
        {
            throw new ArgumentNullException(nameof(atts));
        }
        _attributes = [];
        _index = [];
        foreach (var att in atts)
        {
            if (_index.ContainsKey(att.NodeName))
            {
                throw new ArgumentException("Attribute map contains duplicates");
            }
            _index.Add(att.NodeName, _attributes.Count);
            _attributes.Add(att);
        }
    }

    private LargeAttributeMap(List<AttributeInfo> attributes, Dictionary<INodeName, int> index)
    {
        _attributes = attributes;
        _index = index;
    }

    /// <inheritdoc/>
    public int Count => _attributes.Count;

    /// <inheritdoc/>
    public AttributeInfo this[int index] => _attributes[index];

    /// <inheritdoc/>
    public AttributeInfo? Get(INodeName name) =>
        _index.TryGetValue(name ?? throw new ArgumentNullException(nameof(name)), out var position) ? _attributes[position] : null;

    /// <inheritdoc/>
    public AttributeInfo? Get(NamespaceUri uri, string local) => Get(new FingerprintedQName(string.Empty, uri, local));

    /// <inheritdoc/>
    public AttributeInfo? GetByFingerprint(int fingerprint, NamePool namePool)
    {
        if (namePool is null)
        {
            throw new ArgumentNullException(nameof(namePool));
        }
        return Get(new FingerprintedQName(namePool.GetStructuredQName(fingerprint)!, fingerprint));
    }

    /// <inheritdoc/>
    public string? GetValue(NamespaceUri uri, string local) => AttributeMapDefaults.GetValue(this, uri, local);

    /// <inheritdoc/>
    public string? GetValue(string local) => AttributeMapDefaults.GetValue(this, local);

    /// <summary>
    /// A new map with the attribute added at the end, or replacing the one of the same name in
    /// its position. (The map is copied, as in the Java: this isn't expected to be done often.)
    /// </summary>
    public IAttributeMap Put(AttributeInfo att)
    {
        if (att is null)
        {
            throw new ArgumentNullException(nameof(att));
        }
        var attributes = new List<AttributeInfo>(_attributes);
        var index = new Dictionary<INodeName, int>(_index);
        if (index.TryGetValue(att.NodeName, out var position))
        {
            attributes[position] = att;
        }
        else
        {
            index.Add(att.NodeName, attributes.Count);
            attributes.Add(att);
        }
        return new LargeAttributeMap(attributes, index);
    }

    /// <summary>A new map without the attribute of a name, or this map if there is none.</summary>
    public IAttributeMap Remove(INodeName name)
    {
        if (!_index.TryGetValue(name ?? throw new ArgumentNullException(nameof(name)), out var position))
        {
            return this;
        }
        var attributes = new List<AttributeInfo>(_attributes);
        attributes.RemoveAt(position);
        return new LargeAttributeMap(attributes);
    }

    /// <summary>Does nothing.</summary>
    public void Verify()
    {
    }

    /// <inheritdoc/>
    public IAttributeMap Apply(Func<AttributeInfo, AttributeInfo> mapper) => AttributeMapDefaults.Apply(this, mapper);

    /// <summary>A new list of the attributes, in order.</summary>
    public List<AttributeInfo> AsList() => new(_attributes);

    /// <inheritdoc/>
    public IEnumerator<AttributeInfo> GetEnumerator() => _attributes.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>The attributes as <c>name="value"</c>, separated by spaces.</summary>
    public override string ToString()
    {
        var sb = new StringBuilder(256);
        foreach (var att in _attributes)
        {
            sb.Append(att.NodeName.DisplayName).Append("=\"").Append(att.Value).Append("\" ");
        }
        return sb.ToString().Trim();
    }
}
