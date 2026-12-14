// Ported from net/sf/saxon/om/EmptyAttributeMap.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;

namespace Saxon.Om;

/// <summary>The attributes of an element that has none. (A Java enum with one value.)</summary>
internal sealed class EmptyAttributeMap : IAttributeMap
{
    private EmptyAttributeMap()
    {
    }

    /// <summary>The only instance. (Java <c>INSTANCE</c> and <c>getInstance()</c>.)</summary>
    public static EmptyAttributeMap Instance { get; } = new();

    /// <summary>Always 0.</summary>
    public int Count => 0;

    /// <summary>Always throws: there are no attributes.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Always.</exception>
    public AttributeInfo this[int index] => throw new ArgumentOutOfRangeException(nameof(index));

    /// <summary>Always null.</summary>
    public AttributeInfo? Get(INodeName name) => null;

    /// <summary>Always null.</summary>
    public AttributeInfo? Get(NamespaceUri uri, string local) => null;

    /// <summary>Always null.</summary>
    public AttributeInfo? GetByFingerprint(int fingerprint, NamePool namePool) => null;

    /// <summary>Always null.</summary>
    public string? GetValue(NamespaceUri uri, string local) => null;

    /// <summary>Always null.</summary>
    public string? GetValue(string local) => null;

    /// <summary>A map holding just the attribute.</summary>
    public IAttributeMap Put(AttributeInfo att) => SingletonAttributeMap.Of(att);

    /// <summary>This map.</summary>
    public IAttributeMap Remove(INodeName name) => this;

    /// <summary>Does nothing.</summary>
    public void Verify()
    {
    }

    /// <summary>This map.</summary>
    public IAttributeMap Apply(Func<AttributeInfo, AttributeInfo> mapper) => this;

    /// <summary>A new empty list.</summary>
    public List<AttributeInfo> AsList() => new(0);

    /// <summary>Enumerates nothing.</summary>
    public IEnumerator<AttributeInfo> GetEnumerator() => ((IEnumerable<AttributeInfo>)Array.Empty<AttributeInfo>()).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
