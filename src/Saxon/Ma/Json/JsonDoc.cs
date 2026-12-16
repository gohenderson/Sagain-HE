// Ported from net/sf/saxon/ma/json/JsonDoc.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Functions;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Ma.Json;

/// <summary>The function <c>fn:json-doc()</c>: <c>parse-json()</c> of a text resource, read as <c>unparsed-text()</c> reads it.</summary>
internal class JsonDoc : SystemFunction
{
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
        var arg0 = arguments[0].Head();
        if (arg0 is null)
        {
            return EmptySequence.Instance;
        }
        var href = arg0.StringValue;
        var config = context.Configuration;
        // Characters not allowed in XML are allowed here (Saxon bug 3911)
        Func<int, bool> checker = _ => true;
        var absoluteUri = UnparsedTextFunction.GetAbsoluteUri(href, StaticBaseUriString, context);
        TextReader? reader;
        try
        {
            reader = context.Controller!.UnparsedTextUriResolver.Resolve(absoluteUri, null, config, false);
        }
        catch (XPathException err)
        {
            err.MaybeSetErrorCode("FOUT1170");
            throw;
        }
        if (reader is null)
        {
            throw new XPathException("Unable to resolve json-doc() URI " + absoluteUri, "FOUT1170");
        }
        var content = UnparsedTextFunction.Codepoints(checker, reader);
        Dictionary<string, IGroundedValue> checkedOptions;
        var version = RetainedStaticContext.PackageData.HostLanguageVersion;
        if (Arity == 2)
        {
            var options = (MapItem?)arguments[1].Head();
            checkedOptions = options is null
                ? []
                : Details.OptionDetails!.ProcessSuppliedOptions(options, context, version);
        }
        else
        {
            checkedOptions = ParseJsonFn.MakeOptionsParameter(version).GetDefaultOptions();
        }
        return SequenceTool.ItemOrEmpty(ParseJsonFn.Parse(content, checkedOptions, context));
    }
}
