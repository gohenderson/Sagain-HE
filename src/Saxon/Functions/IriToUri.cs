// Ported from net/sf/saxon/functions/IriToUri.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Str;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:iri-to-uri()</c>.</summary>
internal class IriToUri : ScalarSystemFunction
{
    private static readonly bool[] AllowedAscii = MakeAllowedAscii();

    private static bool[] MakeAllowedAscii()
    {
        var allowed = new bool[128];
        for (var i = 33; i < 127; i++)
        {
            allowed[i] = true;
        }
        foreach (var c in "\"<>\\^`{|}")
        {
            allowed[c] = false;
        }
        return allowed;
    }

    /// <summary>Whether an ASCII character is left as it is.</summary>
    /// <param name="c">The character (below 128).</param>
    public static bool IsAllowedAscii(int c) => AllowedAscii[c];

    /// <inheritdoc/>
    public override AtomicValue? Evaluate(IItem arg, IXPathContext context) =>
        arg is null ? StringValue.EmptyString : new StringValue(DoIriToUri(arg.UnicodeStringValue));

    /// <inheritdoc/>
    public override ISequence ResultWhenEmpty() => StringValue.EmptyString;

    /// <summary>Percent-encodes the characters of an IRI that aren't allowed in a URI.</summary>
    /// <param name="s">The IRI.</param>
    public static UnicodeString DoIriToUri(UnicodeString s)
    {
        if (s is null)
        {
            throw new ArgumentNullException(nameof(s));
        }
        if (AllAllowedAscii(s.CodePoints()))
        {
            return s;
        }
        var tb = TwineBuilder.Make(s.Length32 + 20);
        foreach (var c in s.CodePoints())
        {
            if (c >= 0x7f || !AllowedAscii[c])
            {
                tb = EncodeForUri.EscapeChar(c, tb);
            }
            else
            {
                tb = tb.Append(c);
            }
        }
        return tb.ToUnicodeString();
    }

    private static bool AllAllowedAscii(IEnumerable<int> codePoints)
    {
        foreach (var c in codePoints)
        {
            if (c >= 0x7f || !AllowedAscii[c])
            {
                return false;
            }
        }
        return true;
    }
}
