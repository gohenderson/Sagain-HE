// Ported from net/sf/saxon/expr/Callable.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Expr;

/// <summary>Something that can be called with arguments: a function, or a function call.</summary>
internal interface ICallable
{
    /// <summary>Calls it.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="arguments">The arguments, already converted to the required types.</param>
    /// <returns>The result.</returns>
    /// <exception cref="Trans.XPathException">A dynamic error.</exception>
    ISequence Call(IXPathContext context, ISequence[] arguments);
}
