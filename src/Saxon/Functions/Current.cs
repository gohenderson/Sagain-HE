// Ported from net/sf/saxon/functions/Current.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Functions;

/// <summary>
/// XSLT's <c>current()</c>. A call is never evaluated as such: the stylesheet compiler
/// replaces it with a reference to a variable that holds the current item (in a pattern, the
/// item being matched).
/// </summary>
internal class Current : SystemFunction
{
    /// <summary>The function's name, which is also the name of the variable that replaces calls on it.</summary>
    public static readonly StructuredQName FnCurrent = NamespaceUri.Fn.QName("current");

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments) =>
        throw new XPathException("Dynamic evaluation of the current() function is not allowed", "XTDE1360");
}
