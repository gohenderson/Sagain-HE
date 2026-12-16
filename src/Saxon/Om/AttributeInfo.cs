// Ported from net/sf/saxon/om/AttributeInfo.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Om;

/// <summary>
/// Immutable information about an attribute: its name, type annotation, value, location and
/// properties. It isn't a node: it has no identity, and no way to reach its parent element.
/// </summary>
internal class AttributeInfo
{
    /// <summary>An attribute's information.</summary>
    /// <param name="nodeName">The attribute's name.</param>
    /// <param name="type">Its type annotation.</param>
    /// <param name="value">Its string value.</param>
    /// <param name="location">Where it is in a source document (<see cref="Expr.Parser.Loc.None"/> if not known).</param>
    /// <param name="properties">Further properties, as bits from <see cref="ReceiverOption"/>.</param>
    public AttributeInfo(INodeName nodeName, ISimpleType type, string value, ILocation location, int properties)
    {
        NodeName = nodeName ?? throw new ArgumentNullException(nameof(nodeName));
        Type = type ?? throw new ArgumentNullException(nameof(type));
        Value = value ?? throw new ArgumentNullException(nameof(value));
        Location = location ?? throw new ArgumentNullException(nameof(location));
        Properties = properties;
    }

    /// <summary>The attribute's name.</summary>
    public INodeName NodeName { get; }

    /// <summary>The attribute's type annotation.</summary>
    public ISimpleType Type { get; }

    /// <summary>The attribute's string value.</summary>
    public string Value { get; }

    /// <summary>The attribute's string value as an XDM string. (Java <c>getXdmStringValue()</c>.)</summary>
    public StringValue XdmStringValue => new(Value);

    /// <summary>Where the attribute is in a source document (<see cref="Expr.Parser.Loc.None"/> if not known).</summary>
    public ILocation Location { get; }

    /// <summary>The attribute's further properties, as bits from <see cref="ReceiverOption"/>.</summary>
    public int Properties { get; }

    /// <summary>
    /// Whether this is an ID attribute: named <c>xml:id</c>, with the
    /// <see cref="ReceiverOption.IsId"/> property, or with an ID type. False if the type can't
    /// be found.
    /// </summary>
    public bool IsId
    {
        get
        {
            try
            {
                return StandardNames.XmlIdName.Equals(NodeName)
                    || ReceiverOption.Contains(Properties, ReceiverOption.IsId)
                    || Type.IsIdType;
            }
            catch (MissingComponentException)
            {
                return false;
            }
        }
    }

    /// <summary>This attribute's information with another name.</summary>
    public AttributeInfo WithNodeName(INodeName newName) => new(newName, Type, Value, Location, Properties);
}
