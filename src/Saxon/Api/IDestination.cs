// Ported from net/sf/saxon/s9api/Destination.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Event;
using Saxon.Serialize;

namespace Saxon.Api;

/// <summary>
/// Where the result of a query, transformation or parse goes: a serializer, a tree, a raw
/// sequence, or nowhere.
/// </summary>
/// <remarks>
/// The Java's <c>setDestinationBaseURI</c> and <c>getDestinationBaseURI</c> are the property
/// <see cref="DestinationBaseUri"/>, and its <c>Action</c> listeners are <see cref="Action"/>s.
/// </remarks>
public interface IDestination
{
    /// <summary>The base URI of the result (for an XSLT result, the base output URI), or null.</summary>
    Uri? DestinationBaseUri { get; set; }

    /// <summary>A receiver for the result's events.</summary>
    /// <param name="pipe">The pipeline configuration.</param>
    /// <param name="properties">The serialization parameters, which a destination that serializes uses.</param>
    /// <exception cref="SaxonApiException">The receiver can't be made.</exception>
    IReceiver GetReceiver(PipelineConfiguration pipe, SerializationProperties properties);

    /// <summary>Adds an action to run when the destination is closed.</summary>
    /// <param name="listener">The action.</param>
    void OnClose(Action listener);

    /// <summary>Closes the destination and runs the actions added with <see cref="OnClose"/>.</summary>
    /// <exception cref="SaxonApiException">Closing fails.</exception>
    void CloseAndNotify();

    /// <summary>Closes the destination, releasing its resources.</summary>
    /// <exception cref="SaxonApiException">Closing fails.</exception>
    void Close();
}
