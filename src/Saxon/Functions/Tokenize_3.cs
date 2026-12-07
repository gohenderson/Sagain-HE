// Ported from net/sf/saxon/functions/Tokenize_3.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Om;
using Saxon.Value;

namespace Saxon.Functions;

/// <summary>The function <c>fn:tokenize()</c> with a regular expression and flags.</summary>
public class Tokenize_3 : RegexFunction
{
    /// <inheritdoc/>
    protected override bool AllowRegexMatchingEmptyString() =>
        RetainedStaticContext.PackageData.HostLanguageVersion >= 40;

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var sv = (AtomicValue?)arguments[0].Head();
        if (sv is null)
        {
            return EmptySequence.Instance;
        }
        var input = sv.UnicodeStringValue;
        if (input.IsEmpty)
        {
            return EmptySequence.Instance;
        }
        var re = GetRegularExpression(arguments, 1, 2);
        if (re is null)
        {
            // Java: new Whitespace.Tokenizer(input), as tokenize#1 does
            return SequenceTool.ToLazySequence(
                new IteratorWrapper(Whitespace.Tokens(input).Cast<IItem>().GetEnumerator()));
        }
        return SequenceTool.ToLazySequence(re.Tokenize(input));
    }
}
