// Ported from net/sf/saxon/event/SignificantItemDetector.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Api;
using Sagain.Ma.Arrays;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Event;

/// <summary>
/// An outputter that passes events on, and runs an action just before the first significant
/// item (anything but an empty text node, an empty document node or a zero-length string); it
/// is used for <c>xsl:on-empty</c>, <c>xsl:on-non-empty</c> and <c>xsl:where-populated</c>.
/// </summary>
/// <remarks>The outer document node, if any, isn't passed on.</remarks>
/// <param name="next">The outputter that receives the events.</param>
/// <param name="trigger">The action to run before the first significant item.</param>
internal class SignificantItemDetector(IOutputter next, Action trigger) : ProxyOutputter(next)
{
    private readonly Action _trigger = trigger ?? throw new ArgumentNullException(nameof(trigger));
    private int _level;

    /// <summary>Whether no significant item has been seen.</summary>
    public bool IsEmpty { get; private set; } = true;

    private void Start()
    {
        if (IsEmpty)
        {
            _trigger();
            IsEmpty = false;
        }
    }

    /// <inheritdoc/>
    public override void StartDocument(int properties)
    {
        if (_level++ != 0)
        {
            NextOutputter.StartDocument(properties);
        }
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType typeCode, ILocation location, int properties)
    {
        Start();
        _level++;
        NextOutputter.StartElement(elemName, typeCode, location, properties);
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes, NamespaceMap namespaces,
                                      ILocation location, int properties)
    {
        Start();
        _level++;
        NextOutputter.StartElement(elemName, type, attributes, namespaces, location, properties);
    }

    /// <inheritdoc/>
    public override void DeclareNamespace(string prefix, NamespaceUri namespaceUri, int properties)
    {
        Start();
        NextOutputter.DeclareNamespace(prefix, namespaceUri, properties);
    }

    /// <inheritdoc/>
    public override void Attribute(INodeName attName, ISimpleType typeCode, string value, ILocation location, int properties)
    {
        Start();
        NextOutputter.Attribute(attName, typeCode, value, location, properties);
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if (!(chars ?? throw new ArgumentNullException(nameof(chars))).IsEmpty)
        {
            Start();
        }
        NextOutputter.Characters(chars, location, properties);
    }

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        Start();
        NextOutputter.ProcessingInstruction(name, data, location, properties);
    }

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
        Start();
        NextOutputter.Comment(content, location, properties);
    }

    /// <summary>
    /// Whether an item is significant: anything but a text node or atomic value with a
    /// zero-length string value, a document node with no children, or an array whose members
    /// hold only insignificant items (an empty array is significant).
    /// </summary>
    /// <param name="item">The item.</param>
    public static bool IsSignificant(IItem item)
    {
        switch (item)
        {
            case INodeInfo node:
                return (node.NodeKind != SaxonType.Text || !node.UnicodeStringValue.IsEmpty)
                       && (node.NodeKind != SaxonType.Document || node.HasChildNodes);
            case AtomicValue:
                return !item.UnicodeStringValue.IsEmpty;
            case ArrayItem array:
                if (array.IsEmpty)
                {
                    return true;
                }
                foreach (var mem in array.Members())
                {
                    try
                    {
                        var memIter = mem.Iterate();
                        while (memIter.Next() is { } it)
                        {
                            if (IsSignificant(it))
                            {
                                return true;
                            }
                        }
                    }
                    catch (XPathException)
                    {
                        return true;
                    }
                }
                return false;
            default:
                return true;
        }
    }

    /// <inheritdoc/>
    public override void Append(IItem item, ILocation location, int properties)
    {
        if (IsSignificant(item))
        {
            Start();
        }
        base.Append(item, location, properties);
    }

    /// <inheritdoc/>
    public override void Append(IItem item)
    {
        if (IsSignificant(item))
        {
            Start();
        }
        base.Append(item);
    }

    /// <inheritdoc/>
    public override void EndDocument()
    {
        if (--_level != 0)
        {
            NextOutputter.EndDocument();
        }
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
        _level--;
        NextOutputter.EndElement();
    }
}
