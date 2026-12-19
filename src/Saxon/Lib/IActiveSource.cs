// Ported from net/sf/saxon/lib/ActiveSource.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;

namespace Sagain.Lib;

/// <summary>
/// A source that can deliver a document to a receiver itself, without a parser. (Java
/// <c>ActiveSource</c>.)
/// </summary>
/// <remarks>
/// The Java's <c>ActiveSource</c> extends <c>javax.xml.transform.Source</c>; the port's
/// <see cref="Source"/> is a class, so this is an interface, and <see cref="Event.Sender"/>
/// delivers any <see cref="Source"/> that also implements it.
/// </remarks>
internal interface IActiveSource
{
    /// <summary>The source's system identifier, or null.</summary>
    string? SystemId { get; }

    /// <summary>Delivers the content of the source to a receiver. Many sources can only do this
    /// once.</summary>
    /// <param name="receiver">The receiver to send the document's events to.</param>
    /// <param name="options">Options for parsing the source, or null.</param>
    /// <exception cref="Trans.XPathException">Delivery fails.</exception>
    void Deliver(IReceiver receiver, ParseOptions? options);
}
