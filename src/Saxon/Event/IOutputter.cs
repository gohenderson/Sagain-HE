// Ported from net/sf/saxon/event/Outputter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Api;
using Saxon.Om;
using Saxon.Type;

namespace Saxon.Event;

/// <summary>
/// A receiver that also takes an element's start tag, namespaces and attributes as separate
/// events, as instructions that construct nodes write them.
/// </summary>
/// <remarks>
/// The Java's <c>getStringReceiver</c> isn't ported: the instructions that use it write their
/// strings with <see cref="IReceiver.Characters"/> or <see cref="IReceiver.Append(Om.IItem)"/>.
/// </remarks>
public interface IOutputter : IReceiver
{
    /// <summary>Notifies the start of an element; its namespaces and attributes follow, then <see cref="StartContent"/>.</summary>
    /// <param name="elemName">The element's name.</param>
    /// <param name="typeCode">Its type annotation.</param>
    /// <param name="location">Where it was made.</param>
    /// <param name="properties">Options (<see cref="ReceiverOption"/>).</param>
    void StartElement(INodeName elemName, ISchemaType typeCode, ILocation location, int properties);

    /// <summary>Notifies a namespace binding of the element being started (Java <c>namespace</c>, a C# keyword).</summary>
    /// <param name="prefix">The prefix ("" for the default namespace).</param>
    /// <param name="namespaceUri">The namespace.</param>
    /// <param name="properties">Options (<see cref="ReceiverOption"/>).</param>
    void DeclareNamespace(string prefix, NamespaceUri namespaceUri, int properties);

    /// <summary>Notifies several namespace bindings of the element being started.</summary>
    /// <param name="bindings">The bindings.</param>
    /// <param name="properties">Options (<see cref="ReceiverOption"/>).</param>
    void Namespaces(INamespaceBindingSet bindings, int properties);

    /// <summary>Notifies an attribute of the element being started.</summary>
    /// <param name="attName">The attribute's name.</param>
    /// <param name="typeCode">Its type annotation.</param>
    /// <param name="value">Its value.</param>
    /// <param name="location">Where it was made.</param>
    /// <param name="properties">Options (<see cref="ReceiverOption"/>).</param>
    void Attribute(INodeName attName, ISimpleType typeCode, string value, ILocation location, int properties);

    /// <summary>Notifies the end of the start tag: the element's content follows.</summary>
    void StartContent();
}
