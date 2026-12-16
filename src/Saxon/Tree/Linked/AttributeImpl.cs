// Ported from net/sf/saxon/tree/linked/AttributeImpl.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Api;
using Sagain.Event;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;

namespace Sagain.Tree.Linked;

/// <summary>
/// An attribute of the linked tree: a transient object made when the attribute is asked for,
/// holding the element and the attribute's position in its attribute map. Two objects for the
/// same attribute are equal. (Java <c>AttributeImpl</c>.)
/// </summary>
internal class AttributeImpl : NodeImpl
{
    /// <summary>The attribute at a position in an element's attribute map.</summary>
    /// <param name="element">The element.</param>
    /// <param name="index">The position.</param>
    public AttributeImpl(ElementImpl element, int index)
    {
        RawParent = element;
        SetSiblingPosition(index);
    }

    private AttributeInfo AttributeInfo => RawParent!.Attributes()[SiblingPosition];

    /// <summary>The attribute's name, or null once it is deleted.</summary>
    public override INodeName? NodeName
    {
        get
        {
            if (RawParent is null || SiblingPosition == -1)
            {
                return null;
            }
            return AttributeInfo.NodeName;
        }
    }

    /// <summary>The fingerprint of the attribute's name, or -1 once it is deleted.</summary>
    public override int Fingerprint
    {
        get
        {
            if (RawParent is null || SiblingPosition == -1)
            {
                return -1;
            }
            return NodeName!.ObtainFingerprint(NamePool);
        }
    }

    /// <summary>The type annotation.</summary>
    public override ISchemaType? SchemaType => AttributeInfo.Type;

    /// <summary>Whether the attribute is an ID.</summary>
    public override bool IsId => AttributeInfo.IsId;

    /// <summary>Whether the attribute is an IDREF (marked so, or from its type).</summary>
    public override bool IsIdref
    {
        get
        {
            if (ReceiverOption.Contains(AttributeInfo.Properties, ReceiverOption.IsIdref))
            {
                return true;
            }
            return ElementImpl.IsIdRefNode(this);
        }
    }

    /// <summary>Whether <paramref name="obj"/> is the same attribute: the same element and position.</summary>
    /// <param name="obj">The other object.</param>
    public override bool Equals(object? obj)
    {
        if (obj is not AttributeImpl otherAtt)
        {
            return false;
        }
        if (ReferenceEquals(this, obj))
        {
            return true;
        }
        return RawParent!.Equals(otherAtt.RawParent) && SiblingPosition == otherAtt.SiblingPosition;
    }

    /// <summary>A hash code from the element and the position.</summary>
    public override int GetHashCode() => RawParent!.GetHashCode() ^ (SiblingPosition << 16);

    /// <summary>The element's sequence number, plus 0x8000 and the attribute's position.</summary>
    protected internal override long SequenceNumber
    {
        get
        {
            var parseq = RawParent!.SequenceNumber;
            return parseq == -1L ? parseq : parseq + 0x8000 + SiblingPosition;
        }
    }

    /// <summary><see cref="SaxonType.Attribute"/>.</summary>
    public sealed override int NodeKind => SaxonType.Attribute;

    /// <summary>The attribute's value.</summary>
    public override UnicodeString UnicodeStringValue => StringView.Tidy(AttributeInfo.Value);

    /// <summary>The attribute's value.</summary>
    public override string StringValue => AttributeInfo.Value;

    /// <summary>Null: attributes aren't siblings.</summary>
    public override NodeImpl? NextSibling => null;

    /// <summary>Null: attributes aren't siblings.</summary>
    public override NodeImpl? PreviousSibling => null;

    /// <summary>The element: an attribute counts as after its element in document order.</summary>
    public override NodeImpl? PreviousInDocument => Parent;

    /// <summary>The node after the attribute's element, within the subtree rooted at <paramref name="anchor"/>.</summary>
    /// <param name="anchor">The root of the subtree, or null for the whole tree.</param>
    public override NodeImpl? GetNextInDocument(NodeImpl? anchor)
    {
        if (ReferenceEquals(anchor, this))
        {
            return null;
        }
        return Parent!.GetNextInDocument(anchor);
    }

    /// <summary>Appends the element's ID, "a" and the attribute's position.</summary>
    /// <param name="buffer">The buffer.</param>
    public override void GenerateId(StringBuilder buffer)
    {
        if (buffer is null)
        {
            throw new ArgumentNullException(nameof(buffer));
        }
        Parent!.GenerateId(buffer);
        buffer.Append('a');
        buffer.Append(SiblingPosition);
    }

    /// <summary>Throws: an attribute is copied with its element.</summary>
    /// <param name="receiver">Not used.</param>
    /// <param name="copyOptions">Not used.</param>
    /// <param name="location">Not used.</param>
    /// <exception cref="ArgumentException">Always.</exception>
    public override void Copy(IReceiver receiver, int copyOptions, ILocation location) =>
        throw new ArgumentException("copy() applied to attribute node");

