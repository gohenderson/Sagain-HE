// Ported from net/sf/saxon/functions/ContainsToken.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:contains-token()</c>, with the collation bound.</summary>
internal class ContainsToken : CollatingFunctionFixed
{
    /// <inheritdoc/>
    public override bool IsSubstringMatchingFunction => true;

    private static bool DoContainsToken(ISequenceIterator arg0, UnicodeString? arg1, IStringCollator collator)
    {
        if (arg1 is null)
        {
            return false;
        }
        var search = Whitespace.Trim(arg1);
        if (search.IsEmpty)
        {
            return false;
        }
        for (IItem? item; (item = arg0.Next()) is not null;)
        {
            foreach (var token in Whitespace.Tokens(item.UnicodeStringValue))
            {
                if (collator.ComparesEqual(search, token.UnicodeStringValue))
                {
                    arg0.Dispose();
                    return true;
                }
            }
        }
        return false;
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        return BooleanValue.Get(
            DoContainsToken(arguments[0].Iterate(), arguments[1].Head()!.UnicodeStringValue, StringCollator!));
    }
}
