// Ported from net/sf/saxon/s9api/RawDestination.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Serialize;
using Sagain.Trans;

namespace Sagain.Api;

/// <summary>A destination that keeps the result as a sequence (the "raw" result), without building a tree.</summary>
public class RawDestination : AbstractDestination
{
    private SequenceCollector? _sequenceOutputter;
    private bool _closed;

    /// <summary>Makes the destination.</summary>
    public RawDestination()
    {
    }

    /// <summary>The base URI of the result: <see cref="AbstractDestination.DestinationBaseUri"/>.</summary>
    public Uri? BaseUri
    {
        get => DestinationBaseUri;
        set => DestinationBaseUri = value;
    }

    /// <inheritdoc/>
    internal override IReceiver GetReceiver(PipelineConfiguration pipe, SerializationProperties properties)
    {
        _sequenceOutputter = new SequenceCollector(pipe);
        _closed = false;
        Helper.OnClose(() => _closed = true);
        return new CloseNotifier(_sequenceOutputter, Helper.Listeners);
    }

    /// <inheritdoc/>
    public override void Close()
    {
        try
        {
            _sequenceOutputter?.Close();
            _closed = true;
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
    }

    /// <summary>The result.</summary>
    /// <exception cref="InvalidOperationException">The destination hasn't been closed yet.</exception>
    public XdmValue XdmValue
    {
        get
        {
            if (!_closed)
            {
                throw new InvalidOperationException("The result sequence has not yet been closed");
            }
            return XdmValue.Wrap(_sequenceOutputter!.Sequence);
        }
    }
}
