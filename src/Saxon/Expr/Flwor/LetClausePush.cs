// Ported from net/sf/saxon/expr/flwor/LetClausePush.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;

namespace Sagain.Expr.Flwor;

/// <summary>The push-mode tuple stream of a <c>let</c> clause: binds the variable, then passes the tuple on.</summary>
/// <param name="outputter">The outputter.</param>
/// <param name="destination">The next clause's stream.</param>
/// <param name="letClause">The clause.</param>
internal sealed class LetClausePush(IOutputter outputter, TuplePush destination, LetClause letClause) : TuplePush(outputter)
{
    /// <inheritdoc/>
    public override void ProcessTuple(IXPathContext context)
    {
        letClause.EvaluateRangeVariable(context);
        destination.ProcessTuple(context);
    }

    /// <inheritdoc/>
    public override void Close() => destination.Close();
}
