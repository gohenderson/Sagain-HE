// Ported from net/sf/saxon/functions/EscapeHtmlUri.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Expr;
using Sagain.Om;
using Sagain.Str;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:escape-html-uri()</c>.</summary>
/// <remarks>
/// The escaping is Java's <c>serialize.HTMLURIEscaper.escapeURL</c> (without normalization),
/// which comes here as a private method until the serializer is ported.
/// </remarks>
internal class EscapeHtmlUri : ScalarSystemFunction
{
    /// <inheritdoc/>
    public override AtomicValue? Evaluate(IItem arg, IXPathContext context) =>
        arg is null ? StringValue.EmptyString : new StringValue(EscapeUrl(arg.StringValue));

    /// <inheritdoc/>
    public override ISequence ResultWhenEmpty() => StringValue.EmptyString;

    // HTMLURIEscaper.escapeURL(url, false, config).
    private static string EscapeUrl(string url)
    {
        foreach (var ch in StringTool.CodePoints(url))
        {
            if (ch < 32 || ch > 126)
            {
                return ReallyEscapeUrl(url).ToString();
            }
        }
        return url;
    }

    private static UnicodeString ReallyEscapeUrl(string url)
    {
        var tb = TwineBuilder.Make(url.Length + 20);
        const string hex = "0123456789ABCDEF";
        foreach (var ch in StringTool.CodePoints(url))
        {
            if (ch < 32 || ch > 126)
            {
                foreach (var value in Encoding.UTF8.GetBytes(char.ConvertFromUtf32(ch)))
                {
                    int v = value;
                    tb = tb.Append('%').Append(hex[v / 16]).Append(hex[v % 16]);
                }
            }
            else
            {
                tb = tb.Append(ch);
            }
        }
        return tb.ToUnicodeString();
    }
}
