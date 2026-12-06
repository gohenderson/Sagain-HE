// Ported from net/sf/saxon/functions/CodepointsToString.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using Saxon.Expr;
using Saxon.Om;
using Saxon.Str;
using Saxon.Trans;
using Saxon.Value;

namespace Saxon.Functions;

/// <summary>The function <c>fn:codepoints-to-string()</c>.</summary>
public class CodepointsToString : SystemFunction
{
    private static TwineBuilder UnicodeToString(TwineBuilder tb, ISequenceIterator chars, Func<int, bool> checker)
    {
        while (true)
        {
            var nextInt = (NumericValue?)chars.Next();
            if (nextInt is null)
            {
                return tb;
            }
            var next = nextInt.ToLong();
            if (next < 0 || next > int.MaxValue || !checker((int)next))
            {
                throw new XPathException("codepoints-to-string(): invalid XML character [x" +
                                         ((int)next).ToString("x", CultureInfo.InvariantCulture) + ']', "FOCH0001");
            }
            tb = tb.Append((int)next);
        }
    }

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
        var tb = TwineBuilder.Make(256);
        var chars = arguments[0].Iterate();
        tb = UnicodeToString(tb, chars, context.Configuration.ValidCharacterChecker);
        return new StringValue(tb.ToUnicodeString());
    }
}
