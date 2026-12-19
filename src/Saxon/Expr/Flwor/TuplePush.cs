// Ported from net/sf/saxon/expr/flwor/TuplePush.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;

namespace Sagain.Expr.Flwor;

/// <summary>
/// A tuple stream in push mode: each clause of a FLWOR expression passes the tuples it makes to
/// the next clause's <see cref="ProcessTuple"/>, and the last, the <c>return</c> clause, writes
/// its result to the outputter. The counterpart of <see cref="TuplePull"/>.
/// </summary>
/// <param name="outputter">The destination of the FLWOR expression's result.</param>
internal abstract class TuplePush(IOutputter outputter)
{
    /// <summary>The destination of the FLWOR expression's result.</summary>
    protected IOutputter Outputter { get; } = outputter;

    /// <summary>Processes one tuple, whose variables are set in the context's stack frame.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="Trans.XPathException">A dynamic error.</exception>
    public abstract void ProcessTuple(IXPathContext context);

    /// <summary>Called after the last tuple. Does nothing unless overridden.</summary>
    /// <exception cref="Trans.XPathException">A dynamic error.</exception>
    public virtual void Close()
    {
    }
}
