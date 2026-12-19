// Ported from net/sf/saxon/functions/DocAvailable.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>
/// The function <c>fn:doc-available()</c>: whether <c>doc()</c> would succeed. A document
/// found to be available stays loaded, so that a later <c>doc()</c> gives it; one found not to
/// be available stays unavailable.
/// </summary>
/// <remarks>XPath 4.0's options map comes with XPath 4.0.</remarks>
internal class DocAvailable : SystemFunction
{
    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var result = false;
        if (arguments[0].Head() is AtomicValue hrefVal)
        {
            result = IsDocAvailable(hrefVal.StringValue, context);
        }
        return BooleanValue.Get(result);
    }

    private bool IsDocAvailable(string href, IXPathContext context)
    {
        try
        {
            var baseUri = StaticBaseUriString;
            var documentKey = DocumentFn.ComputeDocumentKey(href, baseUri);
            var pool = context.Controller!.DocumentPool;
            if (pool.IsMarkedUnavailable(documentKey))
            {
                return false;
            }
            if (pool.Find(documentKey) is not null)
            {
                return true;
            }
            if (DocumentFn.MakeDoc(href, baseUri, true, context, true) is not null)
            {
                return true;
            }
            pool.MarkUnavailable(documentKey);
            return false;
        }
        catch (XPathException)
        {
            return false;
        }
    }
}
