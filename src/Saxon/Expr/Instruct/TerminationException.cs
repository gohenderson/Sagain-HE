// Ported from net/sf/saxon/expr/instruct/TerminationException.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Trans;

namespace Sagain.Expr.Instruct;

/// <summary>The error thrown when <c>xsl:message terminate="yes"</c> ends a transformation.</summary>
internal class TerminationException : XPathException
{
    /// <summary>Makes the exception.</summary>
    /// <param name="exceptionText">The message.</param>
    /// <param name="messageContent">The message that ended the transformation.</param>
    public TerminationException(string exceptionText, Message messageContent)
        : base(exceptionText, "XTMM9000")
    {
        FinalMessage = messageContent;
    }

    /// <summary>The message that ended the transformation.</summary>
    public Message FinalMessage { get; }
}
