// Ported from net/sf/saxon/expr/flwor/TuplePull.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Expr.Flwor;

/// <summary>
/// A stream of tuples, pulled one at a time: each call of <see cref="NextTuple"/> sets the
/// variables of the next tuple in the context's stack frame.
/// </summary>
public abstract class TuplePull
{
    /// <summary>Moves to the next tuple, setting its variables.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <returns>False when there are no more tuples.</returns>
    public abstract bool NextTuple(IXPathContext context);

    /// <summary>Releases what the stream holds when it isn't read to the end.</summary>
    public virtual void Close()
    {
    }
}
