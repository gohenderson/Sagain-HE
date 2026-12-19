// Ported from net/sf/saxon/event/NamePoolConverter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Om;
using Sagain.Type;

namespace Sagain.Event;

/// <summary>
/// A filter that passes every event through unchanged, except that it changes the name codes
/// of elements and attributes from one name pool to another. <see cref="Sender"/> uses it when
/// a node of one configuration is copied to a receiver of another.
/// </summary>
/// <remarks>
/// The type annotations of the nodes passed through must be built-in types: user-defined
/// types belong to a configuration and can't be carried over. (In Saxon-HE every node is
/// untyped.)
/// </remarks>
internal class NamePoolConverter : ProxyReceiver
{
    private readonly NamePool _oldPool;
    private readonly NamePool _newPool;

    /// <summary>Creates the filter.</summary>
    /// <param name="next">The receiver that gets the converted events.</param>
    /// <param name="oldPool">The name pool of the events' source.</param>
    /// <param name="newPool">The name pool of the destination.</param>
    public NamePoolConverter(IReceiver next, NamePool oldPool, NamePool newPool)
        : base(next)
    {
        _oldPool = oldPool ?? throw new ArgumentNullException(nameof(oldPool));
        _newPool = newPool ?? throw new ArgumentNullException(nameof(newPool));
    }

    /// <summary>The name pool of the events' source (Java's field <c>oldPool</c>, which the Java doesn't read either).</summary>
    public NamePool OldPool => _oldPool;

    /// <summary>The name pool of the destination.</summary>
    public NamePool NewPool => _newPool;

    /// <summary>Passes the element on with its name and its attributes' names in the new pool.</summary>
    /// <inheritdoc/>
    /// <exception cref="NotSupportedException">The element or an attribute has a user-defined type.</exception>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        if (elemName is null)
        {
            throw new ArgumentNullException(nameof(elemName));
        }
        if (attributes is null)
        {
            throw new ArgumentNullException(nameof(attributes));
        }
        CheckType(type);
        var fp = _newPool.AllocateFingerprint(elemName.NamespaceUri, elemName.LocalPart);
        var newElemName = new CodedName(fp, elemName.Prefix, _newPool);
        IAttributeMap newAtts = EmptyAttributeMap.Instance;
        foreach (var att in attributes)
        {
            CheckType(att.Type);
            var afp = _newPool.AllocateFingerprint(att.NodeName.NamespaceUri, att.NodeName.LocalPart);
            INodeName newAttName = new CodedName(afp, att.NodeName.Prefix, _newPool);
            newAtts = newAtts.Put(new AttributeInfo(newAttName, att.Type, att.Value, att.Location, att.Properties));
        }
        NextReceiver.StartElement(newElemName, type, newAtts, namespaces, location, properties);
    }

    private static void CheckType(ISchemaType type)
    {
        if ((type.Fingerprint & NamePool.UserDefinedMask) != 0)
        {
            throw new NotSupportedException("Cannot convert a user-typed node to a different name pool");
        }
    }
}
