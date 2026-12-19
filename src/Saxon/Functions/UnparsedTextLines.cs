// Ported from net/sf/saxon/functions/UnparsedTextLines.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:unparsed-text-lines()</c>: the lines of a text resource, read as they're wanted.</summary>
/// <remarks>As for <see cref="UnparsedText"/>, XPath 4.0's options map isn't ported.</remarks>
internal class UnparsedTextLines : UnparsedTextFunction
{
    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var hrefVal = (StringValue?)arguments[0].Head();
        string? encoding = null;
        if (Arity == 2 && arguments[1].Head() is StringValue arg1)
        {
            encoding = arg1.StringValue;
        }
        try
        {
            return SequenceTool.ToLazySequence(EvalUnparsedTextLines(hrefVal, encoding, false, context));
        }
        catch (XPathException e)
        {
            e.MaybeSetErrorCode("FOUT1170");
            if (Arity == 2)
            {
                throw e.ReplacingErrorCode("FOUT1200", "FOUT1190");
            }
            throw;
        }
    }

    private ISequenceIterator EvalUnparsedTextLines(StringValue? hrefVal, string? encoding, bool fallback, IXPathContext context)
    {
        if (hrefVal is null)
        {
            return EmptyAtomicIterator.Instance;
        }
        var absoluteUri = GetAbsoluteUri(hrefVal.StringValue, RetainedStaticContext.StaticBaseUriString, context);
        return new UnparsedTextIterator(absoluteUri, context, encoding, fallback, null);
    }
}
