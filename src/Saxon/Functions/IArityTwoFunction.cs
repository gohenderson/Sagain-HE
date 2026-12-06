// Ported from net/sf/saxon/functions/ArityTwoFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Om;

namespace Saxon.Functions;

/// <summary>A function with a quicker entry point for a call with two arguments.</summary>
public interface IArityTwoFunction
{
    /// <summary>Calls the function.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="arg0">The first argument.</param>
    /// <param name="arg1">The second argument.</param>
    ISequence Call2(IXPathContext context, ISequence arg0, ISequence arg1);
}
