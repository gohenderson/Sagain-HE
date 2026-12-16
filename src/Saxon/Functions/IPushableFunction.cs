// Ported from net/sf/saxon/functions/PushableFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Expr;
using Sagain.Om;

namespace Sagain.Functions;

/// <summary>
/// A function that can write its result to an outputter rather than return it, so that a long
/// string can go to the serializer a piece at a time.
/// </summary>
internal interface IPushableFunction
{
    /// <summary>Evaluates the function, writing its result to <paramref name="destination"/>.</summary>
    /// <param name="destination">Where the result goes.</param>
    /// <param name="context">The dynamic context.</param>
    /// <param name="arguments">The evaluated arguments.</param>
    void Process(IOutputter destination, IXPathContext context, ISequence[] arguments);
}
