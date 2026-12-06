// Ported from net/sf/saxon/functions/Tokenize_1.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Om;
using Saxon.Value;

namespace Saxon.Functions;

/// <summary>The function <c>fn:tokenize()</c> with one argument, which splits at whitespace.</summary>
public class Tokenize_1 : SystemFunction
{
    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var item = arguments[0].Head();
        if (item is null)
        {
            return EmptySequence.Instance;
        }
        return SequenceTool.ToLazySequence(
            new IteratorWrapper(Whitespace.Tokens(item.UnicodeStringValue).Cast<IItem>().GetEnumerator()));
    }
}
