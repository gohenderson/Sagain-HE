// Ported from net/sf/saxon/event/ReceiverOption.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Event;

/// <summary>
/// The bit flags that go with events on the push pipeline (Receiver, which comes with
/// <c>event</c>) and with attributes, as an <see cref="int"/>: what each means depends on the
/// event.
/// </summary>
public static class ReceiverOption
{
    /// <summary>No options.</summary>
    public const int None = 0;

    /// <summary>Set on a characters event to disable output escaping.</summary>
    public const int DisableEscaping = 0x01;

    /// <summary>Disables character maps.</summary>
    public const int DisableCharacterMaps = 0x02;

    /// <summary>The value holds no special characters that need escaping.</summary>
    public const int NoSpecialChars = 0x04;

    /// <summary>An attribute value or text node was added by the schema processor because a default was specified.</summary>
    public const int DefaultedValue = 0x08;

    /// <summary>Character content validated against a nillable element declaration (for a peculiar rule of xs:key).</summary>
    public const int NilledElement = 0x10;

    /// <summary>Duplicate values are to be rejected.</summary>
    public const int RejectDuplicates = 0x20;

    /// <summary>The namespace of an element or attribute name is declared already, so namespace fixup needn't generate it.</summary>
    public const int NamespaceOk = 0x40;

    /// <summary>Passed on startElement: the element doesn't pass its namespaces on to its children.</summary>
    public const int DisinheritNamespaces = 0x80;

    /// <summary>An attribute value or text node holds null characters around strings from character mapping, which are output without escaping.</summary>
    public const int UseNullMarkers = 0x100;

    /// <summary>Character content validated against a nillable element declaration (for a peculiar rule of xs:key).</summary>
    public const int NillableElement = 0x200;

    /// <summary>Set on characters: the event is a whole text node, not a fragment of one.</summary>
    public const int WholeTextNode = 0x400;

    /// <summary>An element or attribute with the is-id property.</summary>
    public const int IsId = 0x800;

    /// <summary>An element or attribute with the is-idref property (an IDREF or IDREFS).</summary>
    public const int IsIdref = 0x1000;

    /// <summary>The ID and IDREF properties have been set where they apply: without this, a missing <see cref="IsId"/> or <see cref="IsIdref"/> means nothing.</summary>
    public const int IdIdrefChecked = 0x2000;

    /// <summary>Set on startDocument for an <c>xsl:message</c> with <c>terminate="yes"</c>.</summary>
    public const int Terminate = 0x4000;

    /// <summary>Set on startDocument: the document built must be updatable.</summary>
    public const int MutableTree = 0x8000;

    /// <summary>Set on startElement: the element doesn't inherit namespaces from its parent (XQuery, spec bug 22334).</summary>
    public const int RefuseNamespaces = 0x1_0000;

    /// <summary>Set on startElement in a deep copy: namespaces inherited from the new parent pass to the children, others don't.</summary>
    public const int BequeathInheritedNamespacesOnly = 0x2_0000;

    /// <summary>Set on startElement if the element is known to have children.</summary>
    public const int HasChildren = 0x4_0000;

    /// <summary>Set on append: copy all in-scope namespaces.</summary>
    public const int AllNamespaces = 0x8_0000;

    /// <summary>Set on attribute: no need to check for duplicate attributes.</summary>
    public const int NotADuplicate = 0x10_0000;

    /// <summary>Set on characters: the text is a separator space between atomic values (the same bit as <see cref="NotADuplicate"/>, as in the Java).</summary>
    public const int Separator = 0x10_0000;

    /// <summary>Set on startElement: the element is at the outermost level of an external entity.</summary>
    public const int TopInEntity = 0x20_0000;

    /// <summary>Set on startElement: the element is in a <c>validation="skip"</c> wildcard.</summary>
    public const int SkipValidation = 0x40_0000;

    /// <summary>Set on characters: serialize the text as a CDATA section.</summary>
    public const int UseCdata = 0x80_0000;

    /// <summary>Whether a set of options includes an option.</summary>
    public static bool Contains(int options, int option) => (options & option) != 0;
}
