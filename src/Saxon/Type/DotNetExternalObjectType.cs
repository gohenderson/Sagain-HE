// Ported from net/sf/saxon/type/JavaExternalObjectType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections.Concurrent;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Type;

/// <summary>
/// The external object type of a .NET type: it matches external objects whose object is of
/// that type, or a subtype. Its name is in the <c>clitype</c> namespace
/// (<c>Q{http://saxon.sf.net/clitype}System.String</c>), the full name of the .NET type with a
/// nested type's <c>+</c> written as <c>-</c>.
/// </summary>
/// <remarks>
/// The Java's <c>JavaExternalObjectType</c>, for Java classes in the <c>java-type</c>
/// namespace; Saxonica's .NET product names .NET types in the <c>clitype</c> namespace.
/// </remarks>
internal sealed class DotNetExternalObjectType : ExternalObjectType
{
    private static readonly ConcurrentDictionary<System.Type, DotNetExternalObjectType> Cache = new();

    private DotNetExternalObjectType(System.Type dotNetType)
    {
        DotNetType = dotNetType;
    }

    /// <summary>The .NET type.</summary>
    public System.Type DotNetType { get; }

    /// <summary>The external object type of a .NET type.</summary>
    /// <param name="dotNetType">The .NET type.</param>
    public static DotNetExternalObjectType Of(System.Type dotNetType) =>
        Cache.GetOrAdd(dotNetType ?? throw new ArgumentNullException(nameof(dotNetType)),
            t => new DotNetExternalObjectType(t));

    /// <inheritdoc/>
    public override string Name => TypeNameToQName(DotNetType).LocalPart;

    /// <inheritdoc/>
    public override string TargetNamespace => Lib.NamespaceConstant.DotNetType;

    /// <inheritdoc/>
    public override StructuredQName TypeName => TypeNameToQName(DotNetType);

    /// <summary>The type of all .NET objects.</summary>
    public override IItemType PrimitiveItemType => new DotNetExternalObjectType(typeof(object));

    /// <summary>How this type relates to another .NET external object type.</summary>
    /// <param name="other">The other type.</param>
    public Affinity GetRelationship(DotNetExternalObjectType other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        var j2 = other.DotNetType;
        if (DotNetType == j2)
        {
            return Affinity.SameType;
        }
        else if (DotNetType.IsAssignableFrom(j2))
        {
            return Affinity.Subsumes;
        }
        else if (j2.IsAssignableFrom(DotNetType))
        {
            return Affinity.SubsumedBy;
        }
        else if (DotNetType.IsInterface || j2.IsInterface)
        {
            return Affinity.Overlaps; // there may be an overlap, we play safe
        }
        else
        {
            return Affinity.Disjoint;
        }
    }

    /// <summary>Whether an item is an external object whose object is of this type.</summary>
    /// <param name="item">The item.</param>
    public override bool Matches(IItem item)
    {
        if (item is null)
        {
            throw new ArgumentNullException(nameof(item));
        }
        if (item.Genre == Genre.External)
        {
            var obj = ((IAnyExternalObject)item).WrappedObject;
            return DotNetType.IsAssignableFrom(obj.GetType());
        }
        return false;
    }

    /// <summary>The type's name, as an EQName.</summary>
    public override string ToString() => TypeNameToQName(DotNetType).EQName;

    /// <summary>The type's name for messages: <c>clitype:</c> and the .NET type's full name.</summary>
    public string DisplayName => "clitype:" + DotNetType.FullName;

    /// <inheritdoc/>
    public override int GetHashCode() => DotNetType.GetHashCode();

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is DotNetExternalObjectType other && DotNetType == other.DotNetType;

    /// <summary>The local name for a .NET type name: a nested type's <c>+</c> becomes <c>-</c>.</summary>
    /// <param name="typeName">The .NET type's full name.</param>
    public static string TypeNameToLocalName(string typeName) =>
        (typeName ?? throw new ArgumentNullException(nameof(typeName))).Replace('+', '-');

    /// <summary>The .NET type name for a local name: <c>-</c> becomes <c>+</c>.</summary>
    /// <param name="localName">The local name.</param>
    public static string LocalNameToTypeName(string localName) =>
        (localName ?? throw new ArgumentNullException(nameof(localName))).Replace('-', '+');

    /// <summary>The name of the external object type of a .NET type.</summary>
    /// <param name="type">The .NET type.</param>
    public static StructuredQName TypeNameToQName(System.Type type) =>
        new("clitype", NamespaceUri.DotNetType,
            TypeNameToLocalName((type ?? throw new ArgumentNullException(nameof(type))).FullName ?? type.Name));

    /// <summary>
    /// Finds the .NET type with a name: <see cref="System.Type.GetType(string)"/>, then each
    /// assembly loaded. (The port's counterpart of the Java's <c>Configuration.getClass</c>.)
    /// </summary>
    /// <param name="typeName">The type's full name (or assembly-qualified name).</param>
    /// <returns>The type, or null if there is none.</returns>
    public static System.Type? FindType(string typeName)
    {
        if (typeName is null)
        {
            throw new ArgumentNullException(nameof(typeName));
        }
        System.Type? t;
        try
        {
            t = System.Type.GetType(typeName, false);
        }
        catch (ArgumentException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
        if (t is not null)
        {
            return t;
        }
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            t = assembly.GetType(typeName, false);
            if (t is not null)
            {
                return t;
            }
        }
        return null;
    }
}
