// Ported from net/sf/saxon/functions/UnparsedText.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:unparsed-text()</c>.</summary>
/// <remarks>
/// The second argument is a string (the encoding) in XPath 3.1; XPath 4.0's options map,
/// which Saxon-HE 13.1 handles here too, can't be passed, so it isn't ported, in
/// <see cref="Call"/> or in <see cref="Process"/>.
/// </remarks>
internal class UnparsedText : UnparsedTextFunction, IPushableFunction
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
            return SequenceTool.ItemOrEmpty(EvalUnparsedText(hrefVal, StaticBaseUriString, encoding, false, false, context));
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

    /// <inheritdoc/>
    public void Process(IOutputter destination, IXPathContext context, ISequence[] arguments)
    {
        if (destination is null)
        {
            throw new ArgumentNullException(nameof(destination));
        }
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var stable = context.Configuration.GetBooleanProperty(Feature.StableUnparsedText);
        if (stable)
        {
            var result = Call(context, arguments);
            var value = (StringValue?)result.Head();
            if (value is not null)
            {
                destination.Append(value, Loc.None, ReceiverOption.None);
            }
        }
        else
        {
            var href = (StringValue?)arguments[0].Head();
            if (href is not null)
            {
                var absoluteUri = GetAbsoluteUri(href.StringValue, StaticBaseUriString, context);
                string? encoding = null;
                var fallback = false;
                if (Arity == 2 && arguments[1].Head() is StringValue arg1)
                {
                    encoding = arg1.StringValue;
                }
                var consumer = destination.GetStringReceiver(false, Loc.None);
                consumer.Open();
                try
                {
                    ReadFile(absoluteUri, encoding, consumer, fallback, context);
                    consumer.Close();
                }
                catch (XPathException e)
                {
                    if (Arity == 2 && e.HasErrorCode("FOUT1200"))
                    {
                        e.SetErrorCode("FOUT1190");
                    }
                    throw;
                }
            }
        }
    }

    /// <summary>Reads a text resource.</summary>
    /// <param name="hrefVal">The URI, or null.</param>
    /// <param name="base">The base URI to resolve it against.</param>
    /// <param name="encoding">The encoding asked for, or null to infer it.</param>
    /// <param name="normalizeNewlines">Whether to make each CR LF and CR a LF.</param>
    /// <param name="fallback">Whether characters that can't be decoded or aren't allowed become U+FFFD.</param>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The text, or null if the URI is null.</returns>
    /// <exception cref="XPathException">It can't be read.</exception>
    public static StringValue? EvalUnparsedText(StringValue? hrefVal, string? @base, string? encoding,
        bool normalizeNewlines, bool fallback, IXPathContext context)
    {
        try
        {
            if (hrefVal is null)
            {
                return null;
            }
            var absoluteUri = GetAbsoluteUri(hrefVal.StringValue, @base, context);
            var consumer = new UnicodeBuilder();
            ReadFile(absoluteUri, encoding, consumer, fallback, context);
            UnicodeString content = consumer.ToUnicodeString();
            if (normalizeNewlines)
            {
                content = StringView.Of(content.ToString().Replace("\r\n", "\n").Replace('\r', '\n'));
            }
            return new StringValue(content);
        }
        catch (XPathException err) when (StackGuard.PassOn(err.MaybeWithErrorCode("FOUT1170")))
        {
            throw;
        }
    }
}
