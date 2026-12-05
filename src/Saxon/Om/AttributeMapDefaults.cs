// Ported from net/sf/saxon/om/AttributeMap.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Om;

/// <summary>
/// The default implementations of the Java <c>AttributeMap</c> interface's methods, for
/// implementations of <see cref="IAttributeMap"/> to call (.NET Framework has no default
/// interface methods).
/// </summary>
public static class AttributeMapDefaults
{
    /// <summary>The attribute with a name, by searching in order.</summary>
    public static AttributeInfo? Get(IAttributeMap map, INodeName name)
    {
        foreach (var att in Check(map))
        {
            if (att.NodeName.Equals(name))
            {
                return att;
            }
        }
        return null;
    }

    /// <summary>The attribute with a namespace URI and local part, by searching in order.</summary>
    public static AttributeInfo? Get(IAttributeMap map, NamespaceUri uri, string local)
    {
        foreach (var att in Check(map))
        {
            var attName = att.NodeName;
            if (attName.LocalPart == local && attName.HasUri(uri))
            {
                return att;
            }
        }
        return null;
    }

    /// <summary>The attribute whose name has a fingerprint, by searching in order (fingerprints are allocated as needed).</summary>
    public static AttributeInfo? GetByFingerprint(IAttributeMap map, int fingerprint, NamePool namePool)
    {
        foreach (var att in Check(map))
        {
            if (att.NodeName.ObtainFingerprint(namePool) == fingerprint)
            {
                return att;
            }
        }
        return null;
    }

    /// <summary>The value of the attribute with a namespace URI and local part, by <see cref="IAttributeMap.Get(NamespaceUri, string)"/>.</summary>
    public static string? GetValue(IAttributeMap map, NamespaceUri uri, string local) => Check(map).Get(uri, local)?.Value;

    /// <summary>The value of the attribute in no namespace with a local part, by <see cref="IAttributeMap.Get(NamespaceUri, string)"/>.</summary>
    public static string? GetValue(IAttributeMap map, string local) => Check(map).Get(NamespaceUri.Null, local)?.Value;

    /// <summary>A new map with the other attributes in order, then the new one.</summary>
    public static IAttributeMap Put(IAttributeMap map, AttributeInfo att)
    {
        if (att is null)
        {
            throw new ArgumentNullException(nameof(att));
        }
        var list = new List<AttributeInfo>(Check(map).Count + 1);
        foreach (var a in map)
        {
            if (!a.NodeName.Equals(att.NodeName))
            {
                list.Add(a);
            }
        }
        list.Add(att);
        return SequenceTool.AttributeMapFromList(list);
    }

    /// <summary>A new map with the attributes not of a name.</summary>
    public static IAttributeMap Remove(IAttributeMap map, INodeName name)
    {
        var list = new List<AttributeInfo>(Check(map).Count);
        foreach (var a in map)
        {
            if (!a.NodeName.Equals(name))
            {
                list.Add(a);
            }
        }
        return SequenceTool.AttributeMapFromList(list);
    }

    /// <summary>A new map of the attributes with a function applied to each.</summary>
    public static IAttributeMap Apply(IAttributeMap map, Func<AttributeInfo, AttributeInfo> mapper)
    {
        if (mapper is null)
        {
            throw new ArgumentNullException(nameof(mapper));
        }
        var list = new List<AttributeInfo>(Check(map).Count);
        foreach (var a in map)
        {
            list.Add(mapper(a));
        }
        return SequenceTool.AttributeMapFromList(list);
    }

    /// <summary>A new list of the attributes, in order.</summary>
    public static List<AttributeInfo> AsList(IAttributeMap map) => new(Check(map));

    /// <summary>The attribute at a position from 0, by way of <see cref="IAttributeMap.AsList"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no attribute there.</exception>
    public static AttributeInfo ItemAt(IAttributeMap map, int index) => Check(map).AsList()[index];

    private static IAttributeMap Check(IAttributeMap map) => map ?? throw new ArgumentNullException(nameof(map));
}
