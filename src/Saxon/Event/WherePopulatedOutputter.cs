// Ported from net/sf/saxon/event/WherePopulatedOutputter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Api;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;

namespace Sagain.Event;

/// <summary>
/// The filter behind <c>xsl:where-populated</c>: it drops top-level items that are deemed
/// empty (see <see cref="WherePopulated.IsDeemedEmpty"/>), holding back a top-level element or
/// document's start tag until its first content arrives, and dropping the node if none does.
/// </summary>
internal class WherePopulatedOutputter : ProxyOutputter
{
    private int _level;
    private bool _pendingStartTag;
    private INodeName? _pendingElemName;
    private ISchemaType? _pendingSchemaType;
    private ILocation? _pendingLocationId;
    private int _pendingProperties;
    private IAttributeMap _pendingAttributes = EmptyAttributeMap.Instance;
    private NamespaceMap _pendingNamespaces = NamespaceMap.Empty;

    /// <summary>Makes the filter.</summary>
    /// <param name="next">The outputter that receives the events.</param>
    public WherePopulatedOutputter(IOutputter next)
        : base(next)
    {
    }

    /// <inheritdoc/>
    public override void StartDocument(int properties)
    {
        if (_level++ == 0)
        {
            _pendingStartTag = true;
            _pendingElemName = null;
            _pendingProperties = properties;
        }
        else
        {
            base.StartDocument(properties);
        }
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType typeCode, ILocation location, int properties)
    {
        ReleaseStartTag();
        if (_level++ == 0)
        {
            _pendingStartTag = true;
            _pendingElemName = elemName;
            _pendingSchemaType = typeCode;
            _pendingLocationId = (location ?? throw new ArgumentNullException(nameof(location))).SaveLocation();
            _pendingProperties = properties;
            _pendingAttributes = EmptyAttributeMap.Instance;
            _pendingNamespaces = NamespaceMap.Empty;
        }
        else
        {
            base.StartElement(elemName, typeCode, location, properties);
        }
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes, NamespaceMap namespaces,
                                      ILocation location, int properties)
    {
        ReleaseStartTag();
        if (_level++ == 0)
        {
            _pendingStartTag = true;
            _pendingElemName = elemName;
            _pendingSchemaType = type;
            _pendingLocationId = (location ?? throw new ArgumentNullException(nameof(location))).SaveLocation();
            _pendingProperties = properties;
            _pendingAttributes = attributes;
            _pendingNamespaces = namespaces;
        }
        else
        {
            base.StartElement(elemName, type, attributes, namespaces, location, properties);
        }
    }

    /// <inheritdoc/>
    public override void DeclareNamespace(string prefix, NamespaceUri namespaceUri, int properties)
    {
        if (_level == 1)
        {
            _pendingNamespaces = _pendingNamespaces.Put(prefix, namespaceUri);
        }
        else
        {
            base.DeclareNamespace(prefix, namespaceUri, properties);
        }
    }

    /// <inheritdoc/>
    public override void Attribute(INodeName attName, ISimpleType typeCode, string value, ILocation location, int properties)
    {
        if (_level == 1)
        {
            _pendingAttributes = _pendingAttributes.Put(new AttributeInfo(attName, typeCode, value, location, properties));
        }
        else if (!(_level == 0 && (value ?? throw new ArgumentNullException(nameof(value))).Length == 0))
        {
            base.Attribute(attName, typeCode, value, location, properties);
        }
    }

    /// <inheritdoc/>
    public override void EndDocument()
    {
        if (--_level == 0)
        {
            if (!_pendingStartTag)
            {
                base.EndDocument();
            }
        }
        else
        {
            base.EndDocument();
        }
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
        if (--_level == 0)
        {
            if (!_pendingStartTag)
            {
                base.EndElement();
            }
        }
        else
        {
            base.EndElement();
        }
        _pendingStartTag = false;
    }

