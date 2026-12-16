// Ported from net/sf/saxon/s9api/NullDestination.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Serialize;

namespace Sagain.Api;

/// <summary>A destination that discards the result.</summary>
public class NullDestination : AbstractDestination
{
    /// <summary>The base URI of the result: <see cref="AbstractDestination.DestinationBaseUri"/>.</summary>
    public Uri? BaseUri
    {
        get => DestinationBaseUri;
        set => DestinationBaseUri = value;
    }

    /// <inheritdoc/>
    internal override IReceiver GetReceiver(PipelineConfiguration pipe, SerializationProperties properties) => new Sink(pipe);

    /// <summary>Does nothing.</summary>
    public override void Close()
    {
    }
}
