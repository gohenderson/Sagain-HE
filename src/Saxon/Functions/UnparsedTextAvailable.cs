// Ported from net/sf/saxon/functions/UnparsedTextAvailable.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:unparsed-text-available()</c>: whether <c>unparsed-text()</c> would succeed.</summary>
internal class UnparsedTextAvailable : UnparsedTextFunction
{
    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        if (arguments[0].Head() is not StringValue hrefVal)
        {
            return BooleanValue.False;
        }
        string? encoding = null;
        if (Arity == 2 && arguments[1].Head() is StringValue arg1)
        {
            encoding = arg1.StringValue;
        }
        return BooleanValue.Get(EvalUnparsedTextAvailable(hrefVal, encoding, context));
    }

    /// <summary>Whether the text resource can be read.</summary>
    /// <param name="hrefVal">The URI.</param>
    /// <param name="encoding">The encoding asked for, or null to infer it.</param>
    /// <param name="context">The dynamic context.</param>
    public bool EvalUnparsedTextAvailable(StringValue hrefVal, string? encoding, IXPathContext context)
    {
        try
        {
            UnparsedText.EvalUnparsedText(hrefVal, StaticBaseUriString, encoding, false, false, context);
            return true;
        }
        catch (XPathException)
        {
            return false;
        }
    }
}
