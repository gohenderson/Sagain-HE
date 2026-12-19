// Ported from net/sf/saxon/functions/IContextAccessorFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Functions;

/// <summary>
/// A function that reads the dynamic context (such as <c>position()</c> or <c>lang#1</c>):
/// as a function item, it is bound to the context where it is made.
/// </summary>
internal interface IContextAccessorFunction
{
    /// <summary>Whether the function depends on the context.</summary>
    bool DependsOnContext { get; }

    /// <summary>The function bound to a context: a function item that no longer reads the context.</summary>
    /// <param name="context">The context.</param>
    /// <exception cref="Trans.XPathException">The context is absent, where that is an error at once.</exception>
    IFunctionItem BindContext(IXPathContext context);
}
