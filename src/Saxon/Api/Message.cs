// Ported from net/sf/saxon/s9api/Message.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;

namespace Saxon.Api;

/// <summary>A message written by <c>xsl:message</c> or <c>xsl:assert</c>, as a message handler receives it.</summary>
/// <remarks>
/// The Java's s9api <c>Message</c> holds an <c>XdmNode</c> and a <c>QName</c>; the port's API layer
/// isn't written yet, so this one holds the document node and the error code's
/// <see cref="StructuredQName"/>.
/// </remarks>
public class Message
{
    /// <summary>Makes a message.</summary>
    /// <param name="content">The message, as a document node.</param>
    /// <param name="errorCode">The error code.</param>
    /// <param name="terminate">Whether the message ends the transformation.</param>
    /// <param name="location">Where the instruction is.</param>
    public Message(INodeInfo content, StructuredQName errorCode, bool terminate, ILocation location)
    {
        Content = content;
        ErrorCode = errorCode;
        IsTerminate = terminate;
        Location = location;
    }

    /// <summary>The message, as a document node.</summary>
    public INodeInfo Content { get; }

    /// <summary>The message's string value.</summary>
    public string StringValue => Content.StringValue;

    /// <inheritdoc/>
    public override string ToString() => Content.ToString() ?? "";

    /// <summary>The error code (<c>err:XTMM9000</c> unless <c>error-code</c> was given).</summary>
    public StructuredQName ErrorCode { get; }

    /// <summary>Makes the message end the transformation with a dynamic error, as if <c>terminate="yes"</c>.</summary>
    public void RaiseDynamicError() => IsTerminate = true;

    /// <summary>Whether the message ends the transformation.</summary>
    public bool IsTerminate { get; private set; }

    /// <summary>Where the instruction is.</summary>
    public ILocation Location { get; }
}
