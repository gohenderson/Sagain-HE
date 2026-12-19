// Ported from net/sf/saxon/event/Stripper.java (Saxon-HE 13.1).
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
/// A filter that removes whitespace-only text nodes, as a space-stripping rule says: the
/// stylesheet's <c>xsl:strip-space</c> for source documents, or the rule for stylesheets
/// themselves. (Java <c>Stripper</c>.)
/// </summary>
/// <remarks>XSD 1.1 assertions, which keep whitespace, aren't ported (there is no schema).
/// The Java's <c>StripRuleTarget</c>, for <c>xsl:strip-space</c>'s rules, is in
/// <see cref="SelectedElementsSpaceStrippingRule"/>.</remarks>
internal class Stripper : ProxyReceiver
{
    /// <summary>Whitespace is always preserved (as in <c>xsl:text</c>).</summary>
    public const int AlwaysPreserve = 0x01;

    /// <summary>Whitespace is always stripped (as in <c>xsl:choose</c>).</summary>
    public const int AlwaysStrip = 0x02;

    /// <summary>No special action.</summary>
    public const int StripDefault = 0x00;

    /// <summary>An ancestor says <c>xml:space="preserve"</c>.</summary>
    public const int PreserveParent = 0x04;

    /// <summary>The element's type annotation says it has simple content.</summary>
    public const int SimpleContent = 0x08;

    /// <summary>XSD 1.1 assertions are in scope.</summary>
    public const int AssertionsExist = 0x10;

    private int[] _stripStack = new int[100];
    private int _top;

    /// <summary>A stripper using a rule, passing events on to a receiver.</summary>
    public Stripper(ISpaceStrippingRule rule, IReceiver next)
        : base(next)
    {
        Rule = rule ?? throw new ArgumentNullException(nameof(rule));
    }

    /// <summary>The rule.</summary>
    protected ISpaceStrippingRule Rule { get; }

    /// <inheritdoc/>
    public override void Open()
    {
        _top = 0;
        _stripStack[_top] = AlwaysPreserve;
        base.Open();
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        NextReceiver.StartElement(elemName, type, attributes, namespaces, location, properties);
        var preserveParent = _stripStack[_top];
        var preserve = preserveParent & (PreserveParent | AssertionsExist);
        var elementStrip = Rule.IsSpacePreserving(elemName, type);
        if (elementStrip == AlwaysPreserve)
        {
            preserve |= AlwaysPreserve;
        }
        else if (elementStrip == AlwaysStrip)
        {
            preserve |= AlwaysStrip;
        }
        if (!ReferenceEquals(type, Untyped.Instance))
        {
            if (preserve == 0 && (type.IsSimpleType || (type is IComplexType ct && ct.IsSimpleContent)))
            {
                // If the element has simple content, whitespace stripping is disabled.
                preserve |= SimpleContent;
            }
            if (type is IComplexType { HasAssertions: true })
            {
                preserve |= AssertionsExist;
            }
        }
        _top++;
        if (_top >= _stripStack.Length)
        {
            Array.Resize(ref _stripStack, _top * 2);
        }
        _stripStack[_top] = preserve;
        var xmlSpace = attributes.GetValue(NamespaceUri.Xml, "space");
        if (xmlSpace is not null)
        {
            if (Whitespace.Trim(xmlSpace) == "preserve")
            {
                _stripStack[_top] |= PreserveParent;
            }
            else
            {
                _stripStack[_top] &= ~PreserveParent;
            }
        }
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
        NextReceiver.EndElement();
        _top--;
    }

    /// <summary>Passes on text unless it is whitespace to be stripped (or empty).</summary>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if ((((_stripStack[_top] & (AlwaysPreserve | PreserveParent | SimpleContent | AssertionsExist)) != 0 &&
              (_stripStack[_top] & AlwaysStrip) == 0)
             || !Whitespace.IsAllWhite(chars))
            && !chars.IsEmpty)
        {
            NextReceiver.Characters(chars, location, properties);
        }
    }

    /// <inheritdoc/>
    public override bool UsesTypeAnnotations => true;
}
