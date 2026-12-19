// Ported from net/sf/saxon/functions/NormalizeUnicode.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Expr;
using Sagain.JavaText;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:normalize-unicode()</c>, with one or two arguments.</summary>
/// <remarks>
/// Java's <c>java.text.Normalizer</c> is the port's <see cref="JavaNormalizer"/>, with the Unicode
/// data of the JDK the Java reference runs on, whatever the host's is.
/// </remarks>
internal class NormalizeUnicode : SystemFunction
{
    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var sv = (StringValue?)arguments[0].Head();
        if (sv is null)
        {
            return StringValue.EmptyString;
        }
        var nf = "NFC";
        if (arguments.Length > 1)
        {
            var option = arguments[1].Head();
            if (option is not null)
            {
                nf = Whitespace.Trim(option.StringValue);
            }
        }
        return new StringValue(Normalize(sv.StringValue, nf));
    }

    /// <summary>Normalizes a string.</summary>
    /// <param name="sv">The string.</param>
    /// <param name="form">NFC, NFD, NFKC or NFKD (in any case), or "" for no normalization.</param>
    /// <exception cref="XPathException">Another form (FOCH0003).</exception>
    public static string Normalize(string sv, string form)
    {
        if (sv is null)
        {
            throw new ArgumentNullException(nameof(sv));
        }
        if (form is null)
        {
            throw new ArgumentNullException(nameof(form));
        }
        NormalizationForm fb;
        if (form.Equals("NFC", StringComparison.OrdinalIgnoreCase))
        {
            fb = NormalizationForm.FormC;
        }
        else if (form.Equals("NFD", StringComparison.OrdinalIgnoreCase))
        {
            fb = NormalizationForm.FormD;
        }
        else if (form.Equals("NFKC", StringComparison.OrdinalIgnoreCase))
        {
            fb = NormalizationForm.FormKC;
        }
        else if (form.Equals("NFKD", StringComparison.OrdinalIgnoreCase))
        {
            fb = NormalizationForm.FormKD;
        }
        else if (form.Length == 0)
        {
            return sv;
        }
        else
        {
            throw new XPathException("Normalization form " + form + " is not supported", "FOCH0003");
        }
        return JavaNormalizer.Normalize(sv, fb);
    }
}
