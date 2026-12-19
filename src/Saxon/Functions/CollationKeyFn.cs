// Ported from net/sf/saxon/functions/CollationKeyFn.java (Saxon-HE 13.1).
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

/// <summary>The function <c>fn:collation-key()</c>, with the collation bound.</summary>
internal class CollationKeyFn : CollatingFunctionFixed
{
    /// <summary>
    /// A string's collation key as xs:base64Binary: the collation's key, or for a collation
    /// whose key is a string, the code point collation's key of that string.
    /// </summary>
    /// <param name="s">The string.</param>
    /// <param name="collator">The collation.</param>
    /// <exception cref="InvalidOperationException">The collation's key is neither binary nor a string.</exception>
    public static Base64BinaryValue GetCollationKey(UnicodeString s, IStringCollator collator)
    {
        if (collator is null)
        {
            throw new ArgumentNullException(nameof(collator));
        }
        var val = collator.GetCollationKey(s).AsAtomic();
        return val switch
        {
            Base64BinaryValue b => b,
            StringValue sv => sv.CodepointCollationKey,
            _ => throw new InvalidOperationException("Collation key must be Base64Binary"),
        };
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var input = (StringValue)arguments[0].Head()!;
        return GetCollationKey(input.UnicodeStringValue, StringCollator!);
    }
}
