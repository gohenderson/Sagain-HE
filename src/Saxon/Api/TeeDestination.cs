// Ported from net/sf/saxon/s9api/TeeDestination.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Serialize;

namespace Sagain.Api;

/// <summary>A destination that sends the result to two others.</summary>
public class TeeDestination : AbstractDestination
{
    private readonly IDestination _dest0;
    private readonly IDestination _dest1;

    /// <summary>Makes the destination.</summary>
    /// <param name="destination0">The first destination.</param>
    /// <param name="destination1">The second destination.</param>
    public TeeDestination(IDestination destination0, IDestination destination1)
    {
        _dest0 = destination0 ?? throw new ArgumentNullException(nameof(destination0));
        _dest1 = destination1 ?? throw new ArgumentNullException(nameof(destination1));
    }

    /// <inheritdoc/>
    internal override IReceiver GetReceiver(PipelineConfiguration pipe, SerializationProperties properties) =>
        new TeeOutputter(_dest0.GetReceiver(pipe, properties), _dest1.GetReceiver(pipe, properties));

    /// <inheritdoc/>
    public override void Close()
    {
        _dest0.Close();
        _dest1.Close();
    }
}
