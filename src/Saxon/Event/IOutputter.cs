// Ported from net/sf/saxon/event/Outputter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Om;
using Sagain.Type;

namespace Sagain.Event;

/// <summary>
/// A receiver that also takes an element's start tag, namespaces and attributes as separate
/// events, as instructions that construct nodes write them.
/// </summary>
internal interface IOutputter : IReceiver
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

    /// <summary>
    /// Gets a consumer that takes an xs:string value one fragment at a time, so that a function
    /// writing a long string needn't build it in memory first. The basic outputter collects the
    /// fragments and writes the whole string when the consumer is closed.
    /// </summary>
    /// <param name="asTextNode">True if the fragments make a text node rather than a string.</param>
    /// <param name="loc">Where the string is made.</param>
    /// <returns>The consumer, to be opened, given the fragments and closed.</returns>
    Str.IUniStringConsumer GetStringReceiver(bool asTextNode, ILocation loc);
}
