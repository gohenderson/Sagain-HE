// Ported from net/sf/saxon/trans/QuitParsingException.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Trans;

/// <summary>
/// Thrown by a receiver to stop parsing early, when it has seen all of the document it needs.
/// </summary>
/// <param name="notifiedByConsumer">True if the consumer of the events stopped the parse.</param>
public class QuitParsingException(bool notifiedByConsumer)
    : XPathException("The input file has not been read to completion", "SXQP0001")
{
    /// <summary>True if the consumer of the events stopped the parse.</summary>
    public bool IsNotifiedByConsumer { get; } = notifiedByConsumer;
}
