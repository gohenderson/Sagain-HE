// Ported from net/sf/saxon/s9api/XdmItem.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Str;
using Sagain.Value;

namespace Sagain.Api;

/// <summary>An item in the XDM data model: a node, an atomic value or a function item.</summary>
/// <remarks>
/// The Java's covariant <c>getUnderlyingValue()</c> is <see cref="UnderlyingValue"/>, which
/// hides <see cref="XdmValue.UnderlyingValue"/>. As in SaxonCS's published API,
/// <see cref="IsNode"/> and <see cref="IsAtomic"/> are methods. The deprecated <c>asMap()</c> is kept only
/// on <see cref="XdmMap"/>.
/// </remarks>
public abstract class XdmItem : XdmValue
{
    /// <summary>Wraps an item.</summary>
    /// <param name="item">The item.</param>
    private protected XdmItem(IItem item)
        : base(item)
    {
    }

    /// <summary>Wraps an item as the right kind of <see cref="XdmItem"/>, or null for null.</summary>
    /// <param name="value">The item.</param>
    internal static XdmItem? WrapItem(IItem? value) => value is null ? null : (XdmItem)Wrap(value);

    /// <summary>Wraps a node, or null for null.</summary>
    /// <param name="value">The node.</param>
    internal static XdmNode? WrapItem(INodeInfo? value) => value is null ? null : (XdmNode)Wrap(value);

    /// <summary>Wraps an atomic value, or null for null.</summary>
    /// <param name="value">The atomic value.</param>
    internal static XdmAtomicValue? WrapItem(AtomicValue? value) => value is null ? null : (XdmAtomicValue)Wrap(value);

    /// <summary>The underlying item.</summary>
    internal new IItem UnderlyingValue => (IItem)base.UnderlyingValue;

    /// <summary>The item's string value.</summary>
    /// <exception cref="InvalidOperationException">The item has no string value (a function item).</exception>
    public string StringValue
    {
        get
        {
            try
            {
                return UnderlyingValue.StringValue;
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                throw new InvalidOperationException(e.Message, e);
            }
        }
    }

    /// <summary>The item's string value, as code points.</summary>
    /// <exception cref="InvalidOperationException">The item has no string value (a function item).</exception>
    internal UnicodeString UnicodeStringValue
    {
        get
        {
            try
            {
                return UnderlyingValue.UnicodeStringValue;
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                throw new InvalidOperationException(e.Message, e);
            }
        }
    }

    /// <summary>Whether the item is a node.</summary>
    public bool IsNode() => UnderlyingValue is INodeInfo;

    /// <summary>Whether the item is an atomic value (Java <c>isAtomicValue</c>).</summary>
    public virtual bool IsAtomic() => UnderlyingValue is AtomicValue;

    /// <summary>1: an item is a sequence of one item.</summary>
    public override int Count => 1;

    /// <summary>A stream of this item.</summary>
    public override Streams.XdmStream<XdmItem> Stream() => new(this);

    /// <summary>Whether the item matches an item type.</summary>
    /// <param name="type">The item type.</param>
    public bool Matches(XdmItemType type) => (type ?? throw new ArgumentNullException(nameof(type))).Matches(this);
}