    /// <summary>Removes the attribute from its element.</summary>
    public override void Delete()
    {
        if (!IsDeleted)
        {
            RawParent?.RemoveAttribute(this);
            RawParent = null;
            SetSiblingPosition(-1);
        }
    }

    /// <summary>Whether the attribute, or its element, has been deleted.</summary>
    public override bool IsDeleted =>
        RawParent is null || AttributeInfo is DeletedAttributeInfo || RawParent.IsDeleted;

    /// <summary>Replaces the attribute with other attributes (copied as untyped).</summary>
    /// <param name="replacement">The new attributes.</param>
    /// <param name="inherit">Whether namespaces added for their names are inherited.</param>
    /// <exception cref="InvalidOperationException">The attribute is deleted, or has no element.</exception>
    /// <exception cref="ArgumentException">A replacement isn't an attribute.</exception>
    public override void Replace(INodeInfo[] replacement, bool inherit)
    {
        if (replacement is null)
        {
            throw new ArgumentNullException(nameof(replacement));
        }
        if (IsDeleted)
        {
            throw new InvalidOperationException("Cannot replace a deleted node");
        }
        if (Parent is null)
        {
            throw new InvalidOperationException("Cannot replace a parentless node");
        }
        var element = RawParent!;
        Delete();
        foreach (var n in replacement)
        {
            if (n.NodeKind != SaxonType.Attribute)
            {
                throw new ArgumentException("Replacement nodes must be attributes");
            }
            element.AddAttribute(NameOfNode.MakeName(n), BuiltInAtomicType.UntypedAtomic,
                n.StringValue, ReceiverOption.None, inherit);
        }
    }

    /// <summary>Renames the attribute (it becomes untyped), adding a namespace binding for the new name if needed.</summary>
    /// <param name="newName">The new name.</param>
    /// <param name="inherit">Whether a namespace added for the name is inherited.</param>
    /// <exception cref="ArgumentException">The new name's prefix is bound to another namespace.</exception>
    public override void Rename(INodeName newName, bool inherit)
    {
        if (newName is null)
        {
            throw new ArgumentNullException(nameof(newName));
        }
        var owner = (ElementImpl?)RawParent;
        if (owner is not null && !IsDeleted)
        {
            var att = AttributeInfo;
            var properties = att.Properties & ~(ReceiverOption.IsId | ReceiverOption.IsIdref);
            owner.SetAttributeInfo(SiblingPosition,
                new AttributeInfo(newName, BuiltInAtomicType.UntypedAtomic, att.Value, att.Location, properties));
            var newUri = newName.NamespaceUri;
            if (!newUri.IsEmpty)
            {
                var newPrefix = newName.Prefix;
                var newBinding = new NamespaceBinding(newPrefix, newUri);
                var oldUri = ((ElementImpl)RawParent!).GetUriForPrefix(newPrefix, false);
                if (oldUri is null)
                {
                    owner.AddNamespace(newBinding, inherit);
                }
                else if (!oldUri.Equals(newUri))
                {
                    throw new ArgumentException(
                        "Namespace binding of new name conflicts with existing namespace binding");
                }
            }
        }
    }

    /// <summary>Replaces the attribute's value.</summary>
    /// <param name="stringValue">The new value.</param>
    public override void ReplaceStringValue(UnicodeString stringValue)
    {
        if (stringValue is null)
        {
            throw new ArgumentNullException(nameof(stringValue));
        }
        var owner = (ElementImpl?)RawParent;
        if (owner is not null && !IsDeleted)
        {
            var att = AttributeInfo;
            owner.SetAttributeInfo(SiblingPosition,
                new AttributeInfo(att.NodeName, att.Type, stringValue.ToString(), att.Location, att.Properties));
        }
    }

    /// <summary>Makes the attribute xs:untypedAtomic, and removes the element's type annotation.</summary>
    public override void RemoveTypeAnnotation()
    {
        var owner = (ElementImpl?)RawParent;
        if (owner is not null && !IsDeleted)
        {
            var att = AttributeInfo;
            owner.SetAttributeInfo(SiblingPosition,
                new AttributeInfo(att.NodeName, BuiltInAtomicType.UntypedAtomic, att.Value, att.Location, att.Properties));
            owner.RemoveTypeAnnotation();
        }
    }

    /// <summary>Sets the attribute's type annotation, and removes the element's.</summary>
    /// <param name="type">The type: a simple type.</param>
    /// <exception cref="ArgumentException">The type isn't a simple type.</exception>
    public override void SetTypeAnnotation(ISchemaType type)
    {
        if (type is not ISimpleType simple)
        {
            throw new ArgumentException("Attribute type must be a simple type");
        }
        var owner = (ElementImpl?)RawParent;
        if (owner is not null && !IsDeleted)
        {
            var att = AttributeInfo;
            owner.SetAttributeInfo(SiblingPosition,
                new AttributeInfo(att.NodeName, simple, att.Value, att.Location, att.Properties));
            owner.RemoveTypeAnnotation();
        }
    }
}
