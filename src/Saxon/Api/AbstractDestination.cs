// Ported from net/sf/saxon/s9api/AbstractDestination.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Serialize;

namespace Sagain.Api;

/// <summary>The base of the destinations: it keeps the base URI and the close listeners.</summary>
public abstract class AbstractDestination : IReceiverDestination
{
    /// <summary>Makes a destination.</summary>
    private protected AbstractDestination()
    {
        Helper = new DestinationHelper(this);
    }

    internal DestinationHelper Helper { get; }

    /// <inheritdoc/>
    public Uri? DestinationBaseUri { get; set; }

    /// <inheritdoc/>
    public void OnClose(Action listener) => Helper.OnClose(listener);

    /// <inheritdoc/>
    public virtual void CloseAndNotify() => Helper.CloseAndNotify();

    /// <inheritdoc cref="IReceiverDestination.GetReceiver"/>
    internal abstract IReceiver GetReceiver(PipelineConfiguration pipe, SerializationProperties properties);

    IReceiver IReceiverDestination.GetReceiver(PipelineConfiguration pipe, SerializationProperties properties) =>
        GetReceiver(pipe, properties);

    /// <inheritdoc/>
    public abstract void Close();
}
