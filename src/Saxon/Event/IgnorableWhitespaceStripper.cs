// Ported from net/sf/saxon/event/IgnorableWhitespaceStripper.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Event;

/// <summary>
/// A filter that removes whitespace text nodes in elements whose type annotation says they have
/// element-only content, the whitespace a schema makes ignorable. (Java
/// <c>IgnorableWhitespaceStripper</c>.)
/// </summary>
internal class IgnorableWhitespaceStripper : ProxyReceiver
{
    // We implement our own stack to avoid the overhead of allocating objects.
    private bool[] _stripStack = new bool[100];
    private int _top;

    /// <summary>A stripper passing events on to a receiver.</summary>
    /// <param name="next">The next receiver.</param>
    public IgnorableWhitespaceStripper(IReceiver next)
        : base(next)
    {
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        NextReceiver.StartElement(elemName, type, attributes, namespaces, location, properties);

        var strip = false;
        if (type != Untyped.Instance)
        {
            // if the element has element-only content, whitespace stripping is enabled
            if (type.IsComplexType && type is IComplexType ct && !ct.IsSimpleContent && !ct.IsMixedContent)
            {
                strip = true;
            }
        }

        // put "strip" value on top of stack
        _top++;
        if (_top >= _stripStack.Length)
        {
            Array.Resize(ref _stripStack, _top * 2);
        }
        _stripStack[_top] = strip;
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
        NextReceiver.EndElement();
        _top--;
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if (!chars.IsEmpty && (!_stripStack[_top] || !Whitespace.IsAllWhite(chars)))
        {
            NextReceiver.Characters(chars, location, properties);
        }
    }

    /// <inheritdoc/>
    public override bool UsesTypeAnnotations => true;
}