    /// <summary>Writes the held-back start tag (or start of document), if there is one.</summary>
    public void ReleaseStartTag()
    {
        if (_level >= 1 && _pendingStartTag)
        {
            if (_pendingElemName is null)
            {
                NextOutputter.StartDocument(_pendingProperties);
            }
            else
            {
                SpreadStartElement(_pendingElemName, _pendingSchemaType!, _pendingAttributes, _pendingNamespaces,
                                   _pendingLocationId!, _pendingProperties, NextOutputter);
            }
            _pendingStartTag = false;
        }
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if (chars is null)
        {
            throw new ArgumentNullException(nameof(chars));
        }
        if (_level == 0)
        {
            if (!chars.IsEmpty)
            {
                base.Characters(chars, location, properties);
            }
        }
        else if (_level == 1)
        {
            if (!chars.IsEmpty)
            {
                ReleaseStartTag();
                base.Characters(chars, location, properties);
            }
        }
        else
        {
            base.Characters(chars, location, properties);
        }
    }

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        if (data is null)
        {
            throw new ArgumentNullException(nameof(data));
        }
        if (_level == 0)
        {
            if (!data.IsEmpty)
            {
                base.ProcessingInstruction(name, data, location, properties);
            }
        }
        else if (_level == 1)
        {
            if (!data.IsEmpty)
            {
                ReleaseStartTag();
                base.ProcessingInstruction(name, data, location, properties);
            }
        }
        else
        {
            base.ProcessingInstruction(name, data, location, properties);
        }
    }

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
        if (content is null)
        {
            throw new ArgumentNullException(nameof(content));
        }
        if (_level == 0)
        {
            if (!content.IsEmpty)
            {
                base.Comment(content, location, properties);
            }
        }
        else if (_level == 1)
        {
            if (!content.IsEmpty)
            {
                ReleaseStartTag();
                base.Comment(content, location, properties);
            }
        }
        else
        {
            base.Comment(content, location, properties);
        }
    }

    /// <inheritdoc/>
    public override void Append(IItem item)
    {
        if (_level == 0)
        {
            if (!WherePopulated.IsDeemedEmpty(item))
            {
                NextOutputter.Append(item);
            }
        }
        else if (_level == 1 && _pendingStartTag)
        {
            if (AbsorbedIntoPendingStartTag(item, Loc.None))
            {
                return;
            }
            ReleaseStartTag();
            NextOutputter.Append(item);
        }
        else
        {
            base.Append(item);
        }
    }

    /// <inheritdoc/>
    public override void Append(IItem item, ILocation location, int properties)
    {
        if (_level == 0)
        {
            if (!WherePopulated.IsDeemedEmpty(item))
            {
                NextOutputter.Append(item, location, properties);
            }
        }
        else if (_level == 1 && _pendingStartTag)
        {
            if (AbsorbedIntoPendingStartTag(item, location))
            {
                return;
            }
            ReleaseStartTag();
            NextOutputter.Append(item, location, properties);
        }
        else
        {
            base.Append(item, location, properties);
        }
    }

    // A node appended while a start tag is pending: an empty text or document node is dropped,
    // and an attribute or namespace joins the start tag. Returns whether the node was dealt with.
    private bool AbsorbedIntoPendingStartTag(IItem item, ILocation location)
    {
        if (item is not INodeInfo node)
        {
            return false;
        }
        switch (node.NodeKind)
        {
            case SaxonType.Text:
                return node.UnicodeStringValue.Length == 0;
            case SaxonType.Document:
                return !node.HasChildNodes;
            case SaxonType.Attribute:
                Attribute(NameOfNode.MakeName(node), (ISimpleType)node.SchemaType!, node.StringValue, location, 0);
                return true;
            case SaxonType.Namespace:
                DeclareNamespace(node.LocalPart, NamespaceUri.Of(node.StringValue), 0);
                return true;
            default:
                return false;
        }
    }
}
