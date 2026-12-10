// Ported from net/sf/saxon/s9api/Message.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api;

/// <summary>A message written by <c>xsl:message</c> or <c>xsl:assert</c>, as a message listener receives it.</summary>
public class Message
{
    /// <summary>Makes a message.</summary>
    /// <param name="content">The message, as a document node.</param>
    /// <param name="errorCode">The error code.</param>
    /// <param name="terminate">Whether the message ends the transformation.</param>
    /// <param name="location">Where the instruction is.</param>
    public Message(XdmNode content, QName errorCode, bool terminate, Location location)
    {
        Content = content;
        ErrorCode = errorCode;
        Terminate = terminate;
        Location = location;
    }

    /// <summary>Makes a message at an engine location.</summary>
    internal Message(XdmNode content, QName errorCode, bool terminate, ILocation location)
        : this(content, errorCode, terminate, new Location(location))
    {
    }

    /// <summary>The message, as a document node.</summary>
    public XdmNode Content { get; }

    /// <summary>The message's string value.</summary>
    public string StringValue => Content.StringValue;

    /// <inheritdoc/>
    public override string ToString() => Content.ToString() ?? "";

    /// <summary>The error code (<c>err:XTMM9000</c> unless <c>error-code</c> was given).</summary>
    public QName ErrorCode { get; }

    /// <summary>Makes the message end the transformation with a dynamic error, as if <c>terminate="yes"</c>.</summary>
    public void RaiseDynamicError() => Terminate = true;

    /// <summary>Whether the message ends the transformation.</summary>
    public bool Terminate { get; private set; }

    /// <summary>Where the instruction is.</summary>
    public Location Location { get; }
}
