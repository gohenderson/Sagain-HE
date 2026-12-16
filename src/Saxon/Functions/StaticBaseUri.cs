// Ported from net/sf/saxon/functions/StaticBaseUri.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:static-base-uri()</c>.</summary>
/// <remarks>
/// Packages aren't relocatable (Java <c>PackageData.isRelocatable()</c>) until XSLT packages
/// are ported, so a call is always the literal base URI.
/// </remarks>
internal class StaticBaseUri : SystemFunction
{
    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments) => MakeValue();

    /// <inheritdoc/>
    public override Expression MakeFunctionCall(params Expression[] arguments) => Literal.MakeLiteral(MakeValue());

    // The Java makes new AnyURIValue(null) with no static base URI, which fails with
    // NullPointerException (SAXON-BUGS.md 134); the function's result is then the empty sequence.
    private IGroundedValue MakeValue()
    {
        var b = RetainedStaticContext.StaticBaseUriString;
        return b is null ? EmptySequence.Instance : new AnyUriValue(b);
    }
}
